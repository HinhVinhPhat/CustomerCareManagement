/* =====================================================================
   File 2/5: Functions, Views, Stored Procedures, Triggers, Roles
   Run after 01_CreateTables.sql and BEFORE 03_SampleData.sql. Requires SQL Server 2016+.
   Customer tier rule (total contract value BEFORE tax, excluding "Cancelled", "Draft", "Sent",
   "Rejected", "AwaitingPayment" and "PaymentSubmitted"):
        >= 100 million: Diamond | >= 50 million: Gold | >= 20 million: Silver | else: Standard

   Error codes used with THROW in this file:
     50001 Contract has no detail lines     50009 Duplicate product in the details
     50002 Feedback not found               50010 Product does not exist
     50003 Employee not found               50011 Invalid quantity
     50004 Feedback not assigned            50012 Invalid feedback status
     50005 Customer still has contracts     50013 Contract not found
     50006 Invalid customer                 50014 Contract status forbids the action
     50007 Invalid employee                 50015 Invalid date
     50008 Invalid detail JSON              50016 Contract cannot be changed in this status
     50017 Invalid contract transition      50018 Invoice not found
     50019 Contract already has an open invoice 50020 Payment not found
     50021 Payment is not waiting for confirmation 50022 Invalid customer account
     50023 Service request not found        50024 Invalid service request status
     50025 Care type / satisfaction rule violated 50026 Invalid care type
     50027 Invalid service type             50028 Company bank account not configured
     50029 Invalid payment amount           50030 Customer account already exists
     50031 Email already belongs to a customer
   ===================================================================== */
USE CustomerCareDB;
GO

/* ====================== FUNCTIONS ====================== */

-- Total value of a customer's "effective" contracts, BEFORE tax (drives the Tier)
CREATE FUNCTION dbo.fn_CustomerContractTotal (@CustomerID INT)
RETURNS DECIMAL(18,2)
AS
BEGIN
    RETURN ISNULL((SELECT SUM(SubTotal)
                   FROM CONTRACT
                   WHERE CustomerID = @CustomerID
                     AND Status IN (N'Active', N'Expired')), 0);
END;
GO

-- Rank a customer by total value
CREATE FUNCTION dbo.fn_CustomerTier (@TotalValue DECIMAL(18,2))
RETURNS NVARCHAR(50)
AS
BEGIN
    RETURN CASE
        WHEN @TotalValue >= 100000000 THEN N'Diamond'
        WHEN @TotalValue >=  50000000 THEN N'Gold'
        WHEN @TotalValue >=  20000000 THEN N'Silver'
        ELSE N'Standard'
    END;
END;
GO

-- Age of an individual customer (NULL if there is no date of birth)
CREATE FUNCTION dbo.fn_CustomerAge (@CustomerID INT)
RETURNS INT
AS
BEGIN
    DECLARE @DateOfBirth DATE, @Age INT;
    SELECT @DateOfBirth = DateOfBirth FROM CUSTOMER WHERE CustomerID = @CustomerID;
    IF @DateOfBirth IS NULL RETURN NULL;
    SET @Age = DATEDIFF(YEAR, @DateOfBirth, GETDATE());
    IF DATEADD(YEAR, @Age, @DateOfBirth) > CAST(GETDATE() AS DATE) SET @Age -= 1;
    RETURN @Age;
END;
GO

-- Days remaining on a contract (negative = already overdue)
CREATE FUNCTION dbo.fn_ContractDaysRemaining (@ContractID INT)
RETURNS INT
AS
BEGIN
    DECLARE @EndDate DATE;
    SELECT @EndDate = EndDate FROM CONTRACT WHERE ContractID = @ContractID;
    IF @EndDate IS NULL RETURN NULL;
    RETURN DATEDIFF(DAY, CAST(GETDATE() AS DATE), @EndDate);
END;
GO

/* ====================== VIEWS ====================== */

-- Full contract information (contract list page)
CREATE VIEW dbo.vw_ContractInfo
AS
SELECT h.ContractID, h.CustomerID, k.CustomerName, k.Email AS CustomerEmail, h.EmployeeID, n.FullName, pb.DepartmentName,
       h.SignDate, h.EndDate,
       DATEDIFF(DAY, CAST(GETDATE() AS DATE), h.EndDate) AS DaysRemaining,
       h.SubTotal, h.TaxAmount, h.TotalValue, h.Status, h.Note,
       h.SentDate, h.RespondedDate, h.RejectReason, h.CompletedDate
FROM CONTRACT h
JOIN CUSTOMER k ON k.CustomerID = h.CustomerID
JOIN EMPLOYEE  n ON n.EmployeeID = h.EmployeeID
LEFT JOIN DEPARTMENT pb ON pb.DepartmentID = n.DepartmentID;
GO

-- One row per contract line (contract detail page)
CREATE VIEW dbo.vw_ContractDetail
AS
SELECT c.ContractID, c.ProductID, sp.ProductName, sp.ProductType, c.Quantity, c.UnitPrice,
       c.TaxRate,
       c.Quantity * c.UnitPrice AS LineSubTotal,
       ROUND(c.Quantity * c.UnitPrice * c.TaxRate / 100.0, 0) AS LineTaxAmount,
       c.Quantity * c.UnitPrice + ROUND(c.Quantity * c.UnitPrice * c.TaxRate / 100.0, 0) AS LineTotal
FROM CONTRACT_DETAIL c
JOIN PRODUCT_SERVICE sp ON sp.ProductID = c.ProductID;
GO

-- Revenue per customer (dashboard + reports). TotalValue includes tax, the tier uses TotalSubTotal.
CREATE VIEW dbo.vw_CustomerRevenue
AS
SELECT k.CustomerID, k.CustomerName, k.CustomerType, k.Tier, k.OwnerEmployeeID, k.IsActive,
       COUNT(h.ContractID)             AS ContractCount,
       ISNULL(SUM(h.SubTotal), 0)      AS TotalSubTotal,
       ISNULL(SUM(h.TaxAmount), 0)     AS TotalTax,
       ISNULL(SUM(h.TotalValue), 0)  AS TotalValue
FROM CUSTOMER k
LEFT JOIN CONTRACT h ON h.CustomerID = k.CustomerID
                    AND h.Status IN (N'Active', N'Expired')
GROUP BY k.CustomerID, k.CustomerName, k.CustomerType, k.Tier, k.OwnerEmployeeID, k.IsActive;
GO

-- Active contracts expiring in the next 30 days
CREATE VIEW dbo.vw_ExpiringContract
AS
SELECT h.ContractID, h.CustomerID, k.CustomerName, k.Phone, h.EmployeeID, n.FullName,
       h.EndDate,
       DATEDIFF(DAY, CAST(GETDATE() AS DATE), h.EndDate) AS DaysRemaining,
       h.TotalValue
FROM CONTRACT h
JOIN CUSTOMER k ON k.CustomerID = h.CustomerID
JOIN EMPLOYEE  n ON n.EmployeeID = h.EmployeeID
WHERE h.Status = N'Active'
  AND h.EndDate BETWEEN CAST(GETDATE() AS DATE) AND DATEADD(DAY, 30, CAST(GETDATE() AS DATE));
GO

-- Unresolved feedback (queries should ORDER BY Priority, DueDate)
CREATE VIEW dbo.vw_OpenFeedback
AS
SELECT p.FeedbackID, p.CustomerID, k.CustomerName, p.FeedbackType, p.Content,
       p.Priority,
       CASE p.Priority WHEN 1 THEN N'High' WHEN 2 THEN N'Medium' ELSE N'Low' END AS PriorityName,
       p.FeedbackStatus, p.EmployeeID, n.FullName, p.CreatedTime, p.DueDate,
       p.ServiceRequestID, r.Title AS ServiceRequestTitle,
       CASE WHEN p.DueDate < CAST(GETDATE() AS DATE) THEN 1 ELSE 0 END AS IsOverdue
FROM FEEDBACK p
JOIN CUSTOMER k ON k.CustomerID = p.CustomerID
LEFT JOIN EMPLOYEE n ON n.EmployeeID = p.EmployeeID
LEFT JOIN SERVICE_REQUEST r ON r.RequestID = p.ServiceRequestID
WHERE p.FeedbackStatus IN (N'New', N'InProgress');
GO

-- Care schedule: take the appointment of each customer's most recent care record (active customers only),
-- showing overdue, today and the next 7 days
CREATE VIEW dbo.vw_CareSchedule
AS
SELECT c.CareID, c.CustomerID, k.CustomerName, k.Phone, c.EmployeeID, n.FullName,
       c.CareType, c.Content, c.NextAppointmentDate,
       CASE WHEN c.NextAppointmentDate <  CAST(GETDATE() AS DATE) THEN N'Overdue'
            WHEN c.NextAppointmentDate =  CAST(GETDATE() AS DATE) THEN N'Today'
            ELSE N'Upcoming' END AS ScheduleStatus
