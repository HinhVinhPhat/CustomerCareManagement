/* =====================================================================
   File 6/6: PORTAL CHAT (conversation between a customer and the staff)
   RUN ORDER: 01 -> 02 -> 03 -> 04 -> 05 -> 06_PortalChat
   Requires SQL Server 2016 SP1+ (CREATE OR ALTER). Safe to run again: the tables are
   created only when missing, the view / procedures / trigger are re-created.

   RULES OWNED BY THE DATABASE
   - One open conversation per customer (filtered unique index).
   - A message may only enter a conversation that is Waiting / Open (trigger trg_Message_Validate),
     and a customer message must come from the customer of that conversation.
   - The first staff reply decides the assignee (auto-claim) and stamps FirstResponseTime once.
   - SLA runs from the customer's LAST message, not from the moment somebody claimed the
     conversation. sp_RunChatJobs raises EscalationLevel to the level the waiting time has
     already reached, in ONE run (a conversation waiting 10 hours jumps straight to level 2).
   - A conversation with no message for 14 days is closed by the job.

   The application never INSERTs into CONVERSATION / MESSAGE directly: the procedures below are
   the only write path (role_Sales / role_Support get EXECUTE, not INSERT).

   NEW ERROR CODES (THROW)
     50003 Employee not found                      (reused from file 02)
     50006 Customer not found                      (reused from file 02)
     50050 Conversation not found
     50051 The conversation is closed
     50052 The conversation already has an assignee
     50053 The employee is not the assignee of this conversation
     50054 The message body is empty or too long
     50055 The customer does not belong to this conversation
   ===================================================================== */
USE CustomerCareDB;
GO

/* ====================== 1. TABLES ====================== */

IF OBJECT_ID(N'dbo.CHAT_POLICY', N'U') IS NULL
CREATE TABLE dbo.CHAT_POLICY (
    PolicyID            TINYINT NOT NULL PRIMARY KEY,
    FirstResponseHours  INT NOT NULL,          -- past this: escalation level 1
    EscalateHours       INT NOT NULL,          -- past this: escalation level 2
    CONSTRAINT CHK_ChatPolicy_Single CHECK (PolicyID = 1),
    CONSTRAINT CHK_ChatPolicy_Hours  CHECK (FirstResponseHours BETWEEN 1 AND 72
                                        AND EscalateHours > FirstResponseHours)
);
GO
IF NOT EXISTS (SELECT 1 FROM dbo.CHAT_POLICY)
    INSERT INTO dbo.CHAT_POLICY (PolicyID, FirstResponseHours, EscalateHours) VALUES (1, 4, 8);
GO

-- One conversation per customer; the customer's owner is pre-filled but does not own the
-- first reply - status stays 'Waiting' until a staff member actually answers.
IF OBJECT_ID(N'dbo.CONVERSATION', N'U') IS NULL
CREATE TABLE dbo.CONVERSATION (
    ConversationID          INT IDENTITY(1,1) PRIMARY KEY,
    CustomerID              INT NOT NULL,
    AssignedEmployeeID      INT NULL,
    Status                  NVARCHAR(10) NOT NULL CONSTRAINT DF_Conversation_Status DEFAULT N'Waiting',
    OpenedTime              DATETIME2(0) NOT NULL CONSTRAINT DF_Conversation_Opened DEFAULT SYSDATETIME(),
    LastMessageTime         DATETIME2(0) NULL,
    LastCustomerMessageTime DATETIME2(0) NULL,            -- the SLA clock starts here
    FirstResponseTime       DATETIME2(0) NULL,            -- first staff reply, written once
    EscalationLevel         TINYINT NOT NULL CONSTRAINT DF_Conversation_Escalation DEFAULT 0,
    ClosedTime              DATETIME2(0) NULL,
    ClosedByEmployeeID      INT NULL,
    CONSTRAINT FK_Conversation_Customer FOREIGN KEY (CustomerID) REFERENCES dbo.CUSTOMER(CustomerID),
    CONSTRAINT FK_Conversation_Assignee FOREIGN KEY (AssignedEmployeeID) REFERENCES dbo.EMPLOYEE(EmployeeID),
    CONSTRAINT FK_Conversation_ClosedBy FOREIGN KEY (ClosedByEmployeeID) REFERENCES dbo.EMPLOYEE(EmployeeID),
    CONSTRAINT CHK_Conversation_Status    CHECK (Status IN (N'Waiting', N'Open', N'Closed')),
    CONSTRAINT CHK_Conversation_Open      CHECK (Status <> N'Open' OR AssignedEmployeeID IS NOT NULL),
    CONSTRAINT CHK_Conversation_Closed    CHECK (Status <> N'Closed' OR ClosedTime IS NOT NULL),
    CONSTRAINT CHK_Conversation_Response  CHECK (FirstResponseTime IS NULL OR Status <> N'Waiting'),
    CONSTRAINT CHK_Conversation_Escalation CHECK (EscalationLevel BETWEEN 0 AND 2)
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Conversation_OpenCustomer'
                                         AND object_id = OBJECT_ID(N'dbo.CONVERSATION'))
    CREATE UNIQUE INDEX UX_Conversation_OpenCustomer ON dbo.CONVERSATION(CustomerID)
        WHERE Status IN (N'Waiting', N'Open');
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IDX_Conversation_Assignee'
                                         AND object_id = OBJECT_ID(N'dbo.CONVERSATION'))
    CREATE INDEX IDX_Conversation_Assignee ON dbo.CONVERSATION(AssignedEmployeeID, Status);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IDX_Conversation_Status'
                                         AND object_id = OBJECT_ID(N'dbo.CONVERSATION'))
    CREATE INDEX IDX_Conversation_Status ON dbo.CONVERSATION(Status, LastCustomerMessageTime);
