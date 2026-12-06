/* =====================================================================
   File 7/7: CUSTOMER CARE ENHANCEMENT (care lifecycle, automation, SLA, surveys, KPIs)
   RUN ORDER: 01 -> 02 -> 03 -> 04 -> 05 -> 06_PortalChat -> 07_CareEnhancement
   Requires SQL Server 2016 SP1+ (CREATE OR ALTER) and file 06 (the customer timeline reads
   CONVERSATION / MESSAGE and the customer-delete trigger removes them).
   The USE statement follows file 06: a test copy of this file is run with the database name
   replaced (see ccm-workflow), not by editing the original.
   Safe to run again: sections 1-4 (tables, columns, data migration) are skipped when CARE.Status
   already exists; sections 5-9 (function / views / procedures / triggers / permissions) are re-created.
   If a first run fails half-way, rebuild the database with 01-06 and run this file again.

   WHAT CHANGES
   - CARE becomes a task with a lifecycle: Planned -> Done | Cancelled (+ assignee, scheduled date,
     links to contract / feedback / contact person, and the rule that generated it).
     Old rows stay valid: they become Status = 'Done'; the latest legacy NextAppointmentDate of each
     active customer becomes a Planned task, so the schedule screen keeps working.
     NOTE for the web app: every query that lists care HISTORY (customer detail tab, /portal/care,
     /care) must filter Status = 'Done' - Planned / Cancelled rows are internal and have CareDate NULL.
     An INSERT that creates a Planned task must pass CareDate = NULL and EmployeeID = NULL
     explicitly (the old DEFAULT GETDATE() on CareDate is kept for legacy inserts). Use sp_AddCareTask.
   - CONTACT / CARE / FEEDBACK are linked (CareID, ContractID, FeedbackID, ContactPersonID).
   - New tables: CUSTOMER_CONTACT_PERSON, CARE_RULE, CARE_POLICY, SLA_POLICY, CUSTOMER_SURVEY,
     FEEDBACK_HISTORY. There is NO notification table: the bell is computed from views, like today
     (see vw_CareAlerts, vw_MyCareTasks, vw_FeedbackSla).
   - New logic: sp_GenerateCareTasks (rules -> tasks), SLA due dates, escalation levels,
     low-score survey -> complaint, KPI report, customer health view, chat in the customer timeline.
     vw_PendingSurvey lists the surveys a customer still has to answer (last 90 days), so the portal
     does not invite the whole archive on the first run. Generated tasks never get a past date.
   - Background job: call sp_RunCareJobs from the same hosted service that calls sp_ExpireContracts
     (there is no SQL Agent).

   NEW ERROR CODES (THROW) - add them to schema.md and Utils.TranslateSqlError
     50032 Care task not found                   50036 Invalid survey source
     50033 Care task is not in "Planned" status  50037 A survey already exists for this source
     50034 Invalid schedule date                 50038 A reason is required
     50035 Invalid contact person                50039 Linked record belongs to another customer
     50040 Invalid care type (the web app maps 50026, which file 02 reserved for an invalid care
           type, to "the care type is in use", so this file must not reuse it)
   (50006 / 50007 / 50025 from file 02 are reused. 50050-50055 belong to file 06.)
   ===================================================================== */
USE CustomerCareDB;
GO
-- already applied? then skip sections 1-4 (switched off again before section 5)
IF COL_LENGTH(N'dbo.CARE', N'Status') IS NOT NULL SET NOEXEC ON;
GO

/* ====================== 1. REFERENCE TABLES ====================== */

-- 1a. Care types needed by the automatic rules (the 7 types from file 03 stay as they are)
INSERT INTO CARE_TYPE (TypeName, RequiresSurvey, IsActive, SortOrder) VALUES
(N'Welcome',       0, 1, 8),
(N'FollowUp',      1, 1, 9),    -- after a feedback is resolved; may carry a satisfaction score
(N'PeriodicCheck', 0, 1, 10);   -- regular check-in for customers not cared for recently
GO

-- 1b. How long each tier may go without a care activity (drives NoRecentCare + vw_NeglectedCustomers)
CREATE TABLE CARE_POLICY (
    Tier                NVARCHAR(50) NOT NULL PRIMARY KEY,
    MaxDaysWithoutCare  INT NOT NULL,
    CONSTRAINT CHK_CarePolicy_Tier CHECK (Tier IN (N'Standard', N'Silver', N'Gold', N'Diamond')),
    CONSTRAINT CHK_CarePolicy_Days CHECK (MaxDaysWithoutCare BETWEEN 7 AND 730)
);
GO
INSERT INTO CARE_POLICY (Tier, MaxDaysWithoutCare) VALUES
(N'Diamond', 30), (N'Gold', 60), (N'Silver', 90), (N'Standard', 180);
GO

-- 1c. Service level per feedback priority (1 High | 2 Medium | 3 Low)
CREATE TABLE SLA_POLICY (
    Priority           TINYINT NOT NULL PRIMARY KEY,
    FirstResponseHours INT NOT NULL,       -- an employee must be assigned within this time
    ResolveHours       INT NOT NULL,       -- the feedback must be resolved within this time
    CONSTRAINT CHK_Sla_Priority CHECK (Priority IN (1, 2, 3)),
    CONSTRAINT CHK_Sla_Hours    CHECK (FirstResponseHours > 0 AND ResolveHours >= FirstResponseHours)
);
GO
INSERT INTO SLA_POLICY (Priority, FirstResponseHours, ResolveHours) VALUES
(1, 4, 24), (2, 8, 72), (3, 24, 168);
GO

-- 1d. Rules that generate care tasks automatically (run by sp_GenerateCareTasks)
--     OffsetDays: days added to the event date (negative = before). The event date is:
--       Birthday          -> the customer's birthday (individual customers)
--       ContractExpiring  -> EndDate of an Active contract          (OffsetDays <= 0)
--       ContractActivated -> CompletedDate of an Active contract    (OffsetDays >= 0)
--       FeedbackResolved  -> ResolvedDate of a feedback             (OffsetDays >= 0)
--       NoRecentCare      -> today; the limit comes from CARE_POLICY (OffsetDays = 0)
CREATE TABLE CARE_RULE (
    RuleID        INT IDENTITY(1,1) PRIMARY KEY,
    RuleName      NVARCHAR(100) NOT NULL UNIQUE,   -- copied into CARE.Content of the generated task
    CareType      NVARCHAR(80)  NOT NULL,
    TriggerEvent  NVARCHAR(30)  NOT NULL,
    OffsetDays    INT NOT NULL DEFAULT 0,
    TierFilter    NVARCHAR(50) NULL,               -- NULL = every tier
    IsActive      BIT NOT NULL DEFAULT 1,
    CONSTRAINT FK_CareRule_Type FOREIGN KEY (CareType) REFERENCES CARE_TYPE(TypeName) ON UPDATE CASCADE,
    CONSTRAINT CHK_CareRule_Event CHECK (TriggerEvent IN
        (N'Birthday', N'ContractExpiring', N'ContractActivated', N'FeedbackResolved', N'NoRecentCare')),
    CONSTRAINT CHK_CareRule_Tier   CHECK (TierFilter IS NULL OR TierFilter IN (N'Standard', N'Silver', N'Gold', N'Diamond')),
    CONSTRAINT CHK_CareRule_Offset CHECK (
           (TriggerEvent = N'ContractExpiring'  AND OffsetDays BETWEEN -365 AND 0)
        OR (TriggerEvent IN (N'ContractActivated', N'FeedbackResolved') AND OffsetDays BETWEEN 0 AND 365)
        OR (TriggerEvent = N'Birthday'          AND OffsetDays BETWEEN -30 AND 30)
        OR (TriggerEvent = N'NoRecentCare'      AND OffsetDays = 0))
);
GO
INSERT INTO CARE_RULE (RuleName, CareType, TriggerEvent, OffsetDays) VALUES
(N'Renewal reminder - 60 days before expiry', N'RenewalReminder', N'ContractExpiring', -60),
(N'Renewal talk - 30 days before expiry',     N'Renewal',         N'ContractExpiring', -30),
(N'Renewal last call - 7 days before expiry', N'RenewalReminder', N'ContractExpiring', -7),
(N'Welcome call - 3 days after activation',   N'AfterSales',      N'ContractActivated', 3),
(N'Satisfaction survey - 30 days after activation', N'Survey',    N'ContractActivated', 30),
(N'Follow-up - 2 days after feedback resolved', N'FollowUp',      N'FeedbackResolved', 2),
(N'Birthday greeting',                        N'Birthday',        N'Birthday', 0),
(N'Periodic check-in (tier policy)',          N'PeriodicCheck',   N'NoRecentCare', 0);
GO

/* ====================== 2. NEW TABLES ====================== */

-- 2a. Contact persons of a customer (mainly for Business customers: decision maker, IT, accounting...)
CREATE TABLE CUSTOMER_CONTACT_PERSON (
    ContactPersonID  INT IDENTITY(1,1) PRIMARY KEY,
    CustomerID       INT NOT NULL,
    FullName         NVARCHAR(100) NOT NULL,
    Position         NVARCHAR(100) NULL,
    Role             NVARCHAR(20) NOT NULL DEFAULT N'Other',
    Email            NVARCHAR(100) NULL,
    Phone            NVARCHAR(15) NULL,
    DateOfBirth      DATE NULL,
    IsPrimary        BIT NOT NULL DEFAULT 0,
    IsActive         BIT NOT NULL DEFAULT 1,
    CreatedDate      DATE NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_ContactPerson_Customer FOREIGN KEY (CustomerID) REFERENCES CUSTOMER(CustomerID),
    CONSTRAINT CHK_ContactPerson_Role    CHECK (Role IN (N'Decision', N'Technical', N'Accounting', N'Other')),
    CONSTRAINT CHK_ContactPerson_Email   CHECK (Email IS NULL OR Email LIKE N'_%@_%._%'),
    CONSTRAINT CHK_ContactPerson_Phone   CHECK (Phone IS NULL OR (Phone NOT LIKE N'%[^0-9]%' AND LEN(Phone) BETWEEN 9 AND 11)),
    CONSTRAINT CHK_ContactPerson_Contact CHECK (Email IS NOT NULL OR Phone IS NOT NULL),
    CONSTRAINT CHK_ContactPerson_Dob     CHECK (DateOfBirth IS NULL OR DateOfBirth < CreatedDate),
    CONSTRAINT CHK_ContactPerson_Primary CHECK (IsPrimary = 0 OR IsActive = 1)
);
GO
CREATE UNIQUE INDEX UX_ContactPerson_Primary ON CUSTOMER_CONTACT_PERSON(CustomerID) WHERE IsPrimary = 1;   -- one primary person per customer
CREATE INDEX IDX_ContactPerson_Customer ON CUSTOMER_CONTACT_PERSON(CustomerID);
GO