FROM CARE c
JOIN CUSTOMER k ON k.CustomerID = c.CustomerID AND k.IsActive = 1
JOIN EMPLOYEE  n ON n.EmployeeID = c.EmployeeID
WHERE c.NextAppointmentDate IS NOT NULL
  AND c.NextAppointmentDate <= DATEADD(DAY, 7, CAST(GETDATE() AS DATE))
  AND NOT EXISTS (SELECT 1 FROM CARE c2          -- c is the latest care record (same day -> higher CareID wins)
                  WHERE c2.CustomerID = c.CustomerID
                    AND (c2.CareDate > c.CareDate OR (c2.CareDate = c.CareDate AND c2.CareID > c.CareID)));
GO

-- Customer interaction timeline (contacts + care + feedback) for the customer detail page
CREATE VIEW dbo.vw_InteractionHistory
AS
SELECT t.CustomerID, t.LogTime, t.Category, t.SubType, t.Content, t.Result, t.EmployeeID, n.FullName
FROM (
    SELECT CustomerID, ContactTime AS LogTime, N'Contact' AS Category, Channel AS SubType,
           Content AS Content, Result AS Result, EmployeeID
    FROM CONTACT
    UNION ALL
    SELECT CustomerID, CAST(CareDate AS DATETIME), N'Care', CareType, Content, Result, EmployeeID
    FROM CARE
    UNION ALL
    SELECT CustomerID, CreatedTime, N'Feedback', FeedbackType, Content, FeedbackStatus, EmployeeID
    FROM FEEDBACK
    UNION ALL
    SELECT CustomerID, CreatedTime, N'ServiceRequest', st.TypeName, r.Title, r.Status, r.AssignedEmployeeID
    FROM SERVICE_REQUEST r
    JOIN SERVICE_TYPE st ON st.ServiceTypeID = r.ServiceTypeID
) t
LEFT JOIN EMPLOYEE n ON n.EmployeeID = t.EmployeeID;
GO

-- Service requests with the labels a screen needs (customer + type + assignee)
CREATE VIEW dbo.vw_ServiceRequestInfo
AS
SELECT r.RequestID, r.CustomerID, k.CustomerName, r.ServiceTypeID, st.TypeName, r.ContractID,
       r.Title, r.Content, r.Priority, r.Status, r.CreatedTime,
       r.AssignedEmployeeID, n.FullName AS AssigneeName, r.CompletedDate, r.Response
FROM SERVICE_REQUEST r
JOIN CUSTOMER k ON k.CustomerID = r.CustomerID
JOIN SERVICE_TYPE st ON st.ServiceTypeID = r.ServiceTypeID
LEFT JOIN EMPLOYEE n ON n.EmployeeID = r.AssignedEmployeeID;
GO

-- Invoice with the customer/contract labels and the last payment attempt
CREATE VIEW dbo.vw_InvoiceInfo
AS
SELECT i.InvoiceID, i.InvoiceNo, i.ContractID, h.CustomerID, k.CustomerName, k.Email AS CustomerEmail,
       i.IssuedDate, i.DueDate, i.SubTotal, i.TaxAmount, i.TotalAmount, i.Status, i.Note,
       i.IssuedByEmployeeID,
       p.PaymentID, p.Status AS PaymentStatus, p.SubmittedTime, p.ProofFileName, p.RejectReason
FROM INVOICE i
JOIN CONTRACT h ON h.ContractID = i.ContractID
JOIN CUSTOMER k ON k.CustomerID = h.CustomerID
OUTER APPLY (SELECT TOP (1) * FROM PAYMENT
             WHERE InvoiceID = i.InvoiceID
             ORDER BY PaymentID DESC) p;
GO

-- Application settings at system scope (EmployeeID IS NULL) - what an anonymous visitor and the
-- settings page read. At most one row per key, guaranteed by UQ_Settings_Scope.
CREATE VIEW dbo.vw_SystemSettings
AS
SELECT s.SettingKey, s.SettingValue, s.DataType, s.Category, s.Description, s.UpdatedDate
FROM SETTINGS s
WHERE s.EmployeeID IS NULL;
GO

-- The settings an employee really gets: the personal row wins, the system default is the fallback.
-- EMPLOYEE x (every system key) left-joined to the personal rows, so the fallback rule lives here
-- and the application never re-implements it. IsOverridden marks a personal choice (a key that has
-- no system default is not listed - every key always has one).
CREATE VIEW dbo.vw_EffectiveSettings
AS
SELECT n.EmployeeID, n.FullName, n.DepartmentID,
       d.SettingKey,
       ISNULL(s.SettingValue, d.SettingValue) AS SettingValue,
       CASE WHEN s.SettingID IS NULL THEN 0 ELSE 1 END AS IsOverridden,
       d.DataType, d.Category, d.Description,
       CASE WHEN s.SettingID IS NULL THEN d.UpdatedDate ELSE s.UpdatedDate END AS UpdatedDate
FROM EMPLOYEE n
CROSS JOIN (SELECT * FROM SETTINGS WHERE EmployeeID IS NULL) d
LEFT JOIN SETTINGS s ON s.EmployeeID = n.EmployeeID AND s.SettingKey = d.SettingKey;
GO

/* ====================== STORED PROCEDURES ====================== */

-- Add a contract + its detail lines in one transaction.
-- @DetailJson example: N'[{"ProductID":1,"Quantity":2},{"ProductID":4,"Quantity":1,"UnitPrice":2500000}]'
-- If UnitPrice is omitted the product's current price is used. The product's TaxRate is copied
-- into the detail line (snapshot). A duplicate ProductID in one contract is rejected.
-- @Status accepts only 'Draft' (the normal flow) or 'Active' (sample data / legacy import).
CREATE PROCEDURE dbo.sp_AddContract
    @CustomerID         INT,
    @EmployeeID         INT,
    @EndDate   DATE,
    @DetailJson  NVARCHAR(MAX),
    @SignDate       DATE = NULL,
    @Note       NVARCHAR(500) = NULL,
    @Status    NVARCHAR(30) = N'Draft',
    @ContractID         INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRY
        IF @SignDate IS NULL SET @SignDate = CAST(GETDATE() AS DATE);

        IF NOT EXISTS (SELECT 1 FROM CUSTOMER WHERE CustomerID = @CustomerID AND IsActive = 1)
            THROW 50006, N'Customer does not exist or is no longer active.', 1;
        IF NOT EXISTS (SELECT 1 FROM EMPLOYEE WHERE EmployeeID = @EmployeeID)
            THROW 50007, N'Employee does not exist.', 1;
        IF @Status NOT IN (N'Draft', N'Active')
            THROW 50014, N'A new contract may only be created as "Draft" or "Active".', 1;
        IF @EndDate < @SignDate
            THROW 50015, N'The end date must be on or after the sign date.', 1;
        IF ISJSON(@DetailJson) <> 1
            THROW 50008, N'The contract details are not valid JSON.', 1;

        DECLARE @details TABLE (ProductID INT, Quantity INT, UnitPrice DECIMAL(18,2));
        INSERT INTO @details (ProductID, Quantity, UnitPrice)
        SELECT ProductID, Quantity, UnitPrice
        FROM OPENJSON(@DetailJson)
             WITH (ProductID INT '$.ProductID', Quantity INT '$.Quantity', UnitPrice DECIMAL(18,2) '$.UnitPrice');

        IF NOT EXISTS (SELECT 1 FROM @details)
            THROW 50001, N'A contract must have at least one detail line.', 1;
        IF EXISTS (SELECT 1 FROM @details WHERE Quantity IS NULL OR Quantity <= 0)
            THROW 50011, N'Quantity must be a positive integer.', 1;
        IF EXISTS (SELECT ProductID FROM @details GROUP BY ProductID HAVING COUNT(*) > 1)
            THROW 50009, N'A product may appear only once in a contract.', 1;
        IF EXISTS (SELECT 1 FROM @details c LEFT JOIN PRODUCT_SERVICE sp ON sp.ProductID = c.ProductID WHERE sp.ProductID IS NULL)
            THROW 50010, N'One of the products does not exist in the catalogue.', 1;

        BEGIN TRANSACTION;

        INSERT INTO CONTRACT (CustomerID, EmployeeID, SignDate, EndDate, Status, Note)
        VALUES (@CustomerID, @EmployeeID, @SignDate, @EndDate, @Status, @Note);
        SET @ContractID = SCOPE_IDENTITY();

        INSERT INTO CONTRACT_DETAIL (ContractID, ProductID, Quantity, UnitPrice, TaxRate)
        SELECT @ContractID, c.ProductID, c.Quantity, ISNULL(c.UnitPrice, sp.UnitPrice), sp.TaxRate
        FROM @details c
        JOIN PRODUCT_SERVICE sp ON sp.ProductID = c.ProductID;

        INSERT INTO CONTRACT_EVENT (ContractID, EventType, ActorType, ActorEmployeeID, Detail)
        VALUES (@ContractID, N'Created', N'Employee', @EmployeeID, N'Contract created as ' + @Status);

        COMMIT TRANSACTION;   -- SubTotal / TaxAmount / TotalValue and Tier have already been updated by the triggers
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- DEPRECATED: the "sign" step is replaced by the customer approval + payment confirmation flow.
-- It stays only so an old script does not fail with "procedure not found"; it now refuses to bypass
-- the workflow.
CREATE PROCEDURE dbo.sp_SignContract
    @ContractID   INT,
    @SignDate DATE = NULL
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM CONTRACT WHERE ContractID = @ContractID)
        THROW 50013, N'Contract not found.', 1;
    THROW 50016, N'Signing is replaced by the customer approval and payment confirmation flow.', 1;