GO

IF OBJECT_ID(N'dbo.MESSAGE', N'U') IS NULL
CREATE TABLE dbo.MESSAGE (
    MessageID          BIGINT IDENTITY(1,1) PRIMARY KEY,
    ConversationID     INT NOT NULL,
    SenderType         NVARCHAR(10) NOT NULL,          -- Customer | Employee | System
    SenderCustomerID   INT NULL,
    SenderEmployeeID   INT NULL,
    Body               NVARCHAR(2000) NOT NULL,
    SentTime           DATETIME2(0) NOT NULL CONSTRAINT DF_Message_Sent DEFAULT SYSDATETIME(),
    ReadTime           DATETIME2(0) NULL,
    CONSTRAINT FK_Message_Conversation FOREIGN KEY (ConversationID)
        REFERENCES dbo.CONVERSATION(ConversationID) ON DELETE CASCADE,
    CONSTRAINT FK_Message_Customer FOREIGN KEY (SenderCustomerID) REFERENCES dbo.CUSTOMER(CustomerID),
    CONSTRAINT FK_Message_Employee FOREIGN KEY (SenderEmployeeID) REFERENCES dbo.EMPLOYEE(EmployeeID),
    CONSTRAINT CHK_Message_SenderType CHECK (SenderType IN (N'Customer', N'Employee', N'System')),
    CONSTRAINT CHK_Message_Sender CHECK (
           (SenderType = N'Customer' AND SenderCustomerID IS NOT NULL AND SenderEmployeeID IS NULL)
        OR (SenderType = N'Employee' AND SenderEmployeeID IS NOT NULL AND SenderCustomerID IS NULL)
        OR (SenderType = N'System'   AND SenderCustomerID IS NULL AND SenderEmployeeID IS NULL)),
    CONSTRAINT CHK_Message_Body CHECK (LEN(LTRIM(RTRIM(Body))) > 0),
    CONSTRAINT CHK_Message_Read CHECK (ReadTime IS NULL OR ReadTime >= SentTime)
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IDX_Message_Conversation'
                                         AND object_id = OBJECT_ID(N'dbo.MESSAGE'))
    CREATE INDEX IDX_Message_Conversation ON dbo.MESSAGE(ConversationID, MessageID);
GO