-- 2b. Satisfaction survey. One survey answers at most ONE event: a care task, a feedback or a service request.
--     Channel 'Portal' = the customer answered by himself; 'Staff' = an employee typed the answer.
CREATE TABLE CUSTOMER_SURVEY (
    SurveyID               INT IDENTITY(1,1) PRIMARY KEY,
    CustomerID             INT NOT NULL,
    CareID                 INT NULL,
    FeedbackID             INT NULL,
    ServiceRequestID       INT NULL,
    CsatScore              TINYINT NOT NULL,          -- 1-5
    NpsScore               TINYINT NULL,              -- 0-10 ("would you recommend us?")
    Comment                NVARCHAR(500) NULL,
    Channel                NVARCHAR(10) NOT NULL DEFAULT N'Portal',
    SubmittedByEmployeeID  INT NULL,
    SubmittedTime          DATETIME2(0) NOT NULL DEFAULT SYSDATETIME(),
    CONSTRAINT FK_Survey_Customer       FOREIGN KEY (CustomerID) REFERENCES CUSTOMER(CustomerID),
    CONSTRAINT FK_Survey_Care           FOREIGN KEY (CareID) REFERENCES CARE(CareID),
    CONSTRAINT FK_Survey_Feedback       FOREIGN KEY (FeedbackID) REFERENCES FEEDBACK(FeedbackID),
    CONSTRAINT FK_Survey_ServiceRequest FOREIGN KEY (ServiceRequestID) REFERENCES SERVICE_REQUEST(RequestID),
    CONSTRAINT FK_Survey_Employee       FOREIGN KEY (SubmittedByEmployeeID) REFERENCES EMPLOYEE(EmployeeID),
    CONSTRAINT CHK_Survey_Csat    CHECK (CsatScore BETWEEN 1 AND 5),
    CONSTRAINT CHK_Survey_Nps     CHECK (NpsScore IS NULL OR NpsScore BETWEEN 0 AND 10),
    CONSTRAINT CHK_Survey_Channel CHECK (Channel IN (N'Portal', N'Staff')),
    CONSTRAINT CHK_Survey_Actor   CHECK ((Channel = N'Staff' AND SubmittedByEmployeeID IS NOT NULL)
                                      OR (Channel <> N'Staff' AND SubmittedByEmployeeID IS NULL)),
    CONSTRAINT CHK_Survey_OneSource CHECK (
        (CASE WHEN CareID IS NULL THEN 0 ELSE 1 END)
      + (CASE WHEN FeedbackID IS NULL THEN 0 ELSE 1 END)
      + (CASE WHEN ServiceRequestID IS NULL THEN 0 ELSE 1 END) <= 1)
);
GO
CREATE UNIQUE INDEX UX_Survey_Care           ON CUSTOMER_SURVEY(CareID) WHERE CareID IS NOT NULL;
CREATE UNIQUE INDEX UX_Survey_Feedback       ON CUSTOMER_SURVEY(FeedbackID) WHERE FeedbackID IS NOT NULL;
CREATE UNIQUE INDEX UX_Survey_ServiceRequest ON CUSTOMER_SURVEY(ServiceRequestID) WHERE ServiceRequestID IS NOT NULL;
CREATE INDEX IDX_Survey_Customer_Time ON CUSTOMER_SURVEY(CustomerID, SubmittedTime);
GO

-- 2c. Status / assignee history of a feedback (AUDIT_LOG is generic; this gives a per-feedback timeline)
CREATE TABLE FEEDBACK_HISTORY (
    HistoryID            BIGINT IDENTITY(1,1) PRIMARY KEY,
    FeedbackID           INT NOT NULL,
    OldStatus            NVARCHAR(50) NULL,           -- NULL = the row that records creation
    NewStatus            NVARCHAR(50) NOT NULL,
    OldEmployeeID        INT NULL,
    NewEmployeeID        INT NULL,
    ChangedByEmployeeID  INT NULL,                    -- from SESSION_CONTEXT; NULL = unknown / system
    ChangedTime          DATETIME2(0) NOT NULL DEFAULT SYSDATETIME(),
    Note                 NVARCHAR(500) NULL,
    CONSTRAINT FK_FeedbackHistory_Feedback FOREIGN KEY (FeedbackID) REFERENCES FEEDBACK(FeedbackID) ON DELETE CASCADE,
    CONSTRAINT FK_FeedbackHistory_Changer  FOREIGN KEY (ChangedByEmployeeID) REFERENCES EMPLOYEE(EmployeeID)
);
GO
CREATE INDEX IDX_FeedbackHistory_Feedback ON FEEDBACK_HISTORY(FeedbackID, ChangedTime);
GO

/* ====================== 3. ALTER EXISTING TABLES ====================== */

-- 3a. CARE -> task with a lifecycle
ALTER TABLE CARE DROP CONSTRAINT CHK_Care_NextAppointment;     -- re-created below (NULL-safe)
DROP INDEX IDX_Care_EmployeeID ON CARE;                        -- indexes on the two columns are dropped and
DROP INDEX IDX_Care_CustomerID_CareDate ON CARE;               -- re-created, so ALTER COLUMN cannot be blocked by them
GO
ALTER TABLE CARE ALTER COLUMN EmployeeID INT NULL;             -- the performer is unknown while Planned
ALTER TABLE CARE ALTER COLUMN CareDate DATE NULL;              -- the real date is unknown while Planned
GO
CREATE INDEX IDX_Care_EmployeeID        ON CARE(EmployeeID);
CREATE INDEX IDX_Care_CustomerID_CareDate ON CARE(CustomerID, CareDate);
GO
ALTER TABLE CARE ADD
    Status              NVARCHAR(20)  NOT NULL CONSTRAINT DF_Care_Status DEFAULT N'Done',   -- legacy rows = Done
    AssignedEmployeeID  INT           NULL,
    ScheduledDate       DATE          NULL,
    ContractID          INT           NULL,
    FeedbackID          INT           NULL,
    ContactPersonID     INT           NULL,
    RuleID              INT           NULL,        -- the rule that generated the task (NULL = created by hand)
    SourceKey           NVARCHAR(100) NULL,        -- identifies the event, so a rule never creates the same task twice
    CancelReason        NVARCHAR(300) NULL;
GO
ALTER TABLE CARE ADD
    CONSTRAINT FK_Care_Assigned      FOREIGN KEY (AssignedEmployeeID) REFERENCES EMPLOYEE(EmployeeID),
    CONSTRAINT FK_Care_Contract      FOREIGN KEY (ContractID)         REFERENCES CONTRACT(ContractID),
    CONSTRAINT FK_Care_Feedback      FOREIGN KEY (FeedbackID)         REFERENCES FEEDBACK(FeedbackID),
    CONSTRAINT FK_Care_ContactPerson FOREIGN KEY (ContactPersonID)    REFERENCES CUSTOMER_CONTACT_PERSON(ContactPersonID),
    CONSTRAINT FK_Care_Rule          FOREIGN KEY (RuleID)             REFERENCES CARE_RULE(RuleID),
    CONSTRAINT CHK_Care_Status       CHECK (Status IN (N'Planned', N'Done', N'Cancelled')),
    CONSTRAINT CHK_Care_PlannedShape CHECK (Status <> N'Planned'
        OR (ScheduledDate IS NOT NULL AND AssignedEmployeeID IS NOT NULL AND CareDate IS NULL AND EmployeeID IS NULL)),
    CONSTRAINT CHK_Care_DoneShape    CHECK (Status <> N'Done' OR (CareDate IS NOT NULL AND EmployeeID IS NOT NULL)),
    CONSTRAINT CHK_Care_CancelShape  CHECK (Status <> N'Cancelled' OR CancelReason IS NOT NULL),
    CONSTRAINT CHK_Care_ScoreDone    CHECK (SatisfactionScore IS NULL OR Status = N'Done'),
    CONSTRAINT CHK_Care_NextAppointment CHECK (NextAppointmentDate IS NULL OR CareDate IS NULL OR NextAppointmentDate >= CareDate);
GO
-- A rule can create one task per customer per event
CREATE UNIQUE INDEX UX_Care_RuleEvent ON CARE(RuleID, CustomerID, SourceKey) WHERE SourceKey IS NOT NULL;
CREATE INDEX IDX_Care_Status_Scheduled ON CARE(Status, ScheduledDate) INCLUDE (AssignedEmployeeID, CustomerID);
CREATE INDEX IDX_Care_Assigned         ON CARE(AssignedEmployeeID, Status);
CREATE INDEX IDX_Care_Contract         ON CARE(ContractID) WHERE ContractID IS NOT NULL;
GO

-- 3b. CONTACT -> direction + links
ALTER TABLE CONTACT ADD
    Direction        NVARCHAR(10) NOT NULL CONSTRAINT DF_Contact_Direction DEFAULT N'Outbound',
    CareID           INT NULL,
    ContractID       INT NULL,
    FeedbackID       INT NULL,
    ContactPersonID  INT NULL;
GO
ALTER TABLE CONTACT ADD
    CONSTRAINT CHK_Contact_Direction     CHECK (Direction IN (N'Inbound', N'Outbound')),
    CONSTRAINT FK_Contact_Care           FOREIGN KEY (CareID)          REFERENCES CARE(CareID),
    CONSTRAINT FK_Contact_Contract       FOREIGN KEY (ContractID)      REFERENCES CONTRACT(ContractID),
    CONSTRAINT FK_Contact_Feedback       FOREIGN KEY (FeedbackID)      REFERENCES FEEDBACK(FeedbackID),
    CONSTRAINT FK_Contact_ContactPerson  FOREIGN KEY (ContactPersonID) REFERENCES CUSTOMER_CONTACT_PERSON(ContactPersonID);
GO
CREATE INDEX IDX_Contact_Care     ON CONTACT(CareID)     WHERE CareID IS NOT NULL;
CREATE INDEX IDX_Contact_Feedback ON CONTACT(FeedbackID) WHERE FeedbackID IS NOT NULL;
GO

-- 3c. FEEDBACK -> SLA tracking
ALTER TABLE FEEDBACK ADD
    Channel            NVARCHAR(20) NULL,            -- how it arrived
    FirstResponseTime  DATETIME NULL,                -- = the moment an employee was first assigned
    EscalationLevel    TINYINT NOT NULL CONSTRAINT DF_Feedback_Escalation DEFAULT 0;
