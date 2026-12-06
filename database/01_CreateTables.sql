/* =====================================================================
   CUSTOMER CARE MANAGEMENT SYSTEM  -  VERSION 2
   File 1/5: Create database + tables + indexes
   RUN ORDER: 01_CreateTables -> 02_Function_View_Proc_Trigger -> 03_SampleData -> 04_CreateAppUser -> 05_AddressData
   (logic is created before data so that loading the sample data fires the triggers that
    compute TotalValue and Tier)
   Safe to run repeatedly (drops the old database first).
   Note: save this file as UTF-8 with BOM; if you use sqlcmd add -f 65001.
   ===================================================================== */
USE master;
GO
IF DB_ID(N'CustomerCareDB') IS NOT NULL
BEGIN
    ALTER DATABASE CustomerCareDB SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE CustomerCareDB;
END
GO
CREATE DATABASE CustomerCareDB;
GO
USE CustomerCareDB;
GO

-- 1. DEPARTMENT
CREATE TABLE DEPARTMENT (
    DepartmentID   INT IDENTITY(1,1) PRIMARY KEY,
    DepartmentName  NVARCHAR(100) NOT NULL UNIQUE
);
GO

-- 2. EMPLOYEE
CREATE TABLE EMPLOYEE (
    EmployeeID        INT IDENTITY(1,1) PRIMARY KEY,
    FullName     NVARCHAR(100) NOT NULL,
    Email     NVARCHAR(100) NOT NULL UNIQUE,
    Phone        NVARCHAR(15) NOT NULL UNIQUE,
    Gender    NVARCHAR(10) NOT NULL,
    Position      NVARCHAR(50) NOT NULL,
    DepartmentID  INT NOT NULL,
    CONSTRAINT FK_Employee_Department FOREIGN KEY (DepartmentID) REFERENCES DEPARTMENT(DepartmentID),
    CONSTRAINT CHK_Employee_Gender CHECK (Gender IN (N'Male', N'Female', N'Other')),
    CONSTRAINT CHK_Employee_Position   CHECK (Position IN (N'Manager', N'Staff')),
    CONSTRAINT CHK_Employee_Email    CHECK (Email LIKE N'_%@_%._%'),
    CONSTRAINT CHK_Employee_Phone CHECK (Phone NOT LIKE N'%[^0-9]%' AND LEN(Phone) BETWEEN 9 AND 11)
);
GO

-- 3. ACCOUNT (web login; each employee has at most one account)
CREATE TABLE ACCOUNT (
    AccountID          INT IDENTITY(1,1) PRIMARY KEY,
    Username   NVARCHAR(50) NOT NULL UNIQUE,
    PasswordHash   VARCHAR(255) NOT NULL,       -- only the hash is stored (bcrypt/Identity ~60-100 chars), never the raw password
    Role        NVARCHAR(30) NOT NULL,       -- Manager | Sales | Support
    EmployeeID          INT NOT NULL UNIQUE,
    IsActive      BIT NOT NULL DEFAULT 1,
    CONSTRAINT FK_Account_Employee FOREIGN KEY (EmployeeID) REFERENCES EMPLOYEE(EmployeeID),
    CONSTRAINT CHK_Account_Role CHECK (Role IN (N'Manager', N'Sales', N'Support'))
);
GO

-- 4-5. PROVINCE / WARD (Vietnamese administrative catalogue, two levels since the 2025 reform).
-- DATA is loaded by 05_AddressData.sql, which is generated from database/address/vn-provinces.json.
CREATE TABLE PROVINCE (
    ProvinceCode  INT NOT NULL PRIMARY KEY,          -- official code from provinces.open-api.vn
    ProvinceName  NVARCHAR(100) NOT NULL,
    DivisionType  NVARCHAR(50) NOT NULL,             -- tỉnh | thành phố trung ương
    IsActive      BIT NOT NULL DEFAULT 1             -- 0 = no longer in the source, kept for old addresses
);
GO

CREATE TABLE WARD (
    WardCode      INT NOT NULL PRIMARY KEY,          -- official code from provinces.open-api.vn
    ProvinceCode  INT NOT NULL,
    WardName      NVARCHAR(100) NOT NULL,
    DivisionType  NVARCHAR(50) NOT NULL,             -- phường | xã | đặc khu
    IsActive      BIT NOT NULL DEFAULT 1,
    CONSTRAINT FK_Ward_Province FOREIGN KEY (ProvinceCode) REFERENCES PROVINCE(ProvinceCode)
);
GO
CREATE INDEX IX_Ward_Province ON WARD(ProvinceCode);
GO