/* ====================== 2. VIEW ====================== */
-- One row per conversation with everything both inbox screens and the bell need, so the
-- application never re-implements "how long has the customer been waiting".
-- WaitingMinutes only counts while the LAST message is the customer's (staff answered = 0).
CREATE OR ALTER VIEW dbo.vw_ConversationInbox
AS
SELECT v.ConversationID, v.CustomerID, v.CustomerName, v.Phone, v.Tier,
       v.OwnerEmployeeID, v.OwnerName, v.AssignedEmployeeID, v.AssignedName,
       v.Status, v.OpenedTime, v.LastMessageTime, v.LastCustomerMessageTime,
       v.FirstResponseTime, v.EscalationLevel, v.ClosedTime,
       v.LastMessagePreview, v.LastSenderType,
       CASE WHEN v.Status = N'Closed' OR v.LastSenderType <> N'Customer' THEN 0
            ELSE DATEDIFF(MINUTE, v.LastCustomerMessageTime, SYSDATETIME()) END AS WaitingMinutes,
       CASE WHEN v.Status = N'Closed' OR v.LastSenderType <> N'Customer' THEN 0
            WHEN DATEDIFF(MINUTE, v.LastCustomerMessageTime, SYSDATETIME()) >= p.FirstResponseHours * 60
                 THEN 1 ELSE 0 END AS IsSlaBreached,
       CASE WHEN v.Status <> N'Closed' AND v.LastSenderType = N'Customer' THEN 1 ELSE 0 END
           AS IsAwaitingReply,
       p.FirstResponseHours, p.EscalateHours
FROM (
    SELECT c.ConversationID, c.CustomerID, c.AssignedEmployeeID, c.Status, c.OpenedTime,
           c.LastMessageTime, c.LastCustomerMessageTime, c.FirstResponseTime, c.EscalationLevel,
           c.ClosedTime, k.CustomerName, k.Phone, k.Tier, k.OwnerEmployeeID,
           o.FullName AS OwnerName, n.FullName AS AssignedName,
           LEFT(ISNULL(m.Body, N''), 80) AS LastMessagePreview, m.SenderType AS LastSenderType
    FROM dbo.CONVERSATION c
    JOIN dbo.CUSTOMER k ON k.CustomerID = c.CustomerID
    LEFT JOIN dbo.EMPLOYEE o ON o.EmployeeID = k.OwnerEmployeeID
    LEFT JOIN dbo.EMPLOYEE n ON n.EmployeeID = c.AssignedEmployeeID
    OUTER APPLY (SELECT TOP 1 x.Body, x.SenderType
                 FROM dbo.MESSAGE x
                 WHERE x.ConversationID = c.ConversationID
                 ORDER BY x.MessageID DESC) m
) v
CROSS JOIN dbo.CHAT_POLICY p;
GO

/* ====================== 3. PROCEDURES ====================== */

-- The customer sends a message. Opens a conversation when none is open; the customer's owner
-- is pre-filled as assignee (still 'Waiting' - nobody has answered yet).
CREATE OR ALTER PROCEDURE dbo.sp_SendCustomerMessage
    @CustomerID INT,
    @Body       NVARCHAR(2000)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @bodyText NVARCHAR(2000) = LTRIM(RTRIM(@Body));
    IF @bodyText IS NULL OR LEN(@bodyText) = 0 OR LEN(@bodyText) > 2000
        THROW 50054, N'The message body is empty or too long.', 1;
    IF NOT EXISTS (SELECT 1 FROM CUSTOMER WHERE CustomerID = @CustomerID AND IsActive = 1)
        THROW 50006, N'Customer not found or no longer cared for.', 1;

    DECLARE @conversationID INT;

    BEGIN TRY
        BEGIN TRANSACTION;

        SELECT @conversationID = ConversationID
        FROM CONVERSATION WITH (UPDLOCK, HOLDLOCK)
        WHERE CustomerID = @CustomerID AND Status IN (N'Waiting', N'Open');

        IF @conversationID IS NULL
        BEGIN
            INSERT INTO CONVERSATION (CustomerID, AssignedEmployeeID)
            SELECT @CustomerID, OwnerEmployeeID FROM CUSTOMER WHERE CustomerID = @CustomerID;
            SET @conversationID = CAST(SCOPE_IDENTITY() AS INT);
        END

        -- LastMessageTime / LastCustomerMessageTime are maintained by trg_Message_Validate.
        INSERT INTO MESSAGE (ConversationID, SenderType, SenderCustomerID, Body)
        VALUES (@conversationID, N'Customer', @CustomerID, @bodyText);

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH;

    SELECT @conversationID AS ConversationID;
END;
GO