GO
ALTER TABLE FEEDBACK ADD
    CONSTRAINT CHK_Feedback_Channel    CHECK (Channel IS NULL OR Channel IN (N'Portal', N'Phone', N'Email', N'Zalo', N'InPerson', N'Survey', N'Other')),
    CONSTRAINT CHK_Feedback_Escalation CHECK (EscalationLevel BETWEEN 0 AND 2),   -- 1 = overdue, 2 = overdue 2+ days
    CONSTRAINT FK_Feedback_Sla         FOREIGN KEY (Priority) REFERENCES SLA_POLICY(Priority);
GO

/* ====================== 4. MIGRATE EXISTING DATA ====================== */

-- 4a. Each active customer's latest legacy appointment becomes a Planned task
--     (the old vw_CareSchedule showed exactly that record). Legacy NextAppointmentDate columns are kept
--     for history but are no longer read by the views.
INSERT INTO CARE (CustomerID, EmployeeID, CareDate, CareType, Content, Status, AssignedEmployeeID, ScheduledDate, SourceKey)
SELECT c.CustomerID, NULL, NULL, c.CareType,
       N'Appointment carried over from care #' + CAST(c.CareID AS NVARCHAR(10)),
       N'Planned', c.EmployeeID, c.NextAppointmentDate, CONCAT(N'L', c.CareID)
FROM CARE c
JOIN CUSTOMER k ON k.CustomerID = c.CustomerID AND k.IsActive = 1
WHERE c.Status = N'Done'
  AND c.NextAppointmentDate IS NOT NULL
  AND c.EmployeeID IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM CARE c2
                  WHERE c2.CustomerID = c.CustomerID AND c2.Status = N'Done'
                    AND (c2.CareDate > c.CareDate OR (c2.CareDate = c.CareDate AND c2.CareID > c.CareID)));
GO

-- 4b. Feedback: first-response time (approximation for rows that already have an assignee) + baseline history row
UPDATE FEEDBACK SET FirstResponseTime = CreatedTime WHERE EmployeeID IS NOT NULL AND FirstResponseTime IS NULL;
GO
INSERT INTO FEEDBACK_HISTORY (FeedbackID, OldStatus, NewStatus, OldEmployeeID, NewEmployeeID, ChangedTime, Note)
SELECT FeedbackID, NULL, FeedbackStatus, NULL, EmployeeID, CAST(CreatedTime AS DATETIME2(0)), N'Baseline when history tracking was introduced'
FROM FEEDBACK;
GO

SET NOEXEC OFF;
GO

/* ====================== 5. FUNCTION ====================== */

-- Birthday of a date of birth in a given year (29 Feb -> 28 Feb in a non-leap year)
CREATE OR ALTER FUNCTION dbo.fn_BirthdayInYear (@Dob DATE, @Year INT)
RETURNS DATE
AS
BEGIN
    RETURN CASE WHEN MONTH(@Dob) = 2 AND DAY(@Dob) = 29
                     AND NOT ((@Year % 4 = 0 AND @Year % 100 <> 0) OR @Year % 400 = 0)
                THEN DATEFROMPARTS(@Year, 2, 28)
                ELSE DATEFROMPARTS(@Year, MONTH(@Dob), DAY(@Dob)) END;
END;
GO

/* ====================== 6. VIEWS ====================== */

-- All satisfaction answers in one place. A care score that was also saved as a survey is counted once.
CREATE OR ALTER VIEW dbo.vw_SatisfactionScores
AS
SELECT c.CustomerID, c.CareDate AS EventDate, CAST(c.SatisfactionScore AS TINYINT) AS Csat,
       CAST(NULL AS TINYINT) AS Nps, N'Care' AS Source, c.EmployeeID
FROM CARE c
WHERE c.Status = N'Done' AND c.SatisfactionScore IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM CUSTOMER_SURVEY s WHERE s.CareID = c.CareID)
UNION ALL
SELECT s.CustomerID, CAST(s.SubmittedTime AS DATE), s.CsatScore, s.NpsScore, N'Survey', s.SubmittedByEmployeeID
FROM CUSTOMER_SURVEY s;
GO

-- Surveys the customer has not answered yet: a Done care task whose type requires a survey and that
-- has no CUSTOMER_SURVEY row. Only the last 90 days, so a first run does not invite the whole archive.
-- Drives /portal/surveys and the portal bell.
CREATE OR ALTER VIEW dbo.vw_PendingSurvey
AS
SELECT c.CareID, c.CustomerID, k.CustomerName, k.Email,
       c.CareType, c.CareDate AS EventDate, c.EmployeeID, n.FullName AS EmployeeName
FROM CARE c
JOIN CUSTOMER  k ON k.CustomerID = c.CustomerID AND k.IsActive = 1
JOIN CARE_TYPE t ON t.TypeName = c.CareType AND t.RequiresSurvey = 1
LEFT JOIN EMPLOYEE n ON n.EmployeeID = c.EmployeeID
WHERE c.Status = N'Done'
  AND c.CareDate IS NOT NULL
  AND c.CareDate >= DATEADD(DAY, -90, CAST(GETDATE() AS DATE))
  AND NOT EXISTS (SELECT 1 FROM CUSTOMER_SURVEY s WHERE s.CareID = c.CareID);
GO

-- Same columns as before; now driven by Planned tasks (overdue, today, next 7 days; active customers only)
CREATE OR ALTER VIEW dbo.vw_CareSchedule
AS
SELECT c.CareID, c.CustomerID, k.CustomerName, k.Phone,
       c.AssignedEmployeeID AS EmployeeID, n.FullName,
       c.CareType, c.Content, c.ScheduledDate AS NextAppointmentDate,
       CASE WHEN c.ScheduledDate <  CAST(GETDATE() AS DATE) THEN N'Overdue'
            WHEN c.ScheduledDate =  CAST(GETDATE() AS DATE) THEN N'Today'
            ELSE N'Upcoming' END AS ScheduleStatus
FROM CARE c
JOIN CUSTOMER k ON k.CustomerID = c.CustomerID AND k.IsActive = 1
JOIN EMPLOYEE n ON n.EmployeeID = c.AssignedEmployeeID
WHERE c.Status = N'Planned'
  AND c.ScheduledDate <= DATEADD(DAY, 7, CAST(GETDATE() AS DATE));
GO

-- "My tasks" screen: every open task (filter by AssignedEmployeeID), richer than vw_CareSchedule
CREATE OR ALTER VIEW dbo.vw_MyCareTasks
AS
SELECT c.CareID, c.CustomerID, k.CustomerName, k.Phone, k.Tier,
       c.AssignedEmployeeID, n.FullName AS AssignedName,
       c.CareType, c.Content, c.ScheduledDate,
       DATEDIFF(DAY, CAST(GETDATE() AS DATE), c.ScheduledDate) AS DaysUntilDue,
       CASE WHEN c.ScheduledDate <  CAST(GETDATE() AS DATE) THEN N'Overdue'
            WHEN c.ScheduledDate =  CAST(GETDATE() AS DATE) THEN N'Today'
            WHEN c.ScheduledDate <= DATEADD(DAY, 7, CAST(GETDATE() AS DATE)) THEN N'Upcoming'
            ELSE N'Later' END AS ScheduleStatus,
       c.ContractID, c.FeedbackID, c.ContactPersonID, p.FullName AS ContactPersonName,
       c.RuleID, r.RuleName
FROM CARE c
JOIN CUSTOMER k ON k.CustomerID = c.CustomerID AND k.IsActive = 1
JOIN EMPLOYEE n ON n.EmployeeID = c.AssignedEmployeeID
LEFT JOIN CUSTOMER_CONTACT_PERSON p ON p.ContactPersonID = c.ContactPersonID
LEFT JOIN CARE_RULE r ON r.RuleID = c.RuleID
WHERE c.Status = N'Planned';
GO

-- Timeline for the customer page: contacts + completed care + feedback + service requests + chat
-- (one row per conversation, at its opening time) + surveys. New Category values: 'Chat', 'Survey'.
CREATE OR ALTER VIEW dbo.vw_InteractionHistory
AS
SELECT t.CustomerID, t.LogTime, t.Category, t.SubType, t.Content, t.Result, t.EmployeeID, n.FullName
FROM (
    SELECT CustomerID, ContactTime AS LogTime, N'Contact' AS Category, Channel AS SubType,
           Content AS Content, Result AS Result, EmployeeID
    FROM CONTACT
    UNION ALL
    SELECT CustomerID, CAST(CareDate AS DATETIME), N'Care', CareType, Content, Result, EmployeeID
    FROM CARE
    WHERE Status = N'Done'
    UNION ALL
    SELECT CustomerID, CreatedTime, N'Feedback', FeedbackType, Content, FeedbackStatus, EmployeeID
    FROM FEEDBACK
    UNION ALL
    SELECT CustomerID, CreatedTime, N'ServiceRequest', st.TypeName, r.Title, r.Status, r.AssignedEmployeeID
    FROM SERVICE_REQUEST r
    JOIN SERVICE_TYPE st ON st.ServiceTypeID = r.ServiceTypeID
    UNION ALL
    SELECT c.CustomerID, CAST(c.OpenedTime AS DATETIME), N'Chat', CAST(c.Status AS NVARCHAR(50)),
           CAST((SELECT TOP 1 m.Body FROM dbo.MESSAGE m WHERE m.ConversationID = c.ConversationID ORDER BY m.MessageID) AS NVARCHAR(500)),
           CAST(NULL AS NVARCHAR(200)), c.AssignedEmployeeID
    FROM dbo.CONVERSATION c
    UNION ALL
    SELECT CustomerID, CAST(SubmittedTime AS DATETIME), N'Survey', Channel, Comment,
           CAST(CONCAT(N'CSAT ', CsatScore, CASE WHEN NpsScore IS NULL THEN N'' ELSE CONCAT(N' | NPS ', NpsScore) END) AS NVARCHAR(200)),
           SubmittedByEmployeeID
    FROM CUSTOMER_SURVEY
) t
LEFT JOIN EMPLOYEE n ON n.EmployeeID = t.EmployeeID;
GO