END;
GO

-- Send a Draft contract to the customer portal
CREATE PROCEDURE dbo.sp_SendContract
    @ContractID INT,
    @EmployeeID INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @cur NVARCHAR(30);
    SELECT @cur = Status FROM CONTRACT WHERE ContractID = @ContractID;
    IF @cur IS NULL THROW 50013, N'Contract not found.', 1;
    IF @cur <> N'Draft' THROW 50016, N'Only a draft contract can be sent to the customer.', 1;

    UPDATE CONTRACT SET Status = N'Sent', SentDate = CAST(GETDATE() AS DATE) WHERE ContractID = @ContractID;

    INSERT INTO CONTRACT_EVENT (ContractID, EventType, ActorType, ActorEmployeeID, Detail)
    VALUES (@ContractID, N'Sent', CASE WHEN @EmployeeID IS NULL THEN N'System' ELSE N'Employee' END,
            @EmployeeID, N'Contract sent to the customer');
END;
GO

-- The customer accepts or rejects a contract that was sent to them
CREATE PROCEDURE dbo.sp_RespondContract
    @ContractID INT,
    @CustomerID INT,
    @Accept     BIT,
    @Reason     NVARCHAR(500) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @cur NVARCHAR(30), @owner INT;
    SELECT @cur = Status, @owner = CustomerID FROM CONTRACT WHERE ContractID = @ContractID;
    IF @cur IS NULL THROW 50013, N'Contract not found.', 1;
    IF @owner <> @CustomerID THROW 50022, N'This contract does not belong to the customer.', 1;
    IF @cur <> N'Sent' THROW 50016, N'Only a contract waiting for the customer can be answered.', 1;
    IF @Accept = 0 AND (@Reason IS NULL OR LTRIM(RTRIM(@Reason)) = N'')
        THROW 50017, N'A rejection must state a reason.', 1;

    IF @Accept = 1
    BEGIN
        UPDATE CONTRACT
        SET Status = N'AwaitingPayment', RespondedDate = CAST(GETDATE() AS DATE), RejectReason = NULL
        WHERE ContractID = @ContractID;
        INSERT INTO CONTRACT_EVENT (ContractID, EventType, ActorType, ActorCustomerID, Detail)
        VALUES (@ContractID, N'Accepted', N'Customer', @CustomerID, N'Customer accepted the contract');
    END
    ELSE
    BEGIN
        UPDATE CONTRACT
        SET Status = N'Rejected', RespondedDate = CAST(GETDATE() AS DATE), RejectReason = LEFT(@Reason, 500)
        WHERE ContractID = @ContractID;
        INSERT INTO CONTRACT_EVENT (ContractID, EventType, ActorType, ActorCustomerID, Detail)
        VALUES (@ContractID, N'Rejected', N'Customer', @CustomerID, LEFT(@Reason, 500));
    END
END;
GO