-- 6. CUSTOMER
CREATE TABLE CUSTOMER (
    CustomerID          INT IDENTITY(1,1) PRIMARY KEY,
    CustomerName       NVARCHAR(100) NOT NULL,          -- personal name or company name
    CustomerType        NVARCHAR(20)  NOT NULL DEFAULT N'Individual',
    Email       NVARCHAR(100),                   -- conditional unique, see index UX_Customer_Email below
    Phone          NVARCHAR(15),
    Gender      NVARCHAR(10),
    DateOfBirth      DATE,
    Address        NVARCHAR(255),                  -- street detail ("số nhà, tên đường"); old rows keep the full 3-level text
    ProvinceCode  INT NULL,                         -- structured address (optional); NULL on legacy rows
    WardCode      INT NULL,
    Source       NVARCHAR(50),                    -- Website | Referral | Event | Facebook | Phone
    CreatedDate       DATE NOT NULL DEFAULT GETDATE(),
    Tier        NVARCHAR(50) NOT NULL DEFAULT N'Standard',   -- set by trigger, DO NOT edit manually
    OwnerEmployeeID  INT NULL,                        -- owning employee (powers the "my customers" screen)
    IsActive      BIT NOT NULL DEFAULT 1,          -- soft delete: 0 = no longer cared for
    CONSTRAINT FK_Customer_Owner FOREIGN KEY (OwnerEmployeeID) REFERENCES EMPLOYEE(EmployeeID),
    CONSTRAINT FK_Customer_Province FOREIGN KEY (ProvinceCode) REFERENCES PROVINCE(ProvinceCode),
    CONSTRAINT FK_Customer_Ward FOREIGN KEY (WardCode) REFERENCES WARD(WardCode),
    CONSTRAINT CHK_Customer_Type   CHECK (CustomerType IN (N'Individual', N'Business')),
    CONSTRAINT CHK_Customer_Gender CHECK (Gender IN (N'Male', N'Female', N'Other')),
    CONSTRAINT CHK_Customer_Tier   CHECK (Tier IN (N'Standard', N'Silver', N'Gold', N'Diamond')),
    CONSTRAINT CHK_Customer_Phone     CHECK (Phone IS NULL OR (Phone NOT LIKE N'%[^0-9]%' AND LEN(Phone) BETWEEN 9 AND 11)),
    CONSTRAINT CHK_Customer_Email    CHECK (Email IS NULL OR Email LIKE N'_%@_%._%'),
    CONSTRAINT CHK_Customer_DateOfBirth CHECK (DateOfBirth IS NULL OR DateOfBirth < CreatedDate),
    CONSTRAINT CHK_Customer_Contact  CHECK (Email IS NOT NULL OR Phone IS NOT NULL),   -- must have at least one contact method
    CONSTRAINT CHK_Customer_Business CHECK (CustomerType = N'Individual' OR (Gender IS NULL AND DateOfBirth IS NULL))  -- businesses have no gender/date of birth
);
GO