-- Active customers whose last touch (Done care or Outbound contact) is longer ago than their tier allows
CREATE OR ALTER VIEW dbo.vw_NeglectedCustomers
AS
SELECT k.CustomerID, k.CustomerName, k.Phone, k.Tier, k.OwnerEmployeeID, e.FullName AS OwnerName,
       lc.LastCareDate,
       DATEDIFF(DAY, ISNULL(lc.LastCareDate, k.CreatedDate), CAST(GETDATE() AS DATE)) AS DaysSinceCare,
       p.MaxDaysWithoutCare,
       DATEDIFF(DAY, ISNULL(lc.LastCareDate, k.CreatedDate), CAST(GETDATE() AS DATE)) - p.MaxDaysWithoutCare AS DaysOverLimit
FROM CUSTOMER k
JOIN CARE_POLICY p ON p.Tier = k.Tier
CROSS APPLY (SELECT MAX(t.TouchDate) AS LastCareDate
             FROM (SELECT MAX(c.CareDate) AS TouchDate
                   FROM CARE c WHERE c.CustomerID = k.CustomerID AND c.Status = N'Done'
                   UNION ALL
                   SELECT MAX(CAST(tc.ContactTime AS DATE))
                   FROM CONTACT tc
                   WHERE tc.CustomerID = k.CustomerID AND tc.Direction = N'Outbound') t) lc
LEFT JOIN EMPLOYEE e ON e.EmployeeID = k.OwnerEmployeeID
WHERE k.IsActive = 1
  AND DATEDIFF(DAY, ISNULL(lc.LastCareDate, k.CreatedDate), CAST(GETDATE() AS DATE)) > p.MaxDaysWithoutCare;
GO

-- Open feedback with its SLA clock (first response = first assignment)
CREATE OR ALTER VIEW dbo.vw_FeedbackSla
AS
SELECT f.FeedbackID, f.CustomerID, k.CustomerName, f.Priority, f.FeedbackStatus,
       f.EmployeeID, n.FullName, f.CreatedTime, f.DueDate, f.FirstResponseTime, f.EscalationLevel,
       DATEADD(HOUR, s.FirstResponseHours, f.CreatedTime) AS FirstResponseDueTime,
       CASE WHEN f.FirstResponseTime IS NULL AND GETDATE() > DATEADD(HOUR, s.FirstResponseHours, f.CreatedTime) THEN 1
            WHEN f.FirstResponseTime > DATEADD(HOUR, s.FirstResponseHours, f.CreatedTime) THEN 1
            ELSE 0 END AS FirstResponseBreached,
       CASE WHEN f.DueDate < CAST(GETDATE() AS DATE) THEN 1 ELSE 0 END AS IsOverdue,
       CASE WHEN f.DueDate IS NULL THEN NULL
            ELSE DATEDIFF(HOUR, GETDATE(), DATEADD(DAY, 1, CAST(f.DueDate AS DATETIME))) END AS HoursUntilDue
FROM FEEDBACK f
JOIN CUSTOMER k   ON k.CustomerID = f.CustomerID
JOIN SLA_POLICY s ON s.Priority = f.Priority
LEFT JOIN EMPLOYEE n ON n.EmployeeID = f.EmployeeID
WHERE f.FeedbackStatus IN (N'New', N'InProgress');
GO

-- Everything that should show on a staff member's bell, one row per item (no notification table).
--   CareOverdue / CareToday : planned tasks of that employee
--   FeedbackOverdue         : open feedback past its due date; Level = EscalationLevel
--                             (managers: filter Level = 2; EmployeeID NULL = nobody assigned yet)
CREATE OR ALTER VIEW dbo.vw_CareAlerts
AS
SELECT t.AssignedEmployeeID AS EmployeeID,
       CASE WHEN t.ScheduledDate < CAST(GETDATE() AS DATE) THEN N'CareOverdue' ELSE N'CareToday' END AS AlertType,
       N'CARE' AS RefTable, t.CareID AS RefID, t.ScheduledDate AS AlertDate, CAST(0 AS TINYINT) AS Level
FROM dbo.vw_MyCareTasks t
WHERE t.ScheduledDate <= CAST(GETDATE() AS DATE)
UNION ALL
SELECT f.EmployeeID, N'FeedbackOverdue', N'FEEDBACK', f.FeedbackID, f.DueDate, f.EscalationLevel
FROM dbo.vw_FeedbackSla f
WHERE f.IsOverdue = 1;
GO

-- Customer health score 0-100, four parts of 25 points each:
--   recency of a touch (Done care or an Outbound contact, vs. tier policy)
--   latest satisfaction answer (15 when the customer never answered)
--   open / overdue feedback | time left on the nearest active contract
-- HealthStatus: >= 70 Good, >= 40 Watch, else AtRisk
-- Notes on purpose:
--   * A customer who wrote in (Inbound) is not "cared for"; only a care task or a contact the
--     staff started (Outbound) counts, so a logged phone call no longer drops the score.
--   * Scores fall with time only as a nudge: recency stops at 10 (never 0) and the satisfaction
--     part keeps the latest answer instead of expiring it after 90 days, so a happy but quiet
--     customer does not lose points without anything being wrong.
CREATE OR ALTER VIEW dbo.vw_CustomerHealth
AS
SELECT x.CustomerID, x.CustomerName, x.Tier, x.OwnerEmployeeID,
       x.RecencyPart, x.SatisfactionPart, x.FeedbackPart, x.ContractPart,
       t.HealthScore,
       CASE WHEN t.HealthScore >= 70 THEN N'Good' WHEN t.HealthScore >= 40 THEN N'Watch' ELSE N'AtRisk' END AS HealthStatus
FROM (
    SELECT k.CustomerID, k.CustomerName, k.Tier, k.OwnerEmployeeID,
           CASE WHEN lc.DaysSinceCare <= p.MaxDaysWithoutCare THEN 25
                WHEN lc.DaysSinceCare <= 2 * p.MaxDaysWithoutCare THEN 18
                ELSE 10 END AS RecencyPart,
           CASE WHEN sat.Csat IS NULL THEN 15
                ELSE CAST(ROUND((sat.Csat - 1) / 4.0 * 25, 0) AS INT) END AS SatisfactionPart,
           CASE WHEN fb.Overdue * 10 + fb.OpenNotOverdue * 5 >= 25 THEN 0
                ELSE 25 - fb.Overdue * 10 - fb.OpenNotOverdue * 5 END AS FeedbackPart,
           CASE WHEN ct.NextEnd IS NULL THEN 5
                WHEN DATEDIFF(DAY, CAST(GETDATE() AS DATE), ct.NextEnd) > 60 THEN 25
                WHEN DATEDIFF(DAY, CAST(GETDATE() AS DATE), ct.NextEnd) > 30 THEN 15
                ELSE 5 END AS ContractPart
    FROM CUSTOMER k
    JOIN CARE_POLICY p ON p.Tier = k.Tier
    CROSS APPLY (SELECT DATEDIFF(DAY,
                        ISNULL((SELECT MAX(t.TouchDate)
                                FROM (SELECT MAX(c.CareDate) AS TouchDate
                                      FROM CARE c WHERE c.CustomerID = k.CustomerID AND c.Status = N'Done'
                                      UNION ALL
                                      SELECT MAX(CAST(tc.ContactTime AS DATE))
                                      FROM CONTACT tc
                                      WHERE tc.CustomerID = k.CustomerID AND tc.Direction = N'Outbound') t),
                                 k.CreatedDate),
                        CAST(GETDATE() AS DATE)) AS DaysSinceCare) lc
    OUTER APPLY (SELECT TOP 1 CAST(v.Csat AS DECIMAL(4,2)) AS Csat
                 FROM dbo.vw_SatisfactionScores v
                 WHERE v.CustomerID = k.CustomerID
                 ORDER BY v.EventDate DESC, v.Csat DESC) sat
    CROSS APPLY (SELECT ISNULL(SUM(CASE WHEN f.DueDate < CAST(GETDATE() AS DATE) THEN 1 ELSE 0 END), 0) AS Overdue,
                        ISNULL(SUM(CASE WHEN f.DueDate IS NULL OR f.DueDate >= CAST(GETDATE() AS DATE) THEN 1 ELSE 0 END), 0) AS OpenNotOverdue
                 FROM FEEDBACK f
                 WHERE f.CustomerID = k.CustomerID AND f.FeedbackStatus IN (N'New', N'InProgress')) fb
    CROSS APPLY (SELECT MIN(h.EndDate) AS NextEnd
                 FROM CONTRACT h WHERE h.CustomerID = k.CustomerID AND h.Status = N'Active') ct
    WHERE k.IsActive = 1
) x
CROSS APPLY (SELECT x.RecencyPart + x.SatisfactionPart + x.FeedbackPart + x.ContractPart AS HealthScore) t;
GO

/* ====================== 7. PROCEDURES ====================== */