-- Issue the invoice (with the amounts copied from the contract) for an accepted contract
CREATE PROCEDURE dbo.sp_IssueInvoice
    @ContractID        INT,
    @IssuedByEmployeeID INT = NULL,
    @DueDate           DATE = NULL,
    @InvoiceID         INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRY
        DECLARE @cur NVARCHAR(30);
        SELECT @cur = Status FROM CONTRACT WHERE ContractID = @ContractID;
        IF @cur IS NULL THROW 50013, N'Contract not found.', 1;
        IF @cur <> N'AwaitingPayment' THROW 50016, N'Only an accepted contract can be invoiced.', 1;
        IF EXISTS (SELECT 1 FROM INVOICE WHERE ContractID = @ContractID AND Status = N'Issued')
            THROW 50019, N'This contract already has an open invoice.', 1;
        IF NOT EXISTS (SELECT 1 FROM COMPANY_BANK_ACCOUNT WHERE IsActive = 1 AND IsDefault = 1)
            THROW 50028, N'Configure the company bank account before issuing an invoice.', 1;

        IF @DueDate IS NULL SET @DueDate = DATEADD(DAY, 7, CAST(GETDATE() AS DATE));
        IF @DueDate < CAST(GETDATE() AS DATE)
            THROW 50015, N'The due date cannot be in the past.', 1;

        BEGIN TRANSACTION;

        DECLARE @no NVARCHAR(30), @seq INT;
        SELECT @seq = ISNULL(MAX(TRY_CAST(RIGHT(InvoiceNo, 4) AS INT)), 0) + 1
        FROM INVOICE WITH (UPDLOCK, HOLDLOCK)
        WHERE InvoiceNo LIKE N'INV-' + CONVERT(CHAR(8), GETDATE(), 112) + N'-%';
        SET @no = N'INV-' + CONVERT(CHAR(8), GETDATE(), 112) + N'-' + RIGHT(N'0000' + CAST(@seq AS NVARCHAR(4)), 4);

        INSERT INTO INVOICE (InvoiceNo, ContractID, IssuedDate, DueDate, SubTotal, TaxAmount, TotalAmount,
                             Status, IssuedByEmployeeID)
        SELECT @no, ContractID, CAST(GETDATE() AS DATE), @DueDate, SubTotal, TaxAmount, TotalValue,
               N'Issued', @IssuedByEmployeeID
        FROM CONTRACT WHERE ContractID = @ContractID;
        SET @InvoiceID = SCOPE_IDENTITY();

        INSERT INTO CONTRACT_EVENT (ContractID, EventType, ActorType, ActorEmployeeID, Detail)
        VALUES (@ContractID, N'InvoiceIssued', CASE WHEN @IssuedByEmployeeID IS NULL THEN N'System' ELSE N'Employee' END,
                @IssuedByEmployeeID, N'Invoice ' + @no + N' issued');

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- Customer submits a bank-transfer proof for an open invoice
CREATE PROCEDURE dbo.sp_SubmitPayment
    @InvoiceID    INT,
    @CustomerID   INT,
    @Amount       DECIMAL(18,2),
    @Method       NVARCHAR(20) = N'BankTransfer',
    @Reference    NVARCHAR(100) = NULL,
    @ProofFilePath NVARCHAR(300),
    @ProofFileName NVARCHAR(200),
    @PaymentID    INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRY
        DECLARE @contractID INT, @contractStatus NVARCHAR(30), @invoiceStatus NVARCHAR(20),
                @owner INT, @total DECIMAL(18,2);
        SELECT @contractID = i.ContractID, @invoiceStatus = i.Status, @total = i.TotalAmount
        FROM INVOICE i WHERE i.InvoiceID = @InvoiceID;
        IF @contractID IS NULL THROW 50018, N'Invoice not found.', 1;
        SELECT @contractStatus = Status, @owner = CustomerID FROM CONTRACT WHERE ContractID = @contractID;
        IF @owner <> @CustomerID THROW 50022, N'This invoice does not belong to the customer.', 1;
        IF @invoiceStatus <> N'Issued' THROW 50016, N'This invoice is no longer open for payment.', 1;
        IF @contractStatus <> N'AwaitingPayment' THROW 50016, N'This contract is not waiting for payment.', 1;
        IF @Method NOT IN (N'BankTransfer', N'Cash') THROW 50029, N'Invalid payment method.', 1;
        IF @Amount IS NULL OR @Amount <= 0 OR @Amount <> @total
            THROW 50029, N'The payment amount must equal the invoice total.', 1;
        IF @ProofFilePath IS NULL OR LTRIM(RTRIM(@ProofFilePath)) = N''
            THROW 50029, N'A payment proof file is required.', 1;

        BEGIN TRANSACTION;

        INSERT INTO PAYMENT (InvoiceID, Amount, Method, Reference, ProofFilePath, ProofFileName, Status)
        VALUES (@InvoiceID, @Amount, @Method, @Reference, @ProofFilePath, @ProofFileName, N'Submitted');
        SET @PaymentID = SCOPE_IDENTITY();

        UPDATE CONTRACT SET Status = N'PaymentSubmitted' WHERE ContractID = @contractID;

        INSERT INTO CONTRACT_EVENT (ContractID, EventType, ActorType, ActorCustomerID, Detail)
        VALUES (@contractID, N'PaymentSubmitted', N'Customer', @CustomerID,
                N'Payment proof submitted (' + CAST(@Amount AS NVARCHAR(30)) + N')');

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- Manager confirms the money arrived: contract becomes Active (this is the "signing" moment)
CREATE PROCEDURE dbo.sp_ConfirmPayment
    @PaymentID  INT,
    @EmployeeID INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRY
        DECLARE @invoiceID INT, @paymentStatus NVARCHAR(20), @contractID INT, @contractStatus NVARCHAR(30),
                @endDate DATE;
        SELECT @invoiceID = InvoiceID, @paymentStatus = Status FROM PAYMENT WHERE PaymentID = @PaymentID;
        IF @invoiceID IS NULL THROW 50020, N'Payment not found.', 1;
        IF @paymentStatus <> N'Submitted' THROW 50021, N'This payment is not waiting for confirmation.', 1;
        SELECT @contractID = ContractID FROM INVOICE WHERE InvoiceID = @invoiceID;
        SELECT @contractStatus = Status, @endDate = EndDate FROM CONTRACT WHERE ContractID = @contractID;
        IF @contractStatus <> N'PaymentSubmitted' THROW 50016, N'This contract is not waiting for payment confirmation.', 1;
        IF @endDate < CAST(GETDATE() AS DATE)
            THROW 50015, N'The contract end date is already in the past; renew it instead of confirming.', 1;

        BEGIN TRANSACTION;

        UPDATE PAYMENT
        SET Status = N'Confirmed', ConfirmedByEmployeeID = @EmployeeID, ConfirmedTime = SYSDATETIME(), RejectReason = NULL
        WHERE PaymentID = @PaymentID;
        UPDATE INVOICE SET Status = N'Paid' WHERE InvoiceID = @invoiceID;
        UPDATE CONTRACT
        SET Status = N'Active', SignDate = CAST(GETDATE() AS DATE), CompletedDate = CAST(GETDATE() AS DATE)
        WHERE ContractID = @contractID;

        INSERT INTO CONTRACT_EVENT (ContractID, EventType, ActorType, ActorEmployeeID, Detail)
        VALUES (@contractID, N'PaymentConfirmed', N'Employee', @EmployeeID, N'Payment confirmed');

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- Manager rejects the proof; the customer can submit another one
CREATE PROCEDURE dbo.sp_RejectPayment
    @PaymentID  INT,
    @EmployeeID INT,
    @Reason     NVARCHAR(300)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRY
        DECLARE @invoiceID INT, @paymentStatus NVARCHAR(20), @contractID INT, @contractStatus NVARCHAR(30);
        SELECT @invoiceID = InvoiceID, @paymentStatus = Status FROM PAYMENT WHERE PaymentID = @PaymentID;
        IF @invoiceID IS NULL THROW 50020, N'Payment not found.', 1;
        IF @paymentStatus <> N'Submitted' THROW 50021, N'This payment is not waiting for confirmation.', 1;
        IF @Reason IS NULL OR LTRIM(RTRIM(@Reason)) = N'' THROW 50017, N'A rejection must state a reason.', 1;
        SELECT @contractID = ContractID FROM INVOICE WHERE InvoiceID = @invoiceID;
        SELECT @contractStatus = Status FROM CONTRACT WHERE ContractID = @contractID;
        IF @contractStatus <> N'PaymentSubmitted' THROW 50016, N'This contract is not waiting for payment confirmation.', 1;

        BEGIN TRANSACTION;

        UPDATE PAYMENT
        SET Status = N'Rejected', ConfirmedByEmployeeID = @EmployeeID, ConfirmedTime = SYSDATETIME(),
            RejectReason = LEFT(@Reason, 300)
        WHERE PaymentID = @PaymentID;
        UPDATE CONTRACT SET Status = N'AwaitingPayment' WHERE ContractID = @contractID;

        INSERT INTO CONTRACT_EVENT (ContractID, EventType, ActorType, ActorEmployeeID, Detail)
        VALUES (@contractID, N'PaymentRejected', N'Employee', @EmployeeID, LEFT(@Reason, 300));

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- Renew a contract (Active / Expired) to a new date and set it back to "Active"
CREATE PROCEDURE dbo.sp_RenewContract
    @ContractID          INT,
    @NewEndDate DATE
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @curStatus NVARCHAR(30), @curEndDate DATE;
    SELECT @curStatus = Status, @curEndDate = EndDate FROM CONTRACT WHERE ContractID = @ContractID;
    IF @curStatus IS NULL THROW 50013, N'Contract not found.', 1;
    IF @curStatus NOT IN (N'Active', N'Expired')
        THROW 50014, N'Only an "Active" or "Expired" contract can be renewed.', 1;
    IF @NewEndDate <= @curEndDate OR @NewEndDate < CAST(GETDATE() AS DATE)
        THROW 50015, N'The new end date must be after the current end date and not in the past.', 1;

    UPDATE CONTRACT SET EndDate = @NewEndDate, Status = N'Active' WHERE ContractID = @ContractID;

    INSERT INTO CONTRACT_EVENT (ContractID, EventType, ActorType, ActorEmployeeID, Detail)
    VALUES (@ContractID, N'Renewed', N'Employee', TRY_CAST(SESSION_CONTEXT(N'EmployeeID') AS INT),
            N'New end date ' + CONVERT(CHAR(10), @NewEndDate, 23));
END;
GO

-- Cancel a contract in one of the pre-completion states, appending the reason to Note
CREATE PROCEDURE dbo.sp_CancelContract
    @ContractID INT,
    @Reason NVARCHAR(300) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRY
        DECLARE @curStatus NVARCHAR(30);
        SELECT @curStatus = Status FROM CONTRACT WHERE ContractID = @ContractID;
        IF @curStatus IS NULL THROW 50013, N'Contract not found.', 1;
        IF @curStatus NOT IN (N'Draft', N'Sent', N'AwaitingPayment', N'PaymentSubmitted')
            THROW 50014, N'Only a contract that is not completed can be cancelled.', 1;

        BEGIN TRANSACTION;

        UPDATE INVOICE SET Status = N'Void' WHERE ContractID = @ContractID AND Status = N'Issued';
        UPDATE PAYMENT SET Status = N'Rejected', RejectReason = N'Contract cancelled'
        WHERE InvoiceID IN (SELECT InvoiceID FROM INVOICE WHERE ContractID = @ContractID)
          AND Status = N'Submitted';

        UPDATE CONTRACT
        SET Status = N'Cancelled',
            Note = LEFT(ISNULL(Note + N' | ', N'') + N'Cancelled: ' + ISNULL(@Reason, N'(no reason given)'), 500)
        WHERE ContractID = @ContractID;

        INSERT INTO CONTRACT_EVENT (ContractID, EventType, ActorType, ActorEmployeeID, Detail)
        VALUES (@ContractID, N'Cancelled', N'Employee', TRY_CAST(SESSION_CONTEXT(N'EmployeeID') AS INT),
                LEFT(ISNULL(@Reason, N'(no reason given)'), 500));

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- Search customers by keyword (name / email / phone), tier, owning employee; a NULL parameter is ignored
-- @ActiveOnly = 1 (default): active customers only; 0: include deactivated ones
-- @PageNumber / @PageSize: the paging is done here rather than in the application, so a page is a
--     page of the whole result. @SortBy is Name (default) / CreatedDate / TotalValue, and anything
--     else falls back to Name; the column is read through a CASE, never concatenated into the SQL.
--     TotalRows carries the number of matching rows before paging - the pager needs it, and it is
--     missing (no rows at all) exactly when the result is empty.
CREATE PROCEDURE dbo.sp_SearchCustomer
    @Keyword       NVARCHAR(100) = NULL,
    @Tier       NVARCHAR(50)  = NULL,
    @OwnerEmployeeID INT           = NULL,
    @ActiveOnly  BIT           = 1,
    @PageNumber  INT           = 1,
    @PageSize    INT           = 20,
    @SortBy      NVARCHAR(20)  = N'Name',
    @SortDesc    BIT           = 0