-- A staff member replies. Before the first reply the conversation is still up for grabs: the
-- pre-filled owner is only a hint, so whoever answers first becomes the assignee (auto-claim)
-- and stamps FirstResponseTime once. AFTER that first reply only the assignee or a Manager may
-- write. The escalation level is reset, because a reply ends the waiting period it measured.
CREATE OR ALTER PROCEDURE dbo.sp_SendStaffMessage
    @ConversationID INT,
    @EmployeeID     INT,
    @Body           NVARCHAR(2000)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @bodyText NVARCHAR(2000) = LTRIM(RTRIM(@Body));
    IF @bodyText IS NULL OR LEN(@bodyText) = 0 OR LEN(@bodyText) > 2000
        THROW 50054, N'The message body is empty or too long.', 1;
    IF NOT EXISTS (SELECT 1 FROM EMPLOYEE WHERE EmployeeID = @EmployeeID)
        THROW 50003, N'Employee not found.', 1;

    DECLARE @isManager BIT = CASE WHEN EXISTS (
        SELECT 1 FROM ACCOUNT WHERE EmployeeID = @EmployeeID AND Role = N'Manager' AND IsActive = 1)
        THEN 1 ELSE 0 END;

    DECLARE @status NVARCHAR(10), @assignee INT, @firstResponse DATETIME2(0);

    BEGIN TRY
        BEGIN TRANSACTION;

        SELECT @status = Status, @assignee = AssignedEmployeeID, @firstResponse = FirstResponseTime
        FROM CONVERSATION WITH (UPDLOCK, HOLDLOCK)
        WHERE ConversationID = @ConversationID;

        IF @status IS NULL
            THROW 50050, N'Conversation not found.', 1;
        IF @status = N'Closed'
            THROW 50051, N'The conversation is closed.', 1;
        -- Nobody answered yet: any staff member may answer, and the pre-filled owner gives way.
        -- After the first answer the conversation belongs to the assignee (Managers may step in).
        IF @firstResponse IS NOT NULL AND ISNULL(@assignee, @EmployeeID) <> @EmployeeID AND @isManager = 0
            THROW 50053, N'The employee is not the assignee of this conversation.', 1;

        SET @assignee = CASE WHEN @firstResponse IS NULL THEN @EmployeeID ELSE @assignee END;

        UPDATE CONVERSATION
        SET AssignedEmployeeID = @assignee,
            Status             = N'Open',
            FirstResponseTime  = ISNULL(FirstResponseTime, SYSDATETIME()),
            EscalationLevel    = 0
        WHERE ConversationID = @ConversationID;

        INSERT INTO MESSAGE (ConversationID, SenderType, SenderEmployeeID, Body)
        VALUES (@ConversationID, N'Employee', @EmployeeID, @bodyText);

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH;

    SELECT @assignee AS AssignedEmployeeID;
END;
GO

-- A staff member starts the conversation (proactive care). The conversation is his from the
-- start, so FirstResponseTime is stamped immediately; an open conversation is rejected
-- instead of being silently reused.
CREATE OR ALTER PROCEDURE dbo.sp_StartConversationByStaff
    @CustomerID  INT,
    @EmployeeID  INT,
    @Body        NVARCHAR(2000)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @bodyText NVARCHAR(2000) = LTRIM(RTRIM(@Body));
    IF @bodyText IS NULL OR LEN(@bodyText) = 0 OR LEN(@bodyText) > 2000
        THROW 50054, N'The message body is empty or too long.', 1;
    IF NOT EXISTS (SELECT 1 FROM CUSTOMER WHERE CustomerID = @CustomerID AND IsActive = 1)
        THROW 50006, N'Customer not found or no longer cared for.', 1;
    IF NOT EXISTS (SELECT 1 FROM EMPLOYEE WHERE EmployeeID = @EmployeeID)
        THROW 50003, N'Employee not found.', 1;
    IF EXISTS (SELECT 1 FROM CONVERSATION
               WHERE CustomerID = @CustomerID AND Status IN (N'Waiting', N'Open'))
        THROW 50052, N'The customer already has an open conversation.', 1;

    DECLARE @conversationID INT;

    BEGIN TRY
        BEGIN TRANSACTION;

        INSERT INTO CONVERSATION (CustomerID, AssignedEmployeeID, Status, FirstResponseTime)
        VALUES (@CustomerID, @EmployeeID, N'Open', SYSDATETIME());
        SET @conversationID = CAST(SCOPE_IDENTITY() AS INT);

        INSERT INTO MESSAGE (ConversationID, SenderType, SenderEmployeeID, Body)
        VALUES (@conversationID, N'Employee', @EmployeeID, @bodyText);

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH;

    SELECT @conversationID AS ConversationID;