-- 6b. CUSTOMER PORTAL ACCOUNT (self-registration, approved by a Manager; never part of ACCOUNT)
CREATE TABLE CUSTOMER_ACCOUNT (
    CustomerAccountID     INT IDENTITY(1,1) PRIMARY KEY,
    CustomerID            INT NOT NULL UNIQUE,          -- one portal account per customer
    Username              NVARCHAR(50) NOT NULL UNIQUE,
    PasswordHash          VARCHAR(255) NOT NULL,        -- PasswordHasher, never plain text
    Email                 NVARCHAR(100) NOT NULL UNIQUE, -- blocks a second registration with the same email
    IsApproved            BIT NOT NULL DEFAULT 0,
    IsActive              BIT NOT NULL DEFAULT 1,
    CreatedDate           DATETIME NOT NULL DEFAULT SYSDATETIME(),
    ApprovedByEmployeeID  INT NULL,
    ApprovedDate          DATETIME NULL,
    RejectReason          NVARCHAR(300) NULL,
    LastLoginTime         DATETIME NULL,
    CONSTRAINT FK_CustomerAccount_Customer FOREIGN KEY (CustomerID) REFERENCES CUSTOMER(CustomerID),
    CONSTRAINT FK_CustomerAccount_Employee FOREIGN KEY (ApprovedByEmployeeID) REFERENCES EMPLOYEE(EmployeeID),
    CONSTRAINT CHK_CustomerAccount_Email CHECK (Email LIKE N'_%@_%._%')
);
GO
CREATE TABLE PRODUCT_SERVICE (
    ProductID      INT IDENTITY(1,1) PRIMARY KEY,
    ProductName     NVARCHAR(150) NOT NULL UNIQUE,
    ProductType    NVARCHAR(50)  NOT NULL,
    UnitPrice  DECIMAL(18,2) NOT NULL DEFAULT 0,     -- list price BEFORE tax
    TaxRate    DECIMAL(5,2)  NOT NULL DEFAULT 10,    -- VAT percentage, snapshot into CONTRACT_DETAIL
    Description      NVARCHAR(500),
    CONSTRAINT CHK_Product_Type   CHECK (ProductType IN (N'Product', N'Service')),
    CONSTRAINT CHK_Product_UnitPrice CHECK (UnitPrice >= 0),
    CONSTRAINT CHK_Product_TaxRate CHECK (TaxRate BETWEEN 0 AND 100)
);
GO

-- 7b. CUSTOMER CARE TYPE (the company configures its own care types; no more hard-coded CHECK)
CREATE TABLE CARE_TYPE (
    CareTypeID     INT IDENTITY(1,1) PRIMARY KEY,
    TypeName       NVARCHAR(80) NOT NULL UNIQUE,     -- CARE.CareType stores this name (snapshot)
    RequiresSurvey BIT NOT NULL DEFAULT 0,           -- only these types may carry SatisfactionScore
    IsActive       BIT NOT NULL DEFAULT 1,
    SortOrder      INT NOT NULL DEFAULT 0
);
GO

-- 7c. SERVICE REQUEST TYPE (what the company offers for customers to request)
CREATE TABLE SERVICE_TYPE (
    ServiceTypeID  INT IDENTITY(1,1) PRIMARY KEY,
    TypeName       NVARCHAR(100) NOT NULL UNIQUE,
    Description    NVARCHAR(300),
    IsActive       BIT NOT NULL DEFAULT 1,
    SortOrder      INT NOT NULL DEFAULT 0
);
GO

-- 8. CONTRACT
CREATE TABLE CONTRACT (
    ContractID         INT IDENTITY(1,1) PRIMARY KEY,
    CustomerID         INT NOT NULL,
    EmployeeID         INT NOT NULL,
    SignDate       DATE NOT NULL DEFAULT GETDATE(),       -- becomes the completion date once Active
    EndDate   DATE NOT NULL,
    SubTotal   DECIMAL(18,2) NOT NULL DEFAULT 0,           -- auto: SUM(Quantity*UnitPrice), before tax
    TaxAmount  DECIMAL(18,2) NOT NULL DEFAULT 0,           -- auto: SUM(ROUND(line*TaxRate/100, 0))
    TotalValue       DECIMAL(18,2) NOT NULL DEFAULT 0,     -- auto: SubTotal + TaxAmount
    Status  NVARCHAR(30) NOT NULL DEFAULT N'Draft',
    SentDate       DATE NULL,                              -- sent to the customer
    RespondedDate  DATE NULL,                              -- customer accepted / rejected
    RejectReason   NVARCHAR(500) NULL,                     -- why the customer rejected
    CompletedDate  DATE NULL,                              -- payment confirmed, contract Active
    Note       NVARCHAR(500),
    CONSTRAINT FK_Contract_Customer FOREIGN KEY (CustomerID) REFERENCES CUSTOMER(CustomerID),
    CONSTRAINT FK_Contract_Employee  FOREIGN KEY (EmployeeID) REFERENCES EMPLOYEE(EmployeeID),
    CONSTRAINT CHK_Contract_Status CHECK (Status IN (N'Draft', N'Sent', N'Rejected', N'AwaitingPayment',
                                                     N'PaymentSubmitted', N'Active', N'Expired', N'Cancelled')),
    CONSTRAINT CHK_Contract_SubTotal    CHECK (SubTotal >= 0),
    CONSTRAINT CHK_Contract_TaxAmount   CHECK (TaxAmount >= 0),
    CONSTRAINT CHK_Contract_TotalValue    CHECK (TotalValue = SubTotal + TaxAmount),
    CONSTRAINT CHK_Contract_Dates      CHECK (EndDate >= SignDate),
    CONSTRAINT CHK_Contract_RejectReason CHECK (RejectReason IS NULL OR Status = N'Rejected')
);
GO