-- 7a. Rules -> care tasks. Looks at events from (today - @GraceDays) to (today + @LookaheadDays), so a missed
--     daily run is caught up, while very old events are ignored. Safe to run any number of times:
--     UX_Care_RuleEvent stops duplicates. Returns one row per rule that created tasks.
CREATE OR ALTER PROCEDURE dbo.sp_GenerateCareTasks
    @LookaheadDays INT = 7,
    @GraceDays     INT = 7
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Today DATE = CAST(GETDATE() AS DATE);
    DECLARE @From  DATE = DATEADD(DAY, -@GraceDays, @Today);
    DECLARE @To    DATE = DATEADD(DAY,  @LookaheadDays, @Today);
    -- last resort when neither the customer owner nor the contract employee is known
    DECLARE @Fallback INT = (SELECT TOP 1 EmployeeID FROM EMPLOYEE WHERE Position = N'Manager' ORDER BY EmployeeID);

    DECLARE @cand TABLE (RuleID INT, CareType NVARCHAR(80), CustomerID INT, AssigneeID INT,
                         ScheduledDate DATE, ContractID INT NULL, FeedbackID INT NULL, SourceKey NVARCHAR(100));
    DECLARE @created TABLE (CareID INT, AssignedEmployeeID INT, RuleID INT, ScheduledDate DATE);

    -- Birthday (individual customers; this year's and next year's birthday, so late December works)
    INSERT INTO @cand
    SELECT r.RuleID, r.CareType, k.CustomerID, COALESCE(k.OwnerEmployeeID, @Fallback), d.ScheduledDate,
           NULL, NULL, CONCAT(N'B', YEAR(d.ScheduledDate))
    FROM CARE_RULE r
    JOIN CUSTOMER k ON k.IsActive = 1 AND k.CustomerType = N'Individual' AND k.DateOfBirth IS NOT NULL
    CROSS APPLY (SELECT DATEADD(DAY, r.OffsetDays, dbo.fn_BirthdayInYear(k.DateOfBirth, y.Y)) AS ScheduledDate
                 FROM (VALUES (YEAR(@Today)), (YEAR(@Today) + 1)) y(Y)) d
    WHERE r.IsActive = 1 AND r.TriggerEvent = N'Birthday'
      AND (r.TierFilter IS NULL OR r.TierFilter = k.Tier)
      AND d.ScheduledDate BETWEEN @From AND @To;

    -- Contract about to expire (the key contains EndDate, so a renewed contract gets new reminders)
    INSERT INTO @cand
    SELECT r.RuleID, r.CareType, ct.CustomerID, COALESCE(k.OwnerEmployeeID, ct.EmployeeID, @Fallback),
           DATEADD(DAY, r.OffsetDays, ct.EndDate), ct.ContractID, NULL,
           CONCAT(N'C', ct.ContractID, N'-', CONVERT(CHAR(8), ct.EndDate, 112))
    FROM CARE_RULE r
    JOIN CONTRACT ct ON ct.Status = N'Active'
    JOIN CUSTOMER k  ON k.CustomerID = ct.CustomerID AND k.IsActive = 1
    WHERE r.IsActive = 1 AND r.TriggerEvent = N'ContractExpiring'
      AND (r.TierFilter IS NULL OR r.TierFilter = k.Tier)
      AND DATEADD(DAY, r.OffsetDays, ct.EndDate) BETWEEN @From AND @To;

    -- Contract activated (payment confirmed)
    INSERT INTO @cand
    SELECT r.RuleID, r.CareType, ct.CustomerID, COALESCE(k.OwnerEmployeeID, ct.EmployeeID, @Fallback),
           DATEADD(DAY, r.OffsetDays, COALESCE(ct.CompletedDate, ct.SignDate)), ct.ContractID, NULL,
           CONCAT(N'A', ct.ContractID)
    FROM CARE_RULE r
    JOIN CONTRACT ct ON ct.Status = N'Active'
    JOIN CUSTOMER k  ON k.CustomerID = ct.CustomerID AND k.IsActive = 1
    WHERE r.IsActive = 1 AND r.TriggerEvent = N'ContractActivated'
      AND (r.TierFilter IS NULL OR r.TierFilter = k.Tier)
      AND DATEADD(DAY, r.OffsetDays, COALESCE(ct.CompletedDate, ct.SignDate)) BETWEEN @From AND @To;

    -- Feedback resolved (compliments need no follow-up)
    INSERT INTO @cand
    SELECT r.RuleID, r.CareType, f.CustomerID, COALESCE(f.EmployeeID, k.OwnerEmployeeID, @Fallback),
           DATEADD(DAY, r.OffsetDays, f.ResolvedDate), NULL, f.FeedbackID, CONCAT(N'F', f.FeedbackID)
    FROM CARE_RULE r
    JOIN FEEDBACK f ON f.FeedbackStatus IN (N'Resolved', N'Closed') AND f.ResolvedDate IS NOT NULL
                   AND f.FeedbackType <> N'Compliment'
    JOIN CUSTOMER k ON k.CustomerID = f.CustomerID AND k.IsActive = 1
    WHERE r.IsActive = 1 AND r.TriggerEvent = N'FeedbackResolved'
      AND (r.TierFilter IS NULL OR r.TierFilter = k.Tier)
      AND DATEADD(DAY, r.OffsetDays, f.ResolvedDate) BETWEEN @From AND @To;

    -- No care for longer than the tier allows and nothing already planned: at most one task per month
    INSERT INTO @cand
    SELECT r.RuleID, r.CareType, k.CustomerID, COALESCE(k.OwnerEmployeeID, @Fallback), @Today,
           NULL, NULL, CONCAT(N'N', CONVERT(CHAR(6), @Today, 112))
    FROM CARE_RULE r
    JOIN CUSTOMER k ON k.IsActive = 1 AND (r.TierFilter IS NULL OR r.TierFilter = k.Tier)
    JOIN CARE_POLICY p ON p.Tier = k.Tier
    WHERE r.IsActive = 1 AND r.TriggerEvent = N'NoRecentCare'
      AND DATEDIFF(DAY, ISNULL((SELECT MAX(c.CareDate) FROM CARE c
                                WHERE c.CustomerID = k.CustomerID AND c.Status = N'Done'), k.CreatedDate), @Today)
          > p.MaxDaysWithoutCare
      AND NOT EXISTS (SELECT 1 FROM CARE c WHERE c.CustomerID = k.CustomerID AND c.Status = N'Planned');

    INSERT INTO CARE (CustomerID, EmployeeID, CareDate, CareType, Content, Status, AssignedEmployeeID,
                      ScheduledDate, ContractID, FeedbackID, RuleID, SourceKey)
    OUTPUT inserted.CareID, inserted.AssignedEmployeeID, inserted.RuleID, inserted.ScheduledDate INTO @created
    SELECT c.CustomerID, NULL, NULL, c.CareType, r.RuleName, N'Planned', c.AssigneeID,
           c.ScheduledDate, c.ContractID, c.FeedbackID, c.RuleID, c.SourceKey
    FROM (SELECT DISTINCT RuleID, CareType, CustomerID, AssigneeID, ScheduledDate, ContractID, FeedbackID, SourceKey
          FROM @cand) c
    JOIN CARE_RULE r ON r.RuleID = c.RuleID
    WHERE c.AssigneeID IS NOT NULL
      -- Never create a task whose scheduled date has already passed (first run on old data would
      -- otherwise flood the screens with fake overdue work).
      AND c.ScheduledDate >= CAST(GETDATE() AS DATE)
      AND NOT EXISTS (SELECT 1 FROM CARE x
                      WHERE x.RuleID = c.RuleID AND x.CustomerID = c.CustomerID AND x.SourceKey = c.SourceKey);

    SELECT r.RuleName, COUNT(*) AS TasksCreated
    FROM @created cr
    JOIN CARE_RULE r ON r.RuleID = cr.RuleID
    GROUP BY r.RuleName
    ORDER BY r.RuleName;
END;
GO

-- 7b. Feedback past its due date: level 1 = overdue, level 2 = overdue 2+ days (managers should see these;
--     vw_CareAlerts exposes the level). One run lifts a feedback straight to the level it has already
--     reached, the same idea as sp_RunChatJobs.
CREATE OR ALTER PROCEDURE dbo.sp_EscalateOverdueFeedback
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Today DATE = CAST(GETDATE() AS DATE);
    DECLARE @l1 INT = 0, @l2 INT = 0;

    UPDATE FEEDBACK
    SET EscalationLevel = 2
    WHERE FeedbackStatus IN (N'New', N'InProgress') AND EscalationLevel < 2
      AND DueDate IS NOT NULL AND DueDate <= DATEADD(DAY, -2, @Today);
    SET @l2 = @@ROWCOUNT;

    UPDATE FEEDBACK
    SET EscalationLevel = 1
    WHERE FeedbackStatus IN (N'New', N'InProgress') AND EscalationLevel = 0
      AND DueDate IS NOT NULL AND DueDate < @Today AND DueDate > DATEADD(DAY, -2, @Today);
    SET @l1 = @@ROWCOUNT;

    SELECT @l1 AS EscalatedLevel1, @l2 AS EscalatedLevel2;
END;
GO

-- 7c. The care job (call it from the hosted service next to sp_ExpireContracts, e.g. every 24 hours
--     and at start-up). Idempotent: running it twice creates nothing new.
CREATE OR ALTER PROCEDURE dbo.sp_RunCareJobs
AS
BEGIN
    SET NOCOUNT ON;
    EXEC dbo.sp_GenerateCareTasks;
    EXEC dbo.sp_EscalateOverdueFeedback;
END;
GO

-- 7e. Plan a care task by hand
CREATE OR ALTER PROCEDURE dbo.sp_AddCareTask
    @CustomerID         INT,
    @AssignedEmployeeID INT,
    @CareType           NVARCHAR(80),
    @ScheduledDate      DATE,
    @Content            NVARCHAR(1000) = NULL,
    @ContractID         INT = NULL,
    @ContactPersonID    INT = NULL,
    @FeedbackID         INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM CUSTOMER WHERE CustomerID = @CustomerID AND IsActive = 1)
        THROW 50006, N'Customer not found or no longer cared for.', 1;
    IF NOT EXISTS (SELECT 1 FROM EMPLOYEE WHERE EmployeeID = @AssignedEmployeeID)
        THROW 50007, N'Employee not found.', 1;
    IF NOT EXISTS (SELECT 1 FROM CARE_TYPE WHERE TypeName = @CareType AND IsActive = 1)
        THROW 50040, N'Invalid care type.', 1;
    IF @ScheduledDate IS NULL OR @ScheduledDate < CAST(GETDATE() AS DATE)
        THROW 50034, N'The scheduled date must not be in the past.', 1;
    IF @ContactPersonID IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM CUSTOMER_CONTACT_PERSON
                       WHERE ContactPersonID = @ContactPersonID AND CustomerID = @CustomerID AND IsActive = 1)
        THROW 50035, N'Invalid contact person for this customer.', 1;

    INSERT INTO CARE (CustomerID, EmployeeID, CareDate, CareType, Content, Status, AssignedEmployeeID,
                      ScheduledDate, ContractID, FeedbackID, ContactPersonID)
    VALUES (@CustomerID, NULL, NULL, @CareType, @Content, N'Planned', @AssignedEmployeeID,
            @ScheduledDate, @ContractID, @FeedbackID, @ContactPersonID);

    SELECT SCOPE_IDENTITY() AS CareID;
END;
GO