END;
GO

-- Manager only: give the conversation to somebody else (new person, cover for a leave).
CREATE OR ALTER PROCEDURE dbo.sp_AssignConversation
    @ConversationID INT,
    @EmployeeID     INT,           -- the new assignee
    @ActorEmployeeID INT           -- who performs the assignment (must be a Manager)
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM CONVERSATION WHERE ConversationID = @ConversationID)
        THROW 50050, N'Conversation not found.', 1;
    IF NOT EXISTS (SELECT 1 FROM EMPLOYEE WHERE EmployeeID = @EmployeeID)
        THROW 50003, N'Employee not found.', 1;
    IF NOT EXISTS (SELECT 1 FROM ACCOUNT
                   WHERE EmployeeID = @ActorEmployeeID AND Role = N'Manager' AND IsActive = 1)
        THROW 50053, N'Only a manager can assign a conversation.', 1;

    UPDATE CONVERSATION SET AssignedEmployeeID = @EmployeeID WHERE ConversationID = @ConversationID;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_CloseConversation
    @ConversationID INT,
    @EmployeeID     INT
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @status NVARCHAR(10), @assignee INT, @firstResponse DATETIME2(0);
    DECLARE @isManager BIT = CASE WHEN EXISTS (
        SELECT 1 FROM ACCOUNT WHERE EmployeeID = @EmployeeID AND Role = N'Manager' AND IsActive = 1)
        THEN 1 ELSE 0 END;

    SELECT @status = Status, @assignee = AssignedEmployeeID, @firstResponse = FirstResponseTime
    FROM CONVERSATION WHERE ConversationID = @ConversationID;

    IF @status IS NULL
        THROW 50050, N'Conversation not found.', 1;
    IF @status = N'Closed'
        THROW 50051, N'The conversation is closed.', 1;
    -- Same rule as a reply: before the first answer the pre-filled owner is only a hint.
    IF @firstResponse IS NOT NULL AND ISNULL(@assignee, @EmployeeID) <> @EmployeeID AND @isManager = 0
        THROW 50053, N'The employee is not the assignee of this conversation.', 1;

    UPDATE CONVERSATION
    SET Status = N'Closed', ClosedTime = SYSDATETIME(), ClosedByEmployeeID = @EmployeeID
    WHERE ConversationID = @ConversationID;
END;
GO

-- The daily/hourly job. One run must reach the right escalation level, not one level per run.
CREATE OR ALTER PROCEDURE dbo.sp_RunChatJobs
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @now DATETIME2(0) = SYSDATETIME();

    DECLARE @l1 INT = 0, @l2 INT = 0, @closed INT = 0;

    -- Level 2 first: a conversation waiting longer than EscalateHours jumps straight to 2.
    UPDATE c
    SET EscalationLevel = 2
    FROM CONVERSATION c
    JOIN vw_ConversationInbox i ON i.ConversationID = c.ConversationID
    WHERE i.IsAwaitingReply = 1
      AND i.WaitingMinutes >= i.EscalateHours * 60
      AND c.EscalationLevel < 2;
    SET @l2 = @@ROWCOUNT;

    UPDATE c
    SET EscalationLevel = 1
    FROM CONVERSATION c
    JOIN vw_ConversationInbox i ON i.ConversationID = c.ConversationID
    WHERE i.IsAwaitingReply = 1
      AND i.WaitingMinutes >= i.FirstResponseHours * 60
      AND i.WaitingMinutes <  i.EscalateHours * 60
      AND c.EscalationLevel = 0;
    SET @l1 = @@ROWCOUNT;

    UPDATE CONVERSATION
    SET Status = N'Closed', ClosedTime = @now
    WHERE Status IN (N'Waiting', N'Open')
      AND ISNULL(LastMessageTime, OpenedTime) < DATEADD(DAY, -14, @now);
    SET @closed = @@ROWCOUNT;

    SELECT @l1 AS EscalatedLevel1, @l2 AS EscalatedLevel2, @closed AS AutoClosed;
END;
GO

/* ====================== 4. TRIGGER ====================== */