AS
BEGIN
    SET NOCOUNT ON;

    -- A hand-written call may pass anything; the procedure clamps instead of failing.
    IF @PageNumber IS NULL OR @PageNumber < 1 SET @PageNumber = 1;
    IF @PageSize   IS NULL OR @PageSize   < 1 SET @PageSize   = 20;
    IF @PageSize   > 100                    SET @PageSize   = 100;
    IF @SortBy IS NULL OR @SortBy NOT IN (N'Name', N'CreatedDate', N'TotalValue') SET @SortBy = N'Name';

    ;WITH Matched AS (
        SELECT k.CustomerID, k.CustomerName, k.CustomerType, k.Email, k.Phone, k.Address, k.Tier,
               k.CreatedDate, k.OwnerEmployeeID, n.FullName AS OwnerName, k.IsActive,
               dbo.fn_CustomerContractTotal(k.CustomerID) AS TotalValue
        FROM CUSTOMER k
        LEFT JOIN EMPLOYEE n ON n.EmployeeID = k.OwnerEmployeeID
        WHERE (@Keyword IS NULL OR k.CustomerName LIKE N'%' + @Keyword + N'%'
                               OR k.Email LIKE N'%' + @Keyword + N'%'
                               OR k.Phone    LIKE N'%' + @Keyword + N'%')
          AND (@Tier IS NULL OR k.Tier = @Tier)
          AND (@OwnerEmployeeID IS NULL OR k.OwnerEmployeeID = @OwnerEmployeeID)
          AND (@ActiveOnly = 0 OR k.IsActive = 1)
    )
    SELECT CustomerID, CustomerName, CustomerType, Email, Phone, Address, Tier, CreatedDate,
           OwnerEmployeeID, OwnerName, IsActive, TotalValue,
           COUNT(*) OVER () AS TotalRows
    FROM Matched
    -- Only one of the six CASE branches is non-NULL for the chosen @SortBy, and the same values are
    -- used for both paging and ordering. CustomerID is the final tie-breaker so that paging is
    -- deterministic when several rows share the sort value.
    ORDER BY
        CASE WHEN @SortBy = N'CreatedDate' AND @SortDesc = 0 THEN CreatedDate END ASC,
        CASE WHEN @SortBy = N'CreatedDate' AND @SortDesc = 1 THEN CreatedDate END DESC,
        CASE WHEN @SortBy = N'TotalValue'  AND @SortDesc = 0 THEN TotalValue  END ASC,
        CASE WHEN @SortBy = N'TotalValue'  AND @SortDesc = 1 THEN TotalValue  END DESC,
        CASE WHEN @SortBy = N'Name'        AND @SortDesc = 0 THEN CustomerName END ASC,
        CASE WHEN @SortBy = N'Name'        AND @SortDesc = 1 THEN CustomerName END DESC,
        CustomerID
    OFFSET (@PageNumber - 1) * @PageSize ROWS FETCH NEXT @PageSize ROWS ONLY;
END;
GO

-- Soft delete / restore a customer (used instead of DELETE on the web)
CREATE PROCEDURE dbo.sp_SetCustomerStatus
    @CustomerID     INT,
    @IsActive BIT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM CUSTOMER WHERE CustomerID = @CustomerID)
        THROW 50006, N'Customer not found.', 1;
    UPDATE CUSTOMER SET IsActive = @IsActive WHERE CustomerID = @CustomerID;
END;
GO

-- Assign an employee to handle a feedback item, moving it to "InProgress"
CREATE PROCEDURE dbo.sp_AssignFeedback
    @FeedbackID INT,
    @EmployeeID INT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM FEEDBACK WHERE FeedbackID = @FeedbackID)
        THROW 50002, N'Feedback not found.', 1;
    IF NOT EXISTS (SELECT 1 FROM EMPLOYEE WHERE EmployeeID = @EmployeeID)
        THROW 50003, N'Employee not found.', 1;

    UPDATE FEEDBACK
    SET EmployeeID = @EmployeeID,
        FeedbackStatus = CASE WHEN FeedbackStatus = N'New' THEN N'InProgress' ELSE FeedbackStatus END
    WHERE FeedbackID = @FeedbackID;
END;
GO

-- Change the feedback status (ResolvedDate is filled/cleared by a trigger)
CREATE PROCEDURE dbo.sp_UpdateFeedbackStatus
    @FeedbackID      INT,
    @Status NVARCHAR(50),
    @Note    NVARCHAR(500) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    IF @Status NOT IN (N'New', N'InProgress', N'Resolved', N'Closed')
        THROW 50012, N'Invalid feedback status.', 1;
    IF NOT EXISTS (SELECT 1 FROM FEEDBACK WHERE FeedbackID = @FeedbackID)
        THROW 50002, N'Feedback not found.', 1;
    IF @Status <> N'New'
       AND EXISTS (SELECT 1 FROM FEEDBACK WHERE FeedbackID = @FeedbackID AND EmployeeID IS NULL)
        THROW 50004, N'Feedback must be assigned to an employee before moving to a processing status.', 1;

    UPDATE FEEDBACK
    SET FeedbackStatus = @Status,
        Note = ISNULL(@Note, Note)
    WHERE FeedbackID = @FeedbackID;
END;
GO

-- Monthly revenue for a year (by sign date, excluding cancelled / pending contracts)
CREATE PROCEDURE dbo.sp_MonthlyRevenue
    @Year INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT m.Month, COUNT(h.ContractID) AS ContractCount,
           ISNULL(SUM(h.SubTotal), 0) AS SubTotal,
           ISNULL(SUM(h.TaxAmount), 0) AS TaxAmount,
           ISNULL(SUM(h.TotalValue), 0) AS Revenue
    FROM (VALUES (1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12)) AS m(Month)
    LEFT JOIN CONTRACT h ON h.SignDate >= DATEFROMPARTS(@Year, 1, 1)
                        AND h.SignDate <  DATEFROMPARTS(@Year + 1, 1, 1)
                        AND MONTH(h.SignDate) = m.Month
                        AND h.Status IN (N'Active', N'Expired')
    GROUP BY m.Month
    ORDER BY m.Month;
END;
GO

-- Care statistics by month and type, with the average satisfaction score
CREATE PROCEDURE dbo.sp_MonthlyCareStats
    @Year INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT MONTH(CareDate) AS Month, CareType, COUNT(*) AS VisitCount,
           AVG(CAST(SatisfactionScore AS DECIMAL(4,2))) AS AvgSatisfaction
    FROM CARE
    WHERE CareDate >= DATEFROMPARTS(@Year, 1, 1) AND CareDate < DATEFROMPARTS(@Year + 1, 1, 1)
    GROUP BY MONTH(CareDate), CareType
    ORDER BY Month, CareType;
END;
GO

-- Overall dashboard metrics (one row)
CREATE PROCEDURE dbo.sp_DashboardSummary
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
        (SELECT AVG(CAST(SatisfactionScore AS DECIMAL(4,2))) FROM CARE
          WHERE SatisfactionScore IS NOT NULL AND CareDate >= DATEADD(DAY, -180, @Today))                AS AvgSatisfaction180Days;
END;
GO

-- Move overdue contracts to "Expired" (should run daily through a SQL Agent job)
CREATE PROCEDURE dbo.sp_ExpireContracts
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @expired TABLE (ContractID INT);
    UPDATE CONTRACT
    SET Status = N'Expired'
    OUTPUT inserted.ContractID INTO @expired
    WHERE Status = N'Active'
      AND EndDate < CAST(GETDATE() AS DATE);

    INSERT INTO CONTRACT_EVENT (ContractID, EventType, ActorType, Detail)
    SELECT ContractID, N'Expired', N'System', N'End date passed' FROM @expired;

    SELECT @@ROWCOUNT AS UpdatedContracts;
END;
GO

-- Assign a staff member to a customer service request
CREATE PROCEDURE dbo.sp_AssignServiceRequest
    @RequestID  INT,
    @EmployeeID INT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM SERVICE_REQUEST WHERE RequestID = @RequestID)
        THROW 50023, N'Service request not found.', 1;
    IF NOT EXISTS (SELECT 1 FROM EMPLOYEE WHERE EmployeeID = @EmployeeID)
        THROW 50003, N'Employee not found.', 1;

    UPDATE SERVICE_REQUEST
    SET AssignedEmployeeID = @EmployeeID,
        Status = CASE WHEN Status = N'New' THEN N'InProgress' ELSE Status END
    WHERE RequestID = @RequestID;
END;
GO