-- 7f. Finish a task. Optionally records a satisfaction score (care types that require a survey)
--     and plans the next task in the same transaction. Returns NextCareID (NULL when none was planned).
CREATE OR ALTER PROCEDURE dbo.sp_CompleteCare
    @CareID            INT,
    @EmployeeID        INT,
    @Result            NVARCHAR(200),
    @Content           NVARCHAR(1000) = NULL,
    @SatisfactionScore TINYINT = NULL,
    @NextScheduledDate DATE = NULL,
    @NextCareType      NVARCHAR(80) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @status NVARCHAR(20), @customer INT, @assignee INT, @type NVARCHAR(80),
            @contract INT, @person INT, @nextId INT = NULL;
    SELECT @status = Status, @customer = CustomerID, @assignee = AssignedEmployeeID, @type = CareType,
           @contract = ContractID, @person = ContactPersonID
    FROM CARE WHERE CareID = @CareID;

    IF @customer IS NULL THROW 50032, N'Care task not found.', 1;
    IF @status <> N'Planned' THROW 50033, N'Only a Planned care task can be completed.', 1;
    IF NOT EXISTS (SELECT 1 FROM EMPLOYEE WHERE EmployeeID = @EmployeeID) THROW 50007, N'Employee not found.', 1;
    IF @NextScheduledDate IS NOT NULL AND @NextScheduledDate < CAST(GETDATE() AS DATE)
        THROW 50034, N'The next scheduled date must not be in the past.', 1;
    IF @NextScheduledDate IS NOT NULL AND @NextCareType IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM CARE_TYPE WHERE TypeName = @NextCareType AND IsActive = 1)
        THROW 50040, N'Invalid care type.', 1;

    BEGIN TRANSACTION;

    UPDATE CARE
    SET Status = N'Done', CareDate = CAST(GETDATE() AS DATE), EmployeeID = @EmployeeID,
        Result = @Result, Content = ISNULL(@Content, Content), SatisfactionScore = @SatisfactionScore
    WHERE CareID = @CareID;                      -- trg_Care_ValidateSatisfaction rejects a score on a non-survey type

    IF @SatisfactionScore IS NOT NULL
        INSERT INTO CUSTOMER_SURVEY (CustomerID, CareID, CsatScore, Channel, SubmittedByEmployeeID)
        VALUES (@customer, @CareID, @SatisfactionScore, N'Staff', @EmployeeID);   -- low score -> complaint (trigger)

    IF @NextScheduledDate IS NOT NULL
    BEGIN
        INSERT INTO CARE (CustomerID, EmployeeID, CareDate, CareType, Status, AssignedEmployeeID,
                          ScheduledDate, ContractID, ContactPersonID)
        VALUES (@customer, NULL, NULL, ISNULL(@NextCareType, @type), N'Planned', @assignee,
                @NextScheduledDate, @contract, @person);
        SET @nextId = CAST(SCOPE_IDENTITY() AS INT);
    END

    COMMIT TRANSACTION;
    SELECT @nextId AS NextCareID;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_RescheduleCare
    @CareID             INT,
    @NewDate            DATE,
    @AssignedEmployeeID INT = NULL            -- NULL = keep the current assignee
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM CARE WHERE CareID = @CareID) THROW 50032, N'Care task not found.', 1;
    IF NOT EXISTS (SELECT 1 FROM CARE WHERE CareID = @CareID AND Status = N'Planned')
        THROW 50033, N'Only a Planned care task can be rescheduled.', 1;
    IF @NewDate IS NULL OR @NewDate < CAST(GETDATE() AS DATE)
        THROW 50034, N'The new date must not be in the past.', 1;
    IF @AssignedEmployeeID IS NOT NULL AND NOT EXISTS (SELECT 1 FROM EMPLOYEE WHERE EmployeeID = @AssignedEmployeeID)
        THROW 50007, N'Employee not found.', 1;

    UPDATE CARE
    SET ScheduledDate = @NewDate,
        AssignedEmployeeID = ISNULL(@AssignedEmployeeID, AssignedEmployeeID)
    WHERE CareID = @CareID;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_CancelCare
    @CareID INT,
    @Reason NVARCHAR(300)
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM CARE WHERE CareID = @CareID) THROW 50032, N'Care task not found.', 1;
    IF NOT EXISTS (SELECT 1 FROM CARE WHERE CareID = @CareID AND Status = N'Planned')
        THROW 50033, N'Only a Planned care task can be cancelled.', 1;
    IF @Reason IS NULL OR LEN(LTRIM(RTRIM(@Reason))) = 0 THROW 50038, N'A reason is required.', 1;

    UPDATE CARE SET Status = N'Cancelled', CancelReason = LTRIM(RTRIM(@Reason)) WHERE CareID = @CareID;
END;
GO

-- 7g. Save a survey answer (portal: @Channel = 'Portal'; typed by an employee: 'Staff' + @EmployeeID).
--     A score of 1-2 creates a high-priority complaint through trg_Survey_LowScore.
CREATE OR ALTER PROCEDURE dbo.sp_SubmitSurvey
    @CustomerID       INT,
    @CsatScore        TINYINT,
    @NpsScore         TINYINT = NULL,
    @Comment          NVARCHAR(500) = NULL,
    @CareID           INT = NULL,
    @FeedbackID       INT = NULL,
    @ServiceRequestID INT = NULL,
    @Channel          NVARCHAR(10) = N'Portal',
    @EmployeeID       INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM CUSTOMER WHERE CustomerID = @CustomerID) THROW 50006, N'Customer not found.', 1;
    DECLARE @sources INT = (CASE WHEN @CareID IS NULL THEN 0 ELSE 1 END)
                         + (CASE WHEN @FeedbackID IS NULL THEN 0 ELSE 1 END)
                         + (CASE WHEN @ServiceRequestID IS NULL THEN 0 ELSE 1 END);
    IF @sources > 1 THROW 50036, N'A survey can reference at most one source.', 1;

    IF @CareID IS NOT NULL
    BEGIN
        IF NOT EXISTS (SELECT 1 FROM CARE WHERE CareID = @CareID AND CustomerID = @CustomerID AND Status = N'Done')
            THROW 50036, N'The care task does not exist, is not completed, or belongs to another customer.', 1;
        IF NOT EXISTS (SELECT 1 FROM CARE c JOIN CARE_TYPE t ON t.TypeName = c.CareType
                       WHERE c.CareID = @CareID AND t.RequiresSurvey = 1)
            THROW 50025, N'A satisfaction score is only allowed for a care type that requires a survey.', 1;
        IF EXISTS (SELECT 1 FROM CUSTOMER_SURVEY WHERE CareID = @CareID) THROW 50037, N'A survey already exists for this source.', 1;
    END
    IF @FeedbackID IS NOT NULL
    BEGIN
        IF NOT EXISTS (SELECT 1 FROM FEEDBACK WHERE FeedbackID = @FeedbackID AND CustomerID = @CustomerID)
            THROW 50036, N'The feedback does not exist or belongs to another customer.', 1;
        IF EXISTS (SELECT 1 FROM CUSTOMER_SURVEY WHERE FeedbackID = @FeedbackID) THROW 50037, N'A survey already exists for this source.', 1;
    END
    IF @ServiceRequestID IS NOT NULL
    BEGIN
        IF NOT EXISTS (SELECT 1 FROM SERVICE_REQUEST WHERE RequestID = @ServiceRequestID AND CustomerID = @CustomerID)
            THROW 50036, N'The service request does not exist or belongs to another customer.', 1;
        IF EXISTS (SELECT 1 FROM CUSTOMER_SURVEY WHERE ServiceRequestID = @ServiceRequestID) THROW 50037, N'A survey already exists for this source.', 1;
    END
    IF @Channel = N'Staff' AND (@EmployeeID IS NULL OR NOT EXISTS (SELECT 1 FROM EMPLOYEE WHERE EmployeeID = @EmployeeID))
        THROW 50007, N'Employee not found.', 1;

    INSERT INTO CUSTOMER_SURVEY (CustomerID, CareID, FeedbackID, ServiceRequestID, CsatScore, NpsScore, Comment,
                                 Channel, SubmittedByEmployeeID)
    VALUES (@CustomerID, @CareID, @FeedbackID, @ServiceRequestID, @CsatScore, @NpsScore, @Comment,
            @Channel, CASE WHEN @Channel = N'Staff' THEN @EmployeeID END);

    SELECT SCOPE_IDENTITY() AS SurveyID;
END;
GO

-- 7h. Care KPIs per month of a year (one row per month)
--     CareOnTimeRate = done on time / (done + still overdue), among tasks whose date has passed
--     SlaOnTimeRate  = feedback resolved by its DueDate / resolved feedback that had a DueDate
--     RenewalRate    = 'Renewed' events / ('Renewed' + 'Expired' events) of the month (CONTRACT_EVENT)
--     NPS            = %promoters (9-10) - %detractors (0-6), only from surveys that carry an NPS score
CREATE OR ALTER PROCEDURE dbo.sp_CareKpiReport
    @Year INT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Start DATE = DATEFROMPARTS(@Year, 1, 1);
    DECLARE @End   DATE = DATEFROMPARTS(@Year + 1, 1, 1);
    DECLARE @Today DATE = CAST(GETDATE() AS DATE);

    WITH m AS (
        SELECT n AS [Month] FROM (VALUES (1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12)) v(n)
    ),
    task AS (
        SELECT MONTH(ScheduledDate) AS [Month], COUNT(*) AS TasksPlanned,
               SUM(CASE WHEN Status = N'Done' AND CareDate <= ScheduledDate THEN 1 ELSE 0 END) AS DoneOnTime,
               SUM(CASE WHEN Status = N'Done' AND CareDate >  ScheduledDate THEN 1 ELSE 0 END) AS DoneLate,
               SUM(CASE WHEN Status = N'Planned' AND ScheduledDate < @Today THEN 1 ELSE 0 END) AS StillOverdue,
               SUM(CASE WHEN Status = N'Cancelled' THEN 1 ELSE 0 END) AS Cancelled
        FROM CARE
        WHERE ScheduledDate >= @Start AND ScheduledDate < @End
        GROUP BY MONTH(ScheduledDate)
    ),
    sat AS (
        SELECT MONTH(EventDate) AS [Month], COUNT(*) AS Answers,
               AVG(CAST(Csat AS DECIMAL(4,2))) AS AvgCsat,
               COUNT(Nps) AS NpsAnswers,
               SUM(CASE WHEN Nps >= 9 THEN 1 ELSE 0 END) AS Promoters,
               SUM(CASE WHEN Nps <= 6 THEN 1 ELSE 0 END) AS Detractors
        FROM dbo.vw_SatisfactionScores
        WHERE EventDate >= @Start AND EventDate < @End
        GROUP BY MONTH(EventDate)
    ),
    fbIn AS (
        SELECT MONTH(CreatedTime) AS [Month], COUNT(*) AS FeedbackReceived
        FROM FEEDBACK
        WHERE CreatedTime >= @Start AND CreatedTime < @End
        GROUP BY MONTH(CreatedTime)
    ),
    fbOut AS (
        SELECT MONTH(ResolvedDate) AS [Month], COUNT(*) AS FeedbackResolved,
               COUNT(DueDate) AS ResolvedWithDue,
               SUM(CASE WHEN DueDate IS NOT NULL AND ResolvedDate <= DueDate THEN 1 ELSE 0 END) AS ResolvedOnTime,
               AVG(CAST(DATEDIFF(DAY, CAST(CreatedTime AS DATE), ResolvedDate) AS DECIMAL(9,2))) AS AvgResolveDays
        FROM FEEDBACK
        WHERE ResolvedDate >= @Start AND ResolvedDate < @End
        GROUP BY MONTH(ResolvedDate)
    ),
    ren AS (
        SELECT MONTH(EventTime) AS [Month],
               SUM(CASE WHEN EventType = N'Renewed' THEN 1 ELSE 0 END) AS Renewed,
               SUM(CASE WHEN EventType = N'Expired' THEN 1 ELSE 0 END) AS Expired
        FROM CONTRACT_EVENT
        WHERE EventTime >= @Start AND EventTime < @End AND EventType IN (N'Renewed', N'Expired')
        GROUP BY MONTH(EventTime)
    )
    SELECT m.[Month],
           ISNULL(t.TasksPlanned, 0) AS TasksPlanned,
           ISNULL(t.DoneOnTime, 0)   AS DoneOnTime,
           ISNULL(t.DoneLate, 0)     AS DoneLate,
           ISNULL(t.StillOverdue, 0) AS StillOverdue,
           ISNULL(t.Cancelled, 0)    AS Cancelled,
           CASE WHEN ISNULL(t.DoneOnTime,0) + ISNULL(t.DoneLate,0) + ISNULL(t.StillOverdue,0) = 0 THEN NULL
                ELSE CAST(100.0 * t.DoneOnTime / (t.DoneOnTime + t.DoneLate + t.StillOverdue) AS DECIMAL(5,1)) END AS CareOnTimeRate,
           ISNULL(s.Answers, 0) AS SurveyAnswers,
           s.AvgCsat,
           CASE WHEN ISNULL(s.NpsAnswers, 0) = 0 THEN NULL
                ELSE CAST(100.0 * (s.Promoters - s.Detractors) / s.NpsAnswers AS DECIMAL(5,1)) END AS Nps,
           ISNULL(fi.FeedbackReceived, 0) AS FeedbackReceived,
           ISNULL(fo.FeedbackResolved, 0) AS FeedbackResolved,
           fo.AvgResolveDays,
           CASE WHEN ISNULL(fo.ResolvedWithDue, 0) = 0 THEN NULL
                ELSE CAST(100.0 * fo.ResolvedOnTime / fo.ResolvedWithDue AS DECIMAL(5,1)) END AS SlaOnTimeRate,
           ISNULL(r.Renewed, 0) AS ContractsRenewed,
           ISNULL(r.Expired, 0) AS ContractsExpired,
           CASE WHEN ISNULL(r.Renewed, 0) + ISNULL(r.Expired, 0) = 0 THEN NULL
                ELSE CAST(100.0 * r.Renewed / (r.Renewed + r.Expired) AS DECIMAL(5,1)) END AS RenewalRate
    FROM m
    LEFT JOIN task  t  ON t.[Month]  = m.[Month]
    LEFT JOIN sat   s  ON s.[Month]  = m.[Month]
    LEFT JOIN fbIn  fi ON fi.[Month] = m.[Month]
    LEFT JOIN fbOut fo ON fo.[Month] = m.[Month]
    LEFT JOIN ren   r  ON r.[Month]  = m.[Month]
    ORDER BY m.[Month];