-- The last line of defence: no message into a closed conversation, no message from a customer
-- of another conversation, and the conversation timestamps are always right.
CREATE OR ALTER TRIGGER dbo.trg_Message_Validate
ON dbo.MESSAGE
AFTER INSERT
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (SELECT 1 FROM inserted i
               JOIN CONVERSATION c ON c.ConversationID = i.ConversationID
               WHERE c.Status = N'Closed')
        THROW 50051, N'The conversation is closed.', 1;

    IF EXISTS (SELECT 1 FROM inserted i
               JOIN CONVERSATION c ON c.ConversationID = i.ConversationID
               WHERE i.SenderType = N'Customer' AND i.SenderCustomerID <> c.CustomerID)
        THROW 50055, N'The customer does not belong to this conversation.', 1;

    UPDATE c
    SET LastMessageTime = CASE WHEN c.LastMessageTime IS NULL OR c.LastMessageTime < x.LastTime
                               THEN x.LastTime ELSE c.LastMessageTime END,
        LastCustomerMessageTime = CASE WHEN x.LastCustomerTime IS NULL THEN c.LastCustomerMessageTime
                                       WHEN c.LastCustomerMessageTime IS NULL
                                            OR c.LastCustomerMessageTime < x.LastCustomerTime
                                       THEN x.LastCustomerTime ELSE c.LastCustomerMessageTime END
    FROM CONVERSATION c
    JOIN (SELECT i.ConversationID,
                 MAX(i.SentTime) AS LastTime,
                 MAX(CASE WHEN i.SenderType = N'Customer' THEN i.SentTime END) AS LastCustomerTime
          FROM inserted i
          GROUP BY i.ConversationID) x ON x.ConversationID = c.ConversationID;
END;
GO

/* ====================== 5. PERMISSIONS ====================== */
-- role_Manager already has SELECT / INSERT / UPDATE / DELETE / EXECUTE on schema dbo (file 02).
-- Sales and Support read the conversations and write ONLY through the procedures: no INSERT on
-- CONVERSATION / MESSAGE, so "one open conversation", auto-claim and the SLA cannot be bypassed.

GRANT SELECT ON dbo.CONVERSATION        TO role_Sales;
GRANT SELECT ON dbo.MESSAGE             TO role_Sales;
GRANT SELECT ON dbo.CHAT_POLICY         TO role_Sales;
GRANT SELECT ON dbo.vw_ConversationInbox TO role_Sales;
GRANT EXECUTE ON dbo.sp_SendCustomerMessage   TO role_Sales;
GRANT EXECUTE ON dbo.sp_SendStaffMessage      TO role_Sales;
GRANT EXECUTE ON dbo.sp_StartConversationByStaff TO role_Sales;
GRANT EXECUTE ON dbo.sp_CloseConversation     TO role_Sales;
GO

GRANT SELECT ON dbo.CONVERSATION        TO role_Support;
GRANT SELECT ON dbo.MESSAGE             TO role_Support;
GRANT SELECT ON dbo.CHAT_POLICY         TO role_Support;
GRANT SELECT ON dbo.vw_ConversationInbox TO role_Support;
GRANT EXECUTE ON dbo.sp_SendCustomerMessage   TO role_Support;
GRANT EXECUTE ON dbo.sp_SendStaffMessage      TO role_Support;
GRANT EXECUTE ON dbo.sp_StartConversationByStaff TO role_Support;
GRANT EXECUTE ON dbo.sp_CloseConversation     TO role_Support;
GO

/* ====================== 6. SMOKE TEST (optional - uncomment and run by hand) ======================
DECLARE @cust INT = (SELECT TOP 1 CustomerID FROM CUSTOMER WHERE IsActive = 1 ORDER BY CustomerID);
DECLARE @staff INT = (SELECT TOP 1 e.EmployeeID FROM EMPLOYEE e
                      JOIN ACCOUNT a ON a.EmployeeID = e.EmployeeID
                      WHERE a.Role = N'Sales' ORDER BY e.EmployeeID);

EXEC dbo.sp_SendCustomerMessage @CustomerID = @cust, @Body = N'Cho tôi hỏi về hợp đồng';
SELECT * FROM dbo.vw_ConversationInbox ORDER BY ConversationID DESC;
EXEC dbo.sp_SendStaffMessage @ConversationID = 1, @EmployeeID = @staff, @Body = N'Dạ em nghe ạ';
SELECT * FROM dbo.vw_ConversationInbox WHERE ConversationID = 1;
EXEC dbo.sp_RunChatJobs;
=================================================================================================== */