-- Change the status of a service request (Completed / Cancelled fill CompletedDate)
CREATE PROCEDURE dbo.sp_UpdateServiceRequestStatus
    @RequestID INT,
    @Status    NVARCHAR(20),
    @Response  NVARCHAR(1000) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    IF @Status NOT IN (N'New', N'InProgress', N'Completed', N'Cancelled')
        THROW 50024, N'Invalid service request status.', 1;
    IF NOT EXISTS (SELECT 1 FROM SERVICE_REQUEST WHERE RequestID = @RequestID)
        THROW 50023, N'Service request not found.', 1;
    IF @Status IN (N'InProgress', N'Completed')
       AND EXISTS (SELECT 1 FROM SERVICE_REQUEST WHERE RequestID = @RequestID AND AssignedEmployeeID IS NULL)
        THROW 50024, N'Assign a staff member before processing this service request.', 1;

    UPDATE SERVICE_REQUEST
    SET Status = @Status,
        Response = ISNULL(@Response, Response),
        CompletedDate = CASE WHEN @Status IN (N'Completed', N'Cancelled') THEN CAST(GETDATE() AS DATE)
                             ELSE NULL END
    WHERE RequestID = @RequestID;
END;
GO

-- Manager approves or rejects a self-registered customer account
CREATE PROCEDURE dbo.sp_ApproveCustomerAccount
    @CustomerAccountID INT,
    @EmployeeID        INT,
    @Approve           BIT,
    @Reason            NVARCHAR(300) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM CUSTOMER_ACCOUNT WHERE CustomerAccountID = @CustomerAccountID)
        THROW 50022, N'Customer account not found.', 1;

    UPDATE CUSTOMER_ACCOUNT
    SET IsApproved = @Approve,
        ApprovedByEmployeeID = @EmployeeID,
        ApprovedDate = SYSDATETIME(),
        RejectReason = CASE WHEN @Approve = 1 THEN NULL ELSE LEFT(@Reason, 300) END
    WHERE CustomerAccountID = @CustomerAccountID;
END;
GO

-- Lock or unlock a customer portal account
CREATE PROCEDURE dbo.sp_SetCustomerAccountStatus
    @CustomerAccountID INT,
    @IsActive          BIT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM CUSTOMER_ACCOUNT WHERE CustomerAccountID = @CustomerAccountID)
        THROW 50022, N'Customer account not found.', 1;
    UPDATE CUSTOMER_ACCOUNT SET IsActive = @IsActive WHERE CustomerAccountID = @CustomerAccountID;
END;
GO

/* ====================== TRIGGERS ====================== */

-- 1. Insert/update/delete a contract detail line -> recompute SubTotal, TaxAmount and TotalValue
--    Prices are before tax; each line's tax is rounded to a whole VND before summing.
CREATE TRIGGER dbo.trg_ContractDetail_UpdateTotal
ON CONTRACT_DETAIL
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    -- One statement: the CHECK CHK_Contract_TotalValue (TotalValue = SubTotal + TaxAmount) is evaluated
    -- after every statement, so the three columns must be written together.
    UPDATE h
    SET SubTotal   = ISNULL(t.LineSubTotal, 0),
        TaxAmount  = ISNULL(t.LineTaxAmount, 0),
        TotalValue = ISNULL(t.LineSubTotal, 0) + ISNULL(t.LineTaxAmount, 0)
    FROM CONTRACT h
    OUTER APPLY (SELECT SUM(c.Quantity * c.UnitPrice) AS LineSubTotal,
                        SUM(ROUND(c.Quantity * c.UnitPrice * c.TaxRate / 100.0, 0)) AS LineTaxAmount
                 FROM CONTRACT_DETAIL c
                 WHERE c.ContractID = h.ContractID) t
    WHERE h.ContractID IN (SELECT ContractID FROM inserted UNION SELECT ContractID FROM deleted);
END;
GO

-- 2. A contract changed -> re-rank the customer tier
--    (requires 'nested triggers' = ON, the SQL Server default, because trigger 1 updates CONTRACT,
--     which in turn fires this trigger)
CREATE TRIGGER dbo.trg_Contract_UpdateTier
ON CONTRACT
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE k
    SET Tier = dbo.fn_CustomerTier(dbo.fn_CustomerContractTotal(k.CustomerID))
    FROM CUSTOMER k
    WHERE k.CustomerID IN (SELECT CustomerID FROM inserted UNION SELECT CustomerID FROM deleted);
END;
GO

-- 2b. Care record: a satisfaction score is allowed only for a care type that requires a survey
CREATE TRIGGER dbo.trg_Care_ValidateSatisfaction
ON CARE
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (
        SELECT 1
        FROM inserted i
        JOIN CARE_TYPE t ON t.TypeName = i.CareType
        WHERE i.SatisfactionScore IS NOT NULL AND t.RequiresSurvey = 0)
        THROW 50025, N'A satisfaction score is only allowed for a care type that requires a survey.', 1;
END;
GO

-- 3. Feedback: fill ResolvedDate when "Resolved"/"Closed"; clear it when reopened
--    (the assignee requirement has moved to the CHECK constraint CHK_Feedback_Assignee)
CREATE TRIGGER dbo.trg_Feedback_FillResolvedDate
ON FEEDBACK
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE p
    SET ResolvedDate = CASE WHEN i.FeedbackStatus IN (N'Resolved', N'Closed')
                        THEN CAST(GETDATE() AS DATE) ELSE NULL END
    FROM FEEDBACK p
    JOIN inserted i ON i.FeedbackID = p.FeedbackID
    WHERE (i.FeedbackStatus IN (N'Resolved', N'Closed') AND p.ResolvedDate IS NULL)
       OR (i.FeedbackStatus NOT IN (N'Resolved', N'Closed') AND p.ResolvedDate IS NOT NULL);
END;
GO

-- 4. Reject deleting a customer that still has contracts; otherwise delete the related care data too
--    (the web app should use sp_SetCustomerStatus for a soft delete instead of DELETE)
CREATE TRIGGER dbo.trg_Customer_PreventDelete
ON CUSTOMER
INSTEAD OF DELETE
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF EXISTS (SELECT 1 FROM CONTRACT h JOIN deleted d ON d.CustomerID = h.CustomerID)
        THROW 50005, N'Cannot delete a customer that still has contracts. Use sp_SetCustomerStatus to deactivate instead.', 1;

    DELETE FROM CONTACT  WHERE CustomerID IN (SELECT CustomerID FROM deleted);
    DELETE FROM CARE WHERE CustomerID IN (SELECT CustomerID FROM deleted);
    DELETE FROM FEEDBACK WHERE CustomerID IN (SELECT CustomerID FROM deleted);
    DELETE FROM SERVICE_REQUEST WHERE CustomerID IN (SELECT CustomerID FROM deleted);
    DELETE FROM CUSTOMER_ACCOUNT WHERE CustomerID IN (SELECT CustomerID FROM deleted);
    DELETE FROM CUSTOMER WHERE CustomerID IN (SELECT CustomerID FROM deleted);
END;
GO

-- 5. Contract audit log: insert / status change / delete (the actor is read from SESSION_CONTEXT 'EmployeeID')
CREATE TRIGGER dbo.trg_Contract_AuditLog
ON CONTRACT
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @actorID INT = TRY_CAST(SESSION_CONTEXT(N'EmployeeID') AS INT);

    INSERT INTO AUDIT_LOG (EmployeeID, TableName, RecordID, Action, Detail)
    SELECT @actorID, N'CONTRACT', i.ContractID, N'Insert', N'Customer ' + CAST(i.CustomerID AS NVARCHAR(10))
    FROM inserted i
    WHERE NOT EXISTS (SELECT 1 FROM deleted d WHERE d.ContractID = i.ContractID);

    INSERT INTO AUDIT_LOG (EmployeeID, TableName, RecordID, Action, Detail)
    SELECT @actorID, N'CONTRACT', i.ContractID, N'StatusChange', d.Status + N' -> ' + i.Status
    FROM inserted i
    JOIN deleted d ON d.ContractID = i.ContractID
    WHERE i.Status <> d.Status;

    INSERT INTO AUDIT_LOG (EmployeeID, TableName, RecordID, Action, Detail)
    SELECT @actorID, N'CONTRACT', d.ContractID, N'Delete', N'Customer ' + CAST(d.CustomerID AS NVARCHAR(10))
    FROM deleted d
    WHERE NOT EXISTS (SELECT 1 FROM inserted i WHERE i.ContractID = d.ContractID);
END;
GO