-- 8b. CONTRACT WORKFLOW EVENTS (timeline shown on the contract page; written by the procedures)
CREATE TABLE CONTRACT_EVENT (
    EventID       BIGINT IDENTITY(1,1) PRIMARY KEY,
    ContractID    INT NOT NULL,
    EventTime     DATETIME2(0) NOT NULL DEFAULT SYSDATETIME(),
    EventType     NVARCHAR(30) NOT NULL,   -- Created | Sent | Accepted | Rejected | InvoiceIssued | PaymentSubmitted | PaymentConfirmed | PaymentRejected | Cancelled | Renewed | Expired
    ActorType     NVARCHAR(10) NOT NULL,   -- Employee | Customer | System
    ActorEmployeeID INT NULL,
    ActorCustomerID INT NULL,
    Detail        NVARCHAR(500),
    CONSTRAINT FK_ContractEvent_Contract FOREIGN KEY (ContractID) REFERENCES CONTRACT(ContractID) ON DELETE CASCADE,
    CONSTRAINT FK_ContractEvent_Employee FOREIGN KEY (ActorEmployeeID) REFERENCES EMPLOYEE(EmployeeID),
    CONSTRAINT FK_ContractEvent_Customer FOREIGN KEY (ActorCustomerID) REFERENCES CUSTOMER(CustomerID),
    CONSTRAINT CHK_ContractEvent_ActorType CHECK (ActorType IN (N'Employee', N'Customer', N'System'))
);
GO

-- 9. CONTRACT DETAIL
CREATE TABLE CONTRACT_DETAIL (
    ContractID      INT NOT NULL,
    ProductID      INT NOT NULL,
    Quantity   INT NOT NULL DEFAULT 1,
    UnitPrice  DECIMAL(18,2) NOT NULL,          -- price at signing time, BEFORE tax
    TaxRate    DECIMAL(5,2) NOT NULL DEFAULT 10, -- VAT snapshot at signing time
    CONSTRAINT PK_ContractDetail PRIMARY KEY (ContractID, ProductID),
    CONSTRAINT FK_ContractDetail_Contract FOREIGN KEY (ContractID) REFERENCES CONTRACT(ContractID) ON DELETE CASCADE,
    CONSTRAINT FK_ContractDetail_Product FOREIGN KEY (ProductID) REFERENCES PRODUCT_SERVICE(ProductID),
    CONSTRAINT CHK_ContractDetail_Quantity CHECK (Quantity > 0),
    CONSTRAINT CHK_ContractDetail_UnitPrice  CHECK (UnitPrice >= 0),
    CONSTRAINT CHK_ContractDetail_TaxRate CHECK (TaxRate BETWEEN 0 AND 100)
);
GO

-- 9b. BANK (NAPAS BIN catalogue, seeded in 03; no external API at run time)
CREATE TABLE BANK (
    BankBin     CHAR(6) NOT NULL PRIMARY KEY,     -- NAPAS 247 BIN used by VietQR
    BankName    NVARCHAR(100) NOT NULL,
    ShortName   NVARCHAR(30)  NOT NULL,
    IsActive    BIT NOT NULL DEFAULT 1
);
GO

-- 9c. COMPANY BANK ACCOUNT used to build the payment QR (Manager only)
CREATE TABLE COMPANY_BANK_ACCOUNT (
    AccountID      INT IDENTITY(1,1) PRIMARY KEY,
    BankBin        CHAR(6) NOT NULL,
    AccountNumber  NVARCHAR(30) NOT NULL,
    AccountHolder  NVARCHAR(100) NOT NULL,
    IsDefault      BIT NOT NULL DEFAULT 0,
    IsActive       BIT NOT NULL DEFAULT 1,
    CONSTRAINT FK_CompanyBankAccount_Bank FOREIGN KEY (BankBin) REFERENCES BANK(BankBin),
    CONSTRAINT UQ_CompanyBankAccount UNIQUE (BankBin, AccountNumber),
    CONSTRAINT CHK_CompanyBankAccount_Number CHECK (AccountNumber NOT LIKE N'%[^0-9]%' AND LEN(AccountNumber) BETWEEN 6 AND 20)
);
GO
CREATE UNIQUE INDEX UX_CompanyBankAccount_Default ON COMPANY_BANK_ACCOUNT(IsDefault) WHERE IsDefault = 1;
GO