END;
GO

-- 7i. Care dashboard numbers (one row). @EmployeeID filters the task counts and the customer lists.
CREATE OR ALTER PROCEDURE dbo.sp_CareDashboard
    @EmployeeID INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Today DATE = CAST(GETDATE() AS DATE);
    SELECT
        (SELECT COUNT(*) FROM CARE c JOIN CUSTOMER k ON k.CustomerID = c.CustomerID AND k.IsActive = 1
          WHERE c.Status = N'Planned' AND c.ScheduledDate < @Today
            AND (@EmployeeID IS NULL OR c.AssignedEmployeeID = @EmployeeID))                  AS OverdueTasks,
        (SELECT COUNT(*) FROM CARE c JOIN CUSTOMER k ON k.CustomerID = c.CustomerID AND k.IsActive = 1
          WHERE c.Status = N'Planned' AND c.ScheduledDate = @Today
            AND (@EmployeeID IS NULL OR c.AssignedEmployeeID = @EmployeeID))                  AS TodayTasks,
        (SELECT COUNT(*) FROM CARE c JOIN CUSTOMER k ON k.CustomerID = c.CustomerID AND k.IsActive = 1
          WHERE c.Status = N'Planned' AND c.ScheduledDate > @Today
            AND c.ScheduledDate <= DATEADD(DAY, 7, @Today)
            AND (@EmployeeID IS NULL OR c.AssignedEmployeeID = @EmployeeID))                  AS Next7DaysTasks,
        (SELECT COUNT(*) FROM dbo.vw_NeglectedCustomers
          WHERE @EmployeeID IS NULL OR OwnerEmployeeID = @EmployeeID)                          AS NeglectedCustomers,
        (SELECT COUNT(*) FROM dbo.vw_CustomerHealth
          WHERE HealthStatus = N'AtRisk' AND (@EmployeeID IS NULL OR OwnerEmployeeID = @EmployeeID)) AS AtRiskCustomers,
        (SELECT COUNT(*) FROM dbo.vw_FeedbackSla
          WHERE IsOverdue = 1 OR FirstResponseBreached = 1)                                    AS FeedbackBreachingSla,
        (SELECT AVG(CAST(Csat AS DECIMAL(4,2))) FROM dbo.vw_SatisfactionScores
          WHERE EventDate >= DATEADD(DAY, -90, @Today))                                        AS AvgCsat90Days,
        (SELECT CASE WHEN COUNT(Nps) = 0 THEN NULL
                     ELSE CAST(100.0 * (SUM(CASE WHEN Nps >= 9 THEN 1 ELSE 0 END)
                                      - SUM(CASE WHEN Nps <= 6 THEN 1 ELSE 0 END)) / COUNT(Nps) AS DECIMAL(5,1)) END
           FROM dbo.vw_SatisfactionScores WHERE EventDate >= DATEADD(DAY, -90, @Today))        AS Nps90Days;
END;
GO

-- 7j. Existing procedures re-created only where they must understand the new CARE shape.
--     Output columns are unchanged, so the web app keeps working.
CREATE OR ALTER PROCEDURE dbo.sp_MonthlyCareStats
    @Year INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT MONTH(CareDate) AS Month, CareType, COUNT(*) AS VisitCount,
           AVG(CAST(SatisfactionScore AS DECIMAL(4,2))) AS AvgSatisfaction
    FROM CARE
    WHERE Status = N'Done'
      AND CareDate >= DATEFROMPARTS(@Year, 1, 1) AND CareDate < DATEFROMPARTS(@Year + 1, 1, 1)
    GROUP BY MONTH(CareDate), CareType
    ORDER BY Month, CareType;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_DashboardSummary
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Today DATE = CAST(GETDATE() AS DATE);
    SELECT
        (SELECT COUNT(*) FROM CUSTOMER WHERE IsActive = 1)                                   AS TotalCustomers,
        (SELECT COUNT(*) FROM CUSTOMER WHERE IsActive = 1 AND CreatedDate >= DATEADD(DAY,-30,@Today)) AS NewCustomers30Days,
        (SELECT COUNT(*) FROM CONTRACT WHERE Status = N'Active')                    AS ActiveContracts,
        (SELECT COUNT(*) FROM vw_ExpiringContract)                                             AS ExpiringContracts,
        (SELECT COUNT(*) FROM vw_OpenFeedback)                                              AS OpenFeedback,
        (SELECT COUNT(*) FROM vw_OpenFeedback WHERE IsOverdue = 1)                             AS OverdueFeedback,
        (SELECT ISNULL(SUM(TotalValue), 0) FROM CONTRACT
          WHERE Status IN (N'Active', N'Expired')
            AND SignDate >= DATEFROMPARTS(YEAR(@Today), 1, 1)
            AND SignDate <  DATEFROMPARTS(YEAR(@Today) + 1, 1, 1))                                 AS RevenueThisYear,
        (SELECT ISNULL(SUM(SubTotal), 0) FROM CONTRACT
          WHERE Status IN (N'Active', N'Expired')
            AND SignDate >= DATEFROMPARTS(YEAR(@Today), 1, 1)
            AND SignDate <  DATEFROMPARTS(YEAR(@Today) + 1, 1, 1))                                 AS SubTotalThisYear,
        (SELECT ISNULL(SUM(TaxAmount), 0) FROM CONTRACT
          WHERE Status IN (N'Active', N'Expired')
            AND SignDate >= DATEFROMPARTS(YEAR(@Today), 1, 1)
            AND SignDate <  DATEFROMPARTS(YEAR(@Today) + 1, 1, 1))                                 AS TaxThisYear,
        (SELECT COUNT(*) FROM INVOICE WHERE Status = N'Issued')                                AS OpenInvoices,
        (SELECT COUNT(*) FROM SERVICE_REQUEST WHERE Status IN (N'New', N'InProgress'))        AS OpenServiceRequests,
        (SELECT AVG(CAST(Csat AS DECIMAL(4,2))) FROM dbo.vw_SatisfactionScores
          WHERE EventDate >= DATEADD(DAY, -180, @Today))                                       AS AvgSatisfaction180Days;
END;
GO

/* ====================== 8. TRIGGERS ====================== */

-- A care / contact record may only link to a contract, feedback or contact person of the SAME customer
CREATE OR ALTER TRIGGER dbo.trg_Care_ValidateLinks
ON dbo.CARE
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM inserted i JOIN CONTRACT x ON x.ContractID = i.ContractID WHERE x.CustomerID <> i.CustomerID)
    OR EXISTS (SELECT 1 FROM inserted i JOIN FEEDBACK x ON x.FeedbackID = i.FeedbackID WHERE x.CustomerID <> i.CustomerID)
    OR EXISTS (SELECT 1 FROM inserted i JOIN CUSTOMER_CONTACT_PERSON x ON x.ContactPersonID = i.ContactPersonID WHERE x.CustomerID <> i.CustomerID)
        THROW 50039, N'The linked contract, feedback or contact person belongs to another customer.', 1;
END;
GO

CREATE OR ALTER TRIGGER dbo.trg_Contact_ValidateLinks
ON dbo.CONTACT
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM inserted i JOIN CARE x ON x.CareID = i.CareID WHERE x.CustomerID <> i.CustomerID)
    OR EXISTS (SELECT 1 FROM inserted i JOIN CONTRACT x ON x.ContractID = i.ContractID WHERE x.CustomerID <> i.CustomerID)
    OR EXISTS (SELECT 1 FROM inserted i JOIN FEEDBACK x ON x.FeedbackID = i.FeedbackID WHERE x.CustomerID <> i.CustomerID)
    OR EXISTS (SELECT 1 FROM inserted i JOIN CUSTOMER_CONTACT_PERSON x ON x.ContactPersonID = i.ContactPersonID WHERE x.CustomerID <> i.CustomerID)
        THROW 50039, N'The linked care, contract, feedback or contact person belongs to another customer.', 1;