-- 6. Feedback audit log: status change or assignee change
CREATE TRIGGER dbo.trg_Feedback_AuditLog
ON FEEDBACK
AFTER UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @actorID INT = TRY_CAST(SESSION_CONTEXT(N'EmployeeID') AS INT);

    INSERT INTO AUDIT_LOG (EmployeeID, TableName, RecordID, Action, Detail)
    SELECT @actorID, N'FEEDBACK', i.FeedbackID,
           CASE WHEN ISNULL(i.EmployeeID, 0) <> ISNULL(d.EmployeeID, 0) THEN N'Assign' ELSE N'StatusChange' END,
           d.FeedbackStatus + N' -> ' + i.FeedbackStatus
             + N' | Assignee: ' + ISNULL(CAST(d.EmployeeID AS NVARCHAR(10)), N'none')
             + N' -> ' + ISNULL(CAST(i.EmployeeID AS NVARCHAR(10)), N'none')
    FROM inserted i
    JOIN deleted d ON d.FeedbackID = i.FeedbackID
    WHERE i.FeedbackStatus <> d.FeedbackStatus OR ISNULL(i.EmployeeID, 0) <> ISNULL(d.EmployeeID, 0);
END;
GO

-- 7. Product / service audit log: insert / change / delete
--    Detail keeps the values, never a translated sentence, so the log does not depend on the language
--    of the person reading it later.
CREATE TRIGGER dbo.trg_Product_AuditLog
ON PRODUCT_SERVICE
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @actorID INT = TRY_CAST(SESSION_CONTEXT(N'EmployeeID') AS INT);

    INSERT INTO AUDIT_LOG (EmployeeID, TableName, RecordID, Action, Detail)
    SELECT @actorID, N'PRODUCT_SERVICE', i.ProductID, N'Insert',
           LEFT(i.ProductName + N' | ' + i.ProductType + N' | ' + CAST(i.UnitPrice AS NVARCHAR(30)), 500)
    FROM inserted i
    WHERE NOT EXISTS (SELECT 1 FROM deleted d WHERE d.ProductID = i.ProductID);

    INSERT INTO AUDIT_LOG (EmployeeID, TableName, RecordID, Action, Detail)
    SELECT @actorID, N'PRODUCT_SERVICE', i.ProductID, N'Update',
           LEFT(
               CASE WHEN i.ProductName <> d.ProductName
                    THEN N'Name: ' + d.ProductName + N' -> ' + i.ProductName + N' | ' ELSE N'' END
             + CASE WHEN i.ProductType <> d.ProductType
                    THEN N'Type: ' + d.ProductType + N' -> ' + i.ProductType + N' | ' ELSE N'' END
             + CASE WHEN i.UnitPrice <> d.UnitPrice
                    THEN N'UnitPrice: ' + CAST(d.UnitPrice AS NVARCHAR(30)) + N' -> '
                         + CAST(i.UnitPrice AS NVARCHAR(30)) + N' | ' ELSE N'' END
             + CASE WHEN i.TaxRate <> d.TaxRate
                    THEN N'TaxRate: ' + CAST(d.TaxRate AS NVARCHAR(10)) + N' -> '
                         + CAST(i.TaxRate AS NVARCHAR(10)) + N' | ' ELSE N'' END
             + CASE WHEN ISNULL(i.Description, N'') <> ISNULL(d.Description, N'')
                    THEN N'Description changed' ELSE N'' END, 500)
    FROM inserted i
    JOIN deleted d ON d.ProductID = i.ProductID
    WHERE i.ProductName <> d.ProductName
       OR i.ProductType <> d.ProductType
       OR i.UnitPrice <> d.UnitPrice
       OR i.TaxRate <> d.TaxRate
       OR ISNULL(i.Description, N'') <> ISNULL(d.Description, N'');

    INSERT INTO AUDIT_LOG (EmployeeID, TableName, RecordID, Action, Detail)
    SELECT @actorID, N'PRODUCT_SERVICE', d.ProductID, N'Delete', LEFT(d.ProductName, 500)
    FROM deleted d
    WHERE NOT EXISTS (SELECT 1 FROM inserted i WHERE i.ProductID = d.ProductID);
END;
GO

-- 8. Employee audit log: insert / change / delete. Deleting an employee is blocked by the foreign keys
--    of CONTRACT, CONTACT, CARE, FEEDBACK and AUDIT_LOG, so in practice this trigger only sees inserts
--    and updates; it is still complete for a direct change made in SQL Server.
CREATE TRIGGER dbo.trg_Employee_AuditLog
ON EMPLOYEE
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @actorID INT = TRY_CAST(SESSION_CONTEXT(N'EmployeeID') AS INT);

    INSERT INTO AUDIT_LOG (EmployeeID, TableName, RecordID, Action, Detail)
    SELECT @actorID, N'EMPLOYEE', i.EmployeeID, N'Insert',
           LEFT(N'Department ' + CAST(i.DepartmentID AS NVARCHAR(10)) + N' | ' + i.Position, 500)
    FROM inserted i
    WHERE NOT EXISTS (SELECT 1 FROM deleted d WHERE d.EmployeeID = i.EmployeeID);

    INSERT INTO AUDIT_LOG (EmployeeID, TableName, RecordID, Action, Detail)
    SELECT @actorID, N'EMPLOYEE', i.EmployeeID, N'Update',
           LEFT(
               CASE WHEN i.FullName <> d.FullName
                    THEN N'Name: ' + d.FullName + N' -> ' + i.FullName + N' | ' ELSE N'' END
             + CASE WHEN i.DepartmentID <> d.DepartmentID
                    THEN N'Department: ' + CAST(d.DepartmentID AS NVARCHAR(10)) + N' -> '
                         + CAST(i.DepartmentID AS NVARCHAR(10)) + N' | ' ELSE N'' END
             + CASE WHEN i.Position <> d.Position
                    THEN N'Position: ' + d.Position + N' -> ' + i.Position + N' | ' ELSE N'' END
             + CASE WHEN i.Email <> d.Email THEN N'Email changed | ' ELSE N'' END
             + CASE WHEN i.Phone <> d.Phone THEN N'Phone changed | ' ELSE N'' END
             + CASE WHEN i.Gender <> d.Gender
                    THEN N'Gender: ' + d.Gender + N' -> ' + i.Gender ELSE N'' END, 500)
    FROM inserted i
    JOIN deleted d ON d.EmployeeID = i.EmployeeID
    WHERE i.FullName <> d.FullName
       OR i.DepartmentID <> d.DepartmentID
       OR i.Position <> d.Position
       OR i.Email <> d.Email
       OR i.Phone <> d.Phone
       OR i.Gender <> d.Gender;

    INSERT INTO AUDIT_LOG (EmployeeID, TableName, RecordID, Action, Detail)
    SELECT @actorID, N'EMPLOYEE', d.EmployeeID, N'Delete',
           LEFT(d.FullName + N' | ' + d.Email, 500)
    FROM deleted d
    WHERE NOT EXISTS (SELECT 1 FROM inserted i WHERE i.EmployeeID = d.EmployeeID);
END;
GO

-- 9. Account audit log: create / role or lock change / delete.
--    The password hash is NEVER written to the log. An UPDATE that only replaces the hash - the
--    sign-in upgrade from the demo SHA2 hash to PasswordHasher - is skipped on purpose, otherwise
--    every first sign-in would fill the log with noise.
CREATE TRIGGER dbo.trg_Account_AuditLog
ON ACCOUNT
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @actorID INT = TRY_CAST(SESSION_CONTEXT(N'EmployeeID') AS INT);

    INSERT INTO AUDIT_LOG (EmployeeID, TableName, RecordID, Action, Detail)
    SELECT @actorID, N'ACCOUNT', i.AccountID, N'Insert',
           LEFT(N'Username ' + i.Username + N' | ' + i.Role + N' | '
                + CASE WHEN i.IsActive = 1 THEN N'Active' ELSE N'Locked' END, 500)
    FROM inserted i
    WHERE NOT EXISTS (SELECT 1 FROM deleted d WHERE d.AccountID = i.AccountID);

    INSERT INTO AUDIT_LOG (EmployeeID, TableName, RecordID, Action, Detail)
    SELECT @actorID, N'ACCOUNT', i.AccountID, N'Update',
           LEFT(
               CASE WHEN i.Username <> d.Username
                    THEN N'Username: ' + d.Username + N' -> ' + i.Username + N' | ' ELSE N'' END
             + CASE WHEN i.Role <> d.Role
                    THEN N'Role: ' + d.Role + N' -> ' + i.Role + N' | ' ELSE N'' END
             + CASE WHEN i.IsActive <> d.IsActive
                    THEN N'State: ' + CASE WHEN d.IsActive = 1 THEN N'Active' ELSE N'Locked' END
                         + N' -> ' + CASE WHEN i.IsActive = 1 THEN N'Active' ELSE N'Locked' END
                    ELSE N'' END, 500)
    FROM inserted i
    JOIN deleted d ON d.AccountID = i.AccountID
    WHERE i.Username <> d.Username
       OR i.Role <> d.Role
       OR i.IsActive <> d.IsActive;

    INSERT INTO AUDIT_LOG (EmployeeID, TableName, RecordID, Action, Detail)
    SELECT @actorID, N'ACCOUNT', d.AccountID, N'Delete', LEFT(N'Username ' + d.Username, 500)
    FROM deleted d
    WHERE NOT EXISTS (SELECT 1 FROM inserted i WHERE i.AccountID = d.AccountID);