-- 9d. INVOICE (one open invoice per contract; the totals are copied from the contract)
CREATE TABLE INVOICE (
    InvoiceID          INT IDENTITY(1,1) PRIMARY KEY,
    InvoiceNo          NVARCHAR(30) NOT NULL UNIQUE,
    ContractID         INT NOT NULL,
    IssuedDate         DATE NOT NULL DEFAULT GETDATE(),
    DueDate            DATE NOT NULL,
    SubTotal           DECIMAL(18,2) NOT NULL,
    TaxAmount          DECIMAL(18,2) NOT NULL,
    TotalAmount        DECIMAL(18,2) NOT NULL,
    Status             NVARCHAR(20) NOT NULL DEFAULT N'Issued',
    Note               NVARCHAR(500),
    IssuedByEmployeeID INT NULL,
    CONSTRAINT FK_Invoice_Contract FOREIGN KEY (ContractID) REFERENCES CONTRACT(ContractID),
    CONSTRAINT FK_Invoice_Employee FOREIGN KEY (IssuedByEmployeeID) REFERENCES EMPLOYEE(EmployeeID),
    CONSTRAINT CHK_Invoice_Status CHECK (Status IN (N'Issued', N'Paid', N'Void')),
    CONSTRAINT CHK_Invoice_Total CHECK (TotalAmount = SubTotal + TaxAmount),
    CONSTRAINT CHK_Invoice_Dates CHECK (DueDate >= IssuedDate)
);
GO
CREATE UNIQUE INDEX UX_Invoice_OpenContract ON INVOICE(ContractID) WHERE Status = N'Issued';
GO

-- 9e. PAYMENT (proof uploaded by the customer, confirmed manually by a Manager - no bank API)
CREATE TABLE PAYMENT (
    PaymentID             INT IDENTITY(1,1) PRIMARY KEY,
    InvoiceID             INT NOT NULL,
    Amount                DECIMAL(18,2) NOT NULL,
    Method                NVARCHAR(20) NOT NULL DEFAULT N'BankTransfer',
    Reference             NVARCHAR(100) NULL,               -- bank transaction reference typed by the customer
    ProofFilePath         NVARCHAR(300) NULL,               -- generated file name, stored outside wwwroot
    ProofFileName         NVARCHAR(200) NULL,               -- original name, display only
    SubmittedTime         DATETIME NOT NULL DEFAULT SYSDATETIME(),
    Status                NVARCHAR(20) NOT NULL DEFAULT N'Submitted',
    ConfirmedByEmployeeID INT NULL,
    ConfirmedTime         DATETIME NULL,
    RejectReason          NVARCHAR(300) NULL,
    CONSTRAINT FK_Payment_Invoice FOREIGN KEY (InvoiceID) REFERENCES INVOICE(InvoiceID),
    CONSTRAINT FK_Payment_Employee FOREIGN KEY (ConfirmedByEmployeeID) REFERENCES EMPLOYEE(EmployeeID),
    CONSTRAINT CHK_Payment_Amount CHECK (Amount > 0),
    CONSTRAINT CHK_Payment_Method CHECK (Method IN (N'BankTransfer', N'Cash')),
    CONSTRAINT CHK_Payment_Status CHECK (Status IN (N'Submitted', N'Confirmed', N'Rejected'))
);
GO