END;
GO

-- Deactivating a customer cancels the customer's planned care tasks
CREATE OR ALTER TRIGGER dbo.trg_Customer_CancelCareOnDeactivate
ON dbo.CUSTOMER
AFTER UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT UPDATE(IsActive) RETURN;
    UPDATE c
    SET Status = N'Cancelled', CancelReason = N'CustomerDeactivated'
    FROM CARE c
    JOIN inserted i ON i.CustomerID = c.CustomerID
    JOIN deleted  d ON d.CustomerID = i.CustomerID
    WHERE c.Status = N'Planned' AND i.IsActive = 0 AND d.IsActive = 1;
END;
GO

-- Feedback: default due date from the SLA (an explicit DueDate is kept)
CREATE OR ALTER TRIGGER dbo.trg_Feedback_SetDueBySLA
ON dbo.FEEDBACK
AFTER INSERT
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE f
    SET DueDate = CAST(DATEADD(HOUR, s.ResolveHours, f.CreatedTime) AS DATE)
    FROM FEEDBACK f
    JOIN inserted i   ON i.FeedbackID = f.FeedbackID
    JOIN SLA_POLICY s ON s.Priority = f.Priority
    WHERE f.DueDate IS NULL;
END;
GO

-- Feedback: history row on creation / status / assignee change, and the first-response time
CREATE OR ALTER TRIGGER dbo.trg_Feedback_History
ON dbo.FEEDBACK
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    -- An AFTER trigger also fires when the statement touched no row, and the update below can touch
    -- no row; without this guard the trigger re-fires itself through FillResolvedDate and loops (217).
    IF NOT EXISTS (SELECT 1 FROM inserted) RETURN;
    -- the trigger's own UPDATE of FirstResponseTime (or any unrelated update) must not loop or log
    IF EXISTS (SELECT 1 FROM deleted) AND NOT UPDATE(FeedbackStatus) AND NOT UPDATE(EmployeeID) RETURN;

    DECLARE @actorID INT = TRY_CAST(SESSION_CONTEXT(N'EmployeeID') AS INT);

    INSERT INTO FEEDBACK_HISTORY (FeedbackID, OldStatus, NewStatus, OldEmployeeID, NewEmployeeID, ChangedByEmployeeID, Note)
    SELECT i.FeedbackID, d.FeedbackStatus, i.FeedbackStatus, d.EmployeeID, i.EmployeeID, @actorID, i.Note
    FROM inserted i
    LEFT JOIN deleted d ON d.FeedbackID = i.FeedbackID
    WHERE d.FeedbackID IS NULL
       OR d.FeedbackStatus <> i.FeedbackStatus
       OR ISNULL(d.EmployeeID, 0) <> ISNULL(i.EmployeeID, 0);

    UPDATE f
    SET FirstResponseTime = SYSDATETIME()
    FROM FEEDBACK f
    JOIN inserted i ON i.FeedbackID = f.FeedbackID
    WHERE i.EmployeeID IS NOT NULL AND f.FirstResponseTime IS NULL;
END;
GO

-- A satisfaction score of 1-2 opens a high-priority complaint (language-neutral content; the SLA trigger sets the due date)
CREATE OR ALTER TRIGGER dbo.trg_Survey_LowScore
ON dbo.CUSTOMER_SURVEY
AFTER INSERT
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO FEEDBACK (CustomerID, ServiceRequestID, CreatedTime, FeedbackType, Content, Priority, FeedbackStatus, Channel)
    SELECT i.CustomerID, i.ServiceRequestID, GETDATE(), N'Complaint',
           LEFT(CONCAT(N'[Survey] CSAT ', i.CsatScore, N'/5', CASE WHEN i.Comment IS NULL THEN N'' ELSE CONCAT(N' - ', i.Comment) END), 2000),
           1, N'New', N'Survey'
    FROM inserted i
    WHERE i.CsatScore <= 2;
END;
GO

-- Re-created from file 02 with the new child tables (and the chat tables of file 06) added to the cascade;
-- the order matters because of the foreign keys
CREATE OR ALTER TRIGGER dbo.trg_Customer_PreventDelete
ON dbo.CUSTOMER
INSTEAD OF DELETE
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF EXISTS (SELECT 1 FROM CONTRACT h JOIN deleted d ON d.CustomerID = h.CustomerID)
        THROW 50005, N'Cannot delete a customer that still has contracts. Use sp_SetCustomerStatus to deactivate instead.', 1;

    DELETE FROM CUSTOMER_SURVEY WHERE CustomerID IN (SELECT CustomerID FROM deleted);
    DELETE FROM CONTACT  WHERE CustomerID IN (SELECT CustomerID FROM deleted);
    DELETE FROM CONVERSATION WHERE CustomerID IN (SELECT CustomerID FROM deleted);      -- MESSAGE cascades (file 06)
    DELETE FROM CARE WHERE CustomerID IN (SELECT CustomerID FROM deleted);
    DELETE FROM FEEDBACK WHERE CustomerID IN (SELECT CustomerID FROM deleted);          -- FEEDBACK_HISTORY cascades
    DELETE FROM SERVICE_REQUEST WHERE CustomerID IN (SELECT CustomerID FROM deleted);
    DELETE FROM CUSTOMER_CONTACT_PERSON WHERE CustomerID IN (SELECT CustomerID FROM deleted);
    DELETE FROM CUSTOMER_ACCOUNT WHERE CustomerID IN (SELECT CustomerID FROM deleted);
    DELETE FROM CUSTOMER WHERE CustomerID IN (SELECT CustomerID FROM deleted);
END;
GO
/* ====================== 9. PERMISSIONS ====================== */
-- role_Manager already has everything through GRANT ... ON SCHEMA::dbo (file 02), new objects included.
-- The other roles follow the matrix in the as-is document: Sales reads care, Support works on care.
-- Writes to the new tables go through the procedures (like file 06): no direct INSERT on CUSTOMER_SURVEY.

-- Sales: contact persons (added with the customer), read-only care
GRANT SELECT, INSERT, UPDATE ON CUSTOMER_CONTACT_PERSON TO role_Sales;
GRANT SELECT ON CUSTOMER_SURVEY         TO role_Sales;
GRANT SELECT ON CARE_POLICY             TO role_Sales;
GRANT SELECT ON SLA_POLICY              TO role_Sales;
GRANT SELECT ON vw_MyCareTasks          TO role_Sales;
GRANT SELECT ON vw_CareSchedule         TO role_Sales;
GRANT SELECT ON vw_CareAlerts           TO role_Sales;
GRANT SELECT ON vw_CustomerHealth       TO role_Sales;
GRANT SELECT ON vw_FeedbackSla          TO role_Sales;
GRANT SELECT ON vw_SatisfactionScores   TO role_Sales;
GRANT SELECT ON vw_PendingSurvey        TO role_Sales;
GO

-- Support: care tasks, surveys, SLA; reads contact persons and the rule / policy tables
GRANT SELECT ON CUSTOMER_CONTACT_PERSON TO role_Support;
GRANT SELECT ON CUSTOMER_SURVEY         TO role_Support;
GRANT SELECT ON FEEDBACK_HISTORY        TO role_Support;
GRANT SELECT ON CARE_RULE               TO role_Support;
GRANT SELECT ON CARE_POLICY             TO role_Support;
GRANT SELECT ON SLA_POLICY              TO role_Support;
GRANT SELECT ON vw_MyCareTasks          TO role_Support;
GRANT SELECT ON vw_CareSchedule         TO role_Support;
GRANT SELECT ON vw_CareAlerts           TO role_Support;
GRANT SELECT ON vw_NeglectedCustomers   TO role_Support;
GRANT SELECT ON vw_CustomerHealth       TO role_Support;
GRANT SELECT ON vw_FeedbackSla          TO role_Support;
GRANT SELECT ON vw_SatisfactionScores   TO role_Support;
GRANT SELECT ON vw_PendingSurvey        TO role_Support;
GRANT EXECUTE ON sp_AddCareTask         TO role_Support;
GRANT EXECUTE ON sp_CompleteCare        TO role_Support;
GRANT EXECUTE ON sp_RescheduleCare      TO role_Support;
GRANT EXECUTE ON sp_CancelCare          TO role_Support;
GRANT EXECUTE ON sp_SubmitSurvey        TO role_Support;
GRANT EXECUTE ON sp_CareKpiReport       TO role_Support;
GRANT EXECUTE ON sp_CareDashboard       TO role_Support;
GO

/* ====================== 10. SMOKE TEST (optional - uncomment and run by hand) ======================
-- 1. Run the care job: tasks appear for expiring contracts, birthdays, new activations, neglected customers...
EXEC dbo.sp_RunCareJobs;
SELECT TOP 20 * FROM vw_MyCareTasks ORDER BY ScheduledDate;
SELECT TOP 20 * FROM vw_NeglectedCustomers ORDER BY DaysOverLimit DESC;
SELECT TOP 20 * FROM vw_CustomerHealth ORDER BY HealthScore;
SELECT TOP 20 * FROM vw_CareAlerts;

-- 2. Running the job again must create nothing new (UX_Care_RuleEvent)
EXEC dbo.sp_GenerateCareTasks;

-- 3. Complete a task and plan the next one (use a real date >= today)
DECLARE @id INT = (SELECT TOP 1 CareID FROM CARE WHERE Status = N'Planned' ORDER BY ScheduledDate);
EXEC dbo.sp_CompleteCare @CareID = @id, @EmployeeID = 3, @Result = N'OK',
     @NextScheduledDate = '2027-01-15', @NextCareType = N'PeriodicCheck';

-- 4. A low survey score opens a P1 complaint with an SLA due date
DECLARE @c INT = (SELECT TOP 1 CustomerID FROM CUSTOMER WHERE IsActive = 1 ORDER BY CustomerID);
EXEC dbo.sp_SubmitSurvey @CustomerID = @c, @CsatScore = 1, @NpsScore = 2, @Comment = N'Too slow';
SELECT TOP 3 * FROM FEEDBACK ORDER BY FeedbackID DESC;

-- 5. Reports
EXEC dbo.sp_CareKpiReport @Year = 2026;
EXEC dbo.sp_CareDashboard;
=================================================================================================== */