END;
GO

/* ====================== ROLES ====================== */
-- Note: if the web app uses one shared login for the whole application, the real authorization lives at
-- the web layer via ACCOUNT.Role; the roles below are for demoing DB-level authorization or for the case
-- where each role has its own login.
CREATE ROLE role_Manager;
CREATE ROLE role_Sales;
CREATE ROLE role_Support;
GO

-- Manager: full data and execute permissions
GRANT SELECT, INSERT, UPDATE, DELETE, EXECUTE ON SCHEMA::dbo TO role_Manager;

-- Sales: manage customers and contracts; read contacts/care; write contacts
GRANT SELECT, INSERT, UPDATE ON CUSTOMER    TO role_Sales;
GRANT SELECT, INSERT, UPDATE ON CONTRACT      TO role_Sales;
GRANT SELECT, INSERT, UPDATE ON CONTRACT_DETAIL    TO role_Sales;
GRANT SELECT, INSERT         ON CONTACT       TO role_Sales;
GRANT SELECT ON CARE                      TO role_Sales;
GRANT SELECT ON PRODUCT_SERVICE                   TO role_Sales;
GRANT SELECT ON EMPLOYEE                     TO role_Sales;
GRANT SELECT ON DEPARTMENT                     TO role_Sales;
GRANT SELECT ON vw_ContractInfo            TO role_Sales;
GRANT SELECT ON vw_ContractDetail             TO role_Sales;
GRANT SELECT ON vw_CustomerRevenue          TO role_Sales;
GRANT SELECT ON vw_ExpiringContract           TO role_Sales;
GRANT SELECT ON vw_InteractionHistory             TO role_Sales;
GRANT EXECUTE ON sp_AddContract               TO role_Sales;
GRANT EXECUTE ON sp_SignContract                 TO role_Sales;
GRANT EXECUTE ON sp_RenewContract             TO role_Sales;
GRANT EXECUTE ON sp_CancelContract                TO role_Sales;
GRANT EXECUTE ON sp_SearchCustomer              TO role_Sales;
GRANT EXECUTE ON sp_SetCustomerStatus     TO role_Sales;
GRANT EXECUTE ON sp_MonthlyRevenue         TO role_Sales;
GRANT EXECUTE ON sp_DashboardSummary         TO role_Sales;
GRANT SELECT ON CARE_TYPE TO role_Sales;
GRANT SELECT ON SERVICE_TYPE TO role_Sales;
GRANT SELECT ON BANK TO role_Sales;
GRANT SELECT ON COMPANY_BANK_ACCOUNT TO role_Sales;
GRANT SELECT ON SERVICE_REQUEST TO role_Sales;
GRANT SELECT ON vw_ServiceRequestInfo TO role_Sales;
GRANT SELECT ON INVOICE TO role_Sales;
GRANT SELECT ON PAYMENT TO role_Sales;
GRANT SELECT ON vw_InvoiceInfo TO role_Sales;
GRANT EXECUTE ON sp_SendContract TO role_Sales;
GRANT EXECUTE ON sp_IssueInvoice TO role_Sales;
GRANT EXECUTE ON sp_AssignServiceRequest TO role_Sales;
GRANT EXECUTE ON sp_UpdateServiceRequestStatus TO role_Sales;

-- Support: write contacts, care, feedback; read-only customers and contracts
GRANT SELECT ON CUSTOMER                    TO role_Support;
GRANT SELECT ON CONTRACT                      TO role_Support;
GRANT SELECT ON CONTRACT_DETAIL                    TO role_Support;
GRANT SELECT ON PRODUCT_SERVICE                   TO role_Support;
GRANT SELECT ON EMPLOYEE                     TO role_Support;
GRANT SELECT ON DEPARTMENT                     TO role_Support;
GRANT SELECT, INSERT, UPDATE ON CONTACT       TO role_Support;
GRANT SELECT, INSERT, UPDATE ON CARE      TO role_Support;
GRANT SELECT, INSERT, UPDATE ON FEEDBACK      TO role_Support;
GRANT SELECT ON vw_ContractInfo            TO role_Support;
GRANT SELECT ON vw_ContractDetail             TO role_Support;
GRANT SELECT ON vw_OpenFeedback            TO role_Support;
GRANT SELECT ON vw_CareSchedule                TO role_Support;
GRANT SELECT ON vw_ExpiringContract           TO role_Support;
GRANT SELECT ON vw_InteractionHistory             TO role_Support;
GRANT EXECUTE ON sp_SearchCustomer              TO role_Support;
GRANT EXECUTE ON sp_AssignFeedback           TO role_Support;
GRANT EXECUTE ON sp_UpdateFeedbackStatus   TO role_Support;
GRANT EXECUTE ON sp_MonthlyCareStats   TO role_Support;
GRANT EXECUTE ON sp_DashboardSummary         TO role_Support;
GRANT SELECT ON CARE_TYPE TO role_Support;
GRANT SELECT ON SERVICE_TYPE TO role_Support;
GRANT SELECT ON BANK TO role_Support;
GRANT SELECT ON SERVICE_REQUEST TO role_Support;
GRANT SELECT ON vw_ServiceRequestInfo TO role_Support;
GRANT SELECT ON INVOICE TO role_Support;
GRANT SELECT ON PAYMENT TO role_Support;
GRANT SELECT ON vw_InvoiceInfo TO role_Support;
GRANT EXECUTE ON sp_AssignServiceRequest TO role_Support;
GRANT EXECUTE ON sp_UpdateServiceRequestStatus TO role_Support;
-- ACCOUNT and AUDIT_LOG are not granted to Sales / Support (Manager only)
GO

/* Example of creating a login/user and assigning a role (uncomment to run when demoing authorization):
CREATE LOGIN lg_sales WITH PASSWORD = 'Abc@12345', CHECK_POLICY = OFF;
CREATE USER  us_sales FOR LOGIN lg_sales;
ALTER ROLE role_Sales ADD MEMBER us_sales;
*/

/* ====================== QUICK TEST (run after loading 03_SampleData.sql) ======================
EXEC sp_set_session_context N'EmployeeID', 2;      -- pretend "mary" is logged in (so the audit log records the right person)

-- Add a new contract for customer 9 through the procedure
DECLARE @id INT;
DECLARE @endDate DATE = DATEADD(YEAR, 1, GETDATE());
EXEC sp_AddContract @CustomerID = 9, @EmployeeID = 2, @EndDate = @endDate,
     @Note = N'Test', @DetailJson = N'[{"ProductID":1,"Quantity":2},{"ProductID":4,"Quantity":1}]',
     @ContractID = @id OUTPUT;
SELECT * FROM CONTRACT WHERE ContractID = @id;      -- TotalValue = 13,000,000 computed by the trigger
SELECT * FROM CUSTOMER WHERE CustomerID = 9;      -- 12m + 13m = 25m -> Tier automatically becomes "Silver"
SELECT * FROM AUDIT_LOG;                        -- there is an "Insert" row for CONTRACT with EmployeeID = 2

EXEC sp_DashboardSummary;
SELECT * FROM vw_ExpiringContract;
SELECT * FROM vw_OpenFeedback ORDER BY Priority, DueDate;
SELECT * FROM vw_CareSchedule ORDER BY NextAppointmentDate;
SELECT * FROM vw_CustomerRevenue ORDER BY TotalValue DESC;
SELECT * FROM vw_InteractionHistory WHERE CustomerID = 1 ORDER BY LogTime DESC;
DECLARE @year INT = YEAR(GETDATE());
EXEC sp_MonthlyRevenue @Year = @year;
EXEC sp_SearchCustomer @Keyword = N'Company';
EXEC sp_AssignFeedback @FeedbackID = 9, @EmployeeID = 3;  -- feedback without an assignee -> "InProgress"
EXEC sp_UpdateFeedbackStatus @FeedbackID = 9, @Status = N'Resolved';   -- ResolvedDate filled automatically
DELETE FROM CUSTOMER WHERE CustomerID = 1;         -- must raise error 50005 because it still has contracts
===================================================================== */