-- 10. CONTACT HISTORY
CREATE TABLE CONTACT (
    ContactID        INT IDENTITY(1,1) PRIMARY KEY,
    CustomerID        INT NOT NULL,
    EmployeeID        INT NOT NULL,
    ContactTime  DATETIME NOT NULL DEFAULT GETDATE(),
    Channel    NVARCHAR(50) NOT NULL,
    Content   NVARCHAR(1000),
    Result    NVARCHAR(200),
    CONSTRAINT FK_Contact_Customer FOREIGN KEY (CustomerID) REFERENCES CUSTOMER(CustomerID),
    CONSTRAINT FK_Contact_Employee  FOREIGN KEY (EmployeeID) REFERENCES EMPLOYEE(EmployeeID),
    CONSTRAINT CHK_Contact_Channel CHECK (Channel IN (N'Phone', N'Email', N'Zalo', N'InPerson', N'Other'))
);
GO

-- 11. CUSTOMER CARE
CREATE TABLE CARE (
    CareID         INT IDENTITY(1,1) PRIMARY KEY,
    CustomerID         INT NOT NULL,
    EmployeeID         INT NOT NULL,
    CareDate       DATE NOT NULL DEFAULT GETDATE(),
    CareType       NVARCHAR(80) NOT NULL,
    Content    NVARCHAR(1000),
    Result     NVARCHAR(200),
    SatisfactionScore  TINYINT NULL,                 -- 1-5, only for the "Survey" type
    NextAppointmentDate  DATE,
    CONSTRAINT FK_Care_Customer FOREIGN KEY (CustomerID) REFERENCES CUSTOMER(CustomerID),
    CONSTRAINT FK_Care_Employee  FOREIGN KEY (EmployeeID) REFERENCES EMPLOYEE(EmployeeID),
    CONSTRAINT FK_Care_Type FOREIGN KEY (CareType) REFERENCES CARE_TYPE(TypeName) ON UPDATE CASCADE,
    CONSTRAINT CHK_Care_SatisfactionScore  CHECK (SatisfactionScore IS NULL OR SatisfactionScore BETWEEN 1 AND 5),
    CONSTRAINT CHK_Care_NextAppointment   CHECK (NextAppointmentDate IS NULL OR NextAppointmentDate >= CareDate)
);
GO

-- 12. CUSTOMER SERVICE REQUEST (portal: customer asks the company for a configured service type)
CREATE TABLE SERVICE_REQUEST (
    RequestID           INT IDENTITY(1,1) PRIMARY KEY,
    CustomerID          INT NOT NULL,
    ServiceTypeID       INT NOT NULL,
    ContractID          INT NULL,
    Title               NVARCHAR(200) NOT NULL,
    Content             NVARCHAR(2000),
    Priority            TINYINT NOT NULL DEFAULT 2,          -- 1 High | 2 Medium | 3 Low
    Status              NVARCHAR(20) NOT NULL DEFAULT N'New',
    CreatedTime         DATETIME NOT NULL DEFAULT SYSDATETIME(),
    AssignedEmployeeID  INT NULL,
    CompletedDate       DATE NULL,
    Response            NVARCHAR(1000) NULL,
    CONSTRAINT FK_ServiceRequest_Customer FOREIGN KEY (CustomerID) REFERENCES CUSTOMER(CustomerID),
    CONSTRAINT FK_ServiceRequest_Type FOREIGN KEY (ServiceTypeID) REFERENCES SERVICE_TYPE(ServiceTypeID),
    CONSTRAINT FK_ServiceRequest_Contract FOREIGN KEY (ContractID) REFERENCES CONTRACT(ContractID),
    CONSTRAINT FK_ServiceRequest_Employee FOREIGN KEY (AssignedEmployeeID) REFERENCES EMPLOYEE(EmployeeID),
    CONSTRAINT CHK_ServiceRequest_Status CHECK (Status IN (N'New', N'InProgress', N'Completed', N'Cancelled')),
    CONSTRAINT CHK_ServiceRequest_Priority CHECK (Priority IN (1, 2, 3)),
    CONSTRAINT CHK_ServiceRequest_Completed CHECK (CompletedDate IS NULL OR Status IN (N'Completed', N'Cancelled'))
);
GO

-- 13. FEEDBACK / COMPLAINTS
CREATE TABLE FEEDBACK (
    FeedbackID         INT IDENTITY(1,1) PRIMARY KEY,
    CustomerID         INT NOT NULL,
    EmployeeID         INT NULL,                     -- NULL = not assigned yet
    ServiceRequestID   INT NULL,                     -- set when the feedback is about a service request
    CreatedTime   DATETIME NOT NULL DEFAULT GETDATE(),
    FeedbackType       NVARCHAR(50) NOT NULL,
    Content    NVARCHAR(2000),
    Priority  TINYINT NOT NULL DEFAULT 2,   -- 1: High | 2: Medium | 3: Low
    FeedbackStatus  NVARCHAR(50) NOT NULL DEFAULT N'New',
    DueDate      DATE NULL,
    ResolvedDate     DATE NULL,                    -- trigger fills this when "Resolved"/"Closed"
    Note       NVARCHAR(500),
    CONSTRAINT FK_Feedback_Customer FOREIGN KEY (CustomerID) REFERENCES CUSTOMER(CustomerID),
    CONSTRAINT FK_Feedback_Employee  FOREIGN KEY (EmployeeID) REFERENCES EMPLOYEE(EmployeeID),
    CONSTRAINT FK_Feedback_ServiceRequest FOREIGN KEY (ServiceRequestID) REFERENCES SERVICE_REQUEST(RequestID),
    CONSTRAINT CHK_Feedback_Type      CHECK (FeedbackType IN (N'Complaint', N'Suggestion', N'GeneralFeedback', N'Compliment')),
    CONSTRAINT CHK_Feedback_Priority    CHECK (Priority IN (1, 2, 3)),
    CONSTRAINT CHK_Feedback_Status CHECK (FeedbackStatus IN (N'New', N'InProgress', N'Resolved', N'Closed')),
    CONSTRAINT CHK_Feedback_DueDate   CHECK (DueDate IS NULL OR DueDate >= CAST(CreatedTime AS DATE)),
    CONSTRAINT CHK_Feedback_ResolvedDate  CHECK (ResolvedDate IS NULL OR ResolvedDate >= CAST(CreatedTime AS DATE)),
    -- Moved from a trigger to a CHECK: only "New" may be left without an assignee
    CONSTRAINT CHK_Feedback_Assignee CHECK (FeedbackStatus = N'New' OR EmployeeID IS NOT NULL)
);
GO

-- 13. SYSTEM AUDIT LOG (who did what, when). The web app calls:
--     EXEC sp_set_session_context N'EmployeeID', <logged-in EmployeeID>;   -- right after opening the connection
CREATE TABLE AUDIT_LOG (
    LogID       BIGINT IDENTITY(1,1) PRIMARY KEY,
    LogTime   DATETIME2(0) NOT NULL DEFAULT SYSDATETIME(),
    EmployeeID       INT NULL,                       -- NULL = the acting user could not be determined
    TableName     NVARCHAR(50) NOT NULL,
    RecordID  INT NOT NULL,
    Action   NVARCHAR(30) NOT NULL,          -- Insert | StatusChange | Delete | Assign
    Detail    NVARCHAR(500) NULL,
    CONSTRAINT FK_AuditLog_Employee FOREIGN KEY (EmployeeID) REFERENCES EMPLOYEE(EmployeeID)
);
GO

-- 14. APPLICATION SETTINGS. One row per key and scope:
--       EmployeeID IS NULL  -> the system-wide default, changed by a Manager
--       EmployeeID = <id>   -> that employee's own choice, which wins over the default
--     The value a user really gets is read from vw_EffectiveSettings (file 02).
CREATE TABLE SETTINGS (
    SettingID      INT IDENTITY(1,1) PRIMARY KEY,
    EmployeeID     INT NULL,
    SettingKey     NVARCHAR(50)  NOT NULL,
    SettingValue   NVARCHAR(100) NOT NULL,
    DataType       VARCHAR(20)   NOT NULL,
    Category       VARCHAR(30)   NOT NULL,
    Description    NVARCHAR(300) NULL,
    UpdatedDate    DATETIME      NOT NULL DEFAULT SYSDATETIME(),
    CONSTRAINT FK_Settings_Employee FOREIGN KEY (EmployeeID) REFERENCES EMPLOYEE(EmployeeID),
    -- One default per key (SQL Server treats NULL as a value in a UNIQUE constraint) and
    -- one personal row per employee and key - the rule is enforced by the engine, not by the app
    CONSTRAINT UQ_Settings_Scope     UNIQUE (EmployeeID, SettingKey),
    CONSTRAINT CHK_Settings_Key      CHECK (SettingKey IN (N'Language', N'Theme', N'PageSize')),
    CONSTRAINT CHK_Settings_DataType CHECK (DataType IN ('String', 'Int', 'Bool')),
    CONSTRAINT CHK_Settings_Category CHECK (Category IN ('Localization', 'Appearance', 'General')),
    -- The value AND its declared type must be legal for its key, so not even sqlcmd can store garbage
    -- here. Adding a key in a later module means extending this CHECK as well.
    --   Language / Theme : a fixed word list
    --   PageSize         : a whole number 1..100 - the lists page by it, and 0 or 10000 is nonsense
    CONSTRAINT CHK_Settings_Value    CHECK (
             (SettingKey = N'Language' AND DataType = 'String' AND SettingValue IN (N'vi', N'en'))
          OR (SettingKey = N'Theme'    AND DataType = 'String' AND SettingValue IN (N'light', N'dark'))
          OR (SettingKey = N'PageSize' AND DataType = 'Int'
                                       AND SettingValue NOT LIKE N'%[^0-9]%'
                                       AND TRY_CAST(SettingValue AS INT) BETWEEN 1 AND 100))
);
GO

-- Conditional UNIQUE: many customers without email are fine (a plain UNIQUE allows only one NULL row)
CREATE UNIQUE INDEX UX_Customer_Email ON CUSTOMER(Email) WHERE Email IS NOT NULL;
-- Each department has at most one manager
CREATE UNIQUE INDEX UX_Employee_DepartmentManager ON EMPLOYEE(DepartmentID) WHERE Position = N'Manager';

-- Indexes for foreign keys / frequently filtered or sorted columns
CREATE INDEX IDX_Employee_DepartmentID  ON EMPLOYEE(DepartmentID);
CREATE INDEX IDX_Customer_Owner ON CUSTOMER(OwnerEmployeeID);
CREATE INDEX IDX_ContractDetail_ProductID            ON CONTRACT_DETAIL(ProductID);
CREATE INDEX IDX_Contract_EmployeeID         ON CONTRACT(EmployeeID);
CREATE INDEX IDX_Contract_CustomerID_Status ON CONTRACT(CustomerID, Status) INCLUDE (TotalValue);   -- for fn_CustomerContractTotal
CREATE INDEX IDX_Contract_Status_EndDate ON CONTRACT(Status, EndDate);            -- for the expiring-contract view
CREATE INDEX IDX_Contract_SignDate       ON CONTRACT(SignDate);                                  -- for revenue reports
CREATE INDEX IDX_Contact_EmployeeID          ON CONTACT(EmployeeID);
CREATE INDEX IDX_Contact_CustomerID_ContactTime ON CONTACT(CustomerID, ContactTime);
CREATE INDEX IDX_Care_EmployeeID         ON CARE(EmployeeID);
CREATE INDEX IDX_Care_CustomerID_CareDate  ON CARE(CustomerID, CareDate);                           -- for vw_CareSchedule
CREATE INDEX IDX_Care_NextAppointmentDate  ON CARE(NextAppointmentDate);
CREATE INDEX IDX_Feedback_EmployeeID         ON FEEDBACK(EmployeeID);
CREATE INDEX IDX_Feedback_CustomerID         ON FEEDBACK(CustomerID);
CREATE INDEX IDX_Feedback_Status    ON FEEDBACK(FeedbackStatus);
CREATE INDEX IDX_Feedback_ServiceRequest ON FEEDBACK(ServiceRequestID);
CREATE INDEX IDX_ServiceRequest_Customer ON SERVICE_REQUEST(CustomerID, CreatedTime DESC);
CREATE INDEX IDX_ServiceRequest_Status ON SERVICE_REQUEST(Status);
CREATE INDEX IDX_ServiceRequest_Employee ON SERVICE_REQUEST(AssignedEmployeeID);
CREATE INDEX IDX_ContractEvent_Contract ON CONTRACT_EVENT(ContractID, EventTime);
CREATE INDEX IDX_Invoice_Contract ON INVOICE(ContractID);
CREATE INDEX IDX_Payment_Invoice ON PAYMENT(InvoiceID);
CREATE INDEX IDX_AuditLog_Table_Record     ON AUDIT_LOG(TableName, RecordID);
CREATE INDEX IDX_AuditLog_LogTime          ON AUDIT_LOG(LogTime DESC);   -- the audit screen reads newest first
GO
