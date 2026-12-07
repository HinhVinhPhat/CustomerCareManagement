# CustomerCareDB schema reference (v2)

Contents: Tables | Relationships | Views | Stored procedures | Functions | Triggers | Error codes | SQL roles

Source: `database/01` to `database/06`. If the SQL files disagree with this document, the SQL
files win, and fix this document. Current counts: **26 tables, 12 views, 28 stored procedures,
4 functions, 11 triggers** - the 14 core tables (chapters 3-4 of the report) plus 9 extension
tables for the customer portal, service requests and invoicing/payment, and 3 tables for the
portal chat (file 06).

Sample data (file 03) carries **Vietnamese** business values - names, addresses, notes, product
names, feedback text. Coded values (statuses, roles, tiers, types, channels) stay English; see the
`ccm-language` skill for how they are shown on screen.

## Tables

**DEPARTMENT** (DepartmentID PK, DepartmentName unique)

**EMPLOYEE** (EmployeeID PK, FullName, Email unique, Phone unique, Gender, Position, DepartmentID FK; all not null)
- Position has only 2 values; unique index: each department has at most 1 "Manager".
- Email looks like `x@y.z`; phone is digits only, 9-11 long.

**ACCOUNT** (AccountID PK, Username unique, PasswordHash varchar(255), Role, EmployeeID unique FK, IsActive bit default 1)
- Each employee has at most 1 account.

**PROVINCE** (ProvinceCode PK, ProvinceName, DivisionType, IsActive bit default 1)
- Vietnamese province/city catalogue (`tỉnh` / `thành phố trung ương`), codes from
  provinces.open-api.vn API v2. The app only reads it; `IsActive = 0` means the source no longer
  lists the row but old addresses may still point at it.

**WARD** (WardCode PK, ProvinceCode FK PROVINCE, WardName, DivisionType, IsActive bit default 1)
- Second level of the current two-level structure (`phường` / `xã` / `đặc khu`).
- `IX_Ward_Province` serves the province -> ward dropdown.

**CUSTOMER** (CustomerID PK, CustomerName, CustomerType, Email null, Phone null, Gender null, DateOfBirth null, Address null, ProvinceCode null FK PROVINCE, WardCode null FK WARD, Source null, CreatedDate default today, Tier default Standard, OwnerEmployeeID null FK EMPLOYEE, IsActive bit default 1)
- `IsActive = 0` means no longer cared for (soft delete).
- Email is unique when not NULL (many customers without email are fine). Must have an email or a phone number.
- `DateOfBirth < CreatedDate`. A business has no Gender/DateOfBirth.
- Source is free text; sample values: Website, Giới thiệu, Sự kiện, Facebook, Điện thoại.
- `Address` is the street detail ("số nhà, tên đường"); a row created before the catalogue may
  hold the whole old three-level address there. `ProvinceCode`/`WardCode` are optional and the
  application checks that the ward belongs to the province. Never clear or rewrite the old text.
- `Tier` is owned by a trigger; never edit it by hand.

**CUSTOMER_ACCOUNT** (CustomerAccountID PK, CustomerID unique FK CUSTOMER, Username unique, PasswordHash varchar(255), Email unique, IsApproved bit default 0, IsActive bit default 1, CreatedDate, ApprovedByEmployeeID null FK EMPLOYEE, ApprovedDate null, RejectReason null, LastLoginTime null)
- The customer portal login, deliberately separate from ACCOUNT (employees). One account per customer.
- `IsApproved = 0` until a Manager approves (`sp_ApproveCustomerAccount`); `IsActive = 0` locks the account.
- PasswordHash is `PasswordHasher` output; never plain text, never shown on screen.

**PRODUCT_SERVICE** (ProductID PK, ProductName unique, ProductType, UnitPrice >= 0, TaxRate 0-100 default 10, Description null)
- `UnitPrice` is the list price **before tax**; `TaxRate` is copied as a snapshot into CONTRACT_DETAIL.

**CARE_TYPE** (CareTypeID PK, TypeName unique, RequiresSurvey bit default 0, IsActive bit default 1, SortOrder int default 0)
- The company's own care types (Birthday, Survey, Upsell...). CARE.CareType stores the name (snapshot).
- Only a type with `RequiresSurvey = 1` may carry `CARE.SatisfactionScore` (trigger 50025).

**SERVICE_TYPE** (ServiceTypeID PK, TypeName unique, Description null, IsActive bit default 1, SortOrder int default 0)
- What a customer may pick when sending a service request from the portal.

**CONTRACT** (ContractID PK, CustomerID FK, EmployeeID FK, SignDate default today, EndDate not null, SubTotal, TaxAmount, TotalValue, Status default Draft, SentDate null, RespondedDate null, RejectReason null, CompletedDate null, Note null)
- `EndDate >= SignDate`. `SubTotal`, `TaxAmount`, `TotalValue` are computed by a trigger;
  `CHK_Contract_TotalValue` ties `TotalValue = SubTotal + TaxAmount`.
- Status flow: `Draft` -> `Sent` -> (`Rejected` | `AwaitingPayment` -> [`PaymentSubmitted` ->]
  `Active`) -> `Expired` | `Cancelled`. The old `Pending` value is gone.
- `SignDate` is rewritten to the payment-confirmation date when the contract becomes `Active`.
- `RejectReason` is only allowed while `Status = 'Rejected'`.
- EmployeeID is the employee who owns / sends the contract.

**CONTRACT_EVENT** (EventID bigint PK, ContractID FK ON DELETE CASCADE, EventTime datetime2 default now, EventType, ActorType, ActorEmployeeID null FK, ActorCustomerID null FK, Detail null)
- The contract timeline, written **only by the procedures**: Created | Sent | Accepted | Rejected |
  InvoiceIssued | PaymentSubmitted | PaymentConfirmed | PaymentRejected | Cancelled | Renewed | Expired.
- `ActorType`: Employee | Customer | System; the matching actor id is filled, the other is NULL.

**CONTRACT_DETAIL** (ContractID + ProductID is the composite PK, Quantity > 0, UnitPrice >= 0, TaxRate 0-100 default 10)
- `UnitPrice` is the price at signing time and may differ from the current price (discount); both
  price and tax rate are snapshots. Deleting a contract cascades to its details.

**BANK** (BankBin char(6) PK, BankName, ShortName, IsActive bit default 1)
- NAPAS 247 BIN catalogue used to build the VietQR code; seeded in file 03, no runtime API call.

**COMPANY_BANK_ACCOUNT** (AccountID PK, BankBin FK BANK, AccountNumber, AccountHolder, IsDefault bit default 0, IsActive bit default 1)
- The company's receiving account(s); `UX_CompanyBankAccount_Default` allows at most one default
  (`IsDefault = 1`). `sp_IssueInvoice` refuses (50028) while no active default account exists.

**INVOICE** (InvoiceID PK, InvoiceNo unique, ContractID FK, IssuedDate default today, DueDate, SubTotal, TaxAmount, TotalAmount, Status default Issued, Note null, IssuedByEmployeeID null FK)
- Amounts are copied from the contract at issue time. `CHK_Invoice_Total` ties TotalAmount to the
  two parts; `DueDate >= IssuedDate`.
- `UX_Invoice_OpenContract`: at most one open invoice (`Status = 'Issued'`) per contract.
- Status: Issued | Paid | Void.

**PAYMENT** (PaymentID PK, InvoiceID FK, Amount > 0, Method default BankTransfer, Reference null, ProofFilePath null, ProofFileName null, SubmittedTime default now, Status default Submitted, ConfirmedByEmployeeID null FK, ConfirmedTime null, RejectReason null)
- The customer's proof of a bank transfer. `Method`: BankTransfer | Cash. `Amount` must equal the
  invoice total. Status: Submitted | Confirmed | Rejected; a rejected payment can be resubmitted.
- `ProofFilePath` is a server-side file name stored **outside** `wwwroot`; `ProofFileName` is the
  original name kept for display only.

**CONTACT** (ContactID PK, CustomerID FK, EmployeeID FK, ContactTime datetime default now, Channel, Content, Result)

**CARE** (CareID PK, CustomerID FK, EmployeeID FK, CareDate default today, CareType FK CARE_TYPE.TypeName ON UPDATE CASCADE, Content, Result, SatisfactionScore null, NextAppointmentDate null)
- `CareType` references the CARE_TYPE catalogue by name; sample values come from file 03.
- `SatisfactionScore` 1-5, only for a care type that requires a survey (see trigger).

**SERVICE_REQUEST** (RequestID PK, CustomerID FK, ServiceTypeID FK SERVICE_TYPE, ContractID null FK, Title, Content, Priority default 2, Status default New, CreatedTime default now, AssignedEmployeeID null FK, CompletedDate null, Response null)
- Sent by the customer from the portal; handled by staff on the service-request screen.
- Priority 1 High | 2 Medium | 3 Low. Status flow: New -> InProgress -> Completed | Cancelled.
- `CompletedDate` only while Completed/Cancelled. Changes go through `sp_AssignServiceRequest`
  and `sp_UpdateServiceRequestStatus`, never a direct UPDATE.

**FEEDBACK** (FeedbackID PK, CustomerID FK, EmployeeID null FK, ServiceRequestID null FK SERVICE_REQUEST, CreatedTime datetime, FeedbackType, Content, Priority default 2, FeedbackStatus default New, DueDate null, ResolvedDate null, Note)
- EmployeeID NULL = not assigned. `CHK_Feedback_Assignee`: only "New" may have no EmployeeID.
- FeedbackType: Complaint | Suggestion | GeneralFeedback | Compliment. Status: New | InProgress | Resolved | Closed.
- DueDate and ResolvedDate may not be before the CreatedTime date. `ServiceRequestID` links a
  complaint to the service request it is about.

**AUDIT_LOG** (LogID bigint PK, LogTime datetime2(0), EmployeeID null FK, TableName, RecordID int, Action, Detail)
- Action: Insert | StatusChange | Delete | Assign. Written by the triggers of CONTRACT,
  FEEDBACK, PRODUCT_SERVICE, EMPLOYEE, ACCOUNT (and the care/contract triggers keep their own
  columns, not the log). Only triggers write it; the app only reads it.
- The actor comes from `SESSION_CONTEXT(N'EmployeeID')`, set by the application on every
  connection; a NULL employee means the acting user could not be determined.

**SETTINGS** (SettingID PK, EmployeeID null FK, SettingKey, SettingValue, DataType, Category, Description null, UpdatedDate default now)
- `EmployeeID IS NULL` = the system-wide default (changed by a Manager); `EmployeeID = <id>` = that
  employee's own choice, which wins over the default.
- `UQ_Settings_Scope (EmployeeID, SettingKey)`: SQL Server treats NULL as a value here, so at most
  **one** default per key and one personal row per employee and key.
- `CHK_Settings_Key`: `Language`, `Theme`, `PageSize`. `CHK_Settings_Value` ties the value **and** its
  declared `DataType` to the key, so not even sqlcmd can store a nonsense row: `Language` is
  `vi`/`en` with `String`, `Theme` is `light`/`dark` with `String`, `PageSize` is a whole number
  1-100 with `Int` (extend the CHECK when a new key is added). `DataType` is `String`/`Int`/`Bool`;
  `Category` is `Localization`/`Appearance`/`General`.
- Seeded defaults: `Language = vi`, `Theme = light`, `PageSize = 20`. Nothing writes here except the
  application; there is **no trigger**, so a settings change is not audited.

## Relationships

DEPARTMENT 1-N EMPLOYEE; EMPLOYEE 1-1 ACCOUNT; EMPLOYEE 1-N CUSTOMER (through OwnerEmployeeID);
PROVINCE 1-N WARD; PROVINCE 1-N CUSTOMER, WARD 1-N CUSTOMER (optional structured address);
CUSTOMER 1-1 CUSTOMER_ACCOUNT; CUSTOMER 1-N CONTRACT, CONTACT, CARE, FEEDBACK, SERVICE_REQUEST;
EMPLOYEE 1-N CONTRACT, CONTACT, CARE, FEEDBACK, SERVICE_REQUEST (assignee), AUDIT_LOG, SETTINGS
(personal rows), CUSTOMER_ACCOUNT (approver); CONTRACT N-N PRODUCT_SERVICE through CONTRACT_DETAIL;
CONTRACT 1-N CONTRACT_EVENT, INVOICE; CARE N-1 CARE_TYPE (by name); SERVICE_TYPE 1-N SERVICE_REQUEST;
SERVICE_REQUEST 1-N FEEDBACK (optional); BANK 1-N COMPANY_BANK_ACCOUNT; INVOICE 1-N PAYMENT.

## Views

| View | Columns | Notes |
|---|---|---|
| vw_ContractInfo | ContractID, CustomerID, CustomerName, EmployeeID, FullName, DepartmentName, SignDate, EndDate, DaysRemaining, TotalValue, Status, Note | Contract list |
| vw_ContractDetail | ContractID, ProductID, ProductName, ProductType, Quantity, UnitPrice, LineTotal | Detail lines |
| vw_CustomerRevenue | CustomerID, CustomerName, CustomerType, Tier, OwnerEmployeeID, IsActive, ContractCount, TotalValue | Top customers, reports. Counts only Active and Expired contracts |
| vw_ExpiringContract | ContractID, CustomerID, CustomerName, Phone, EmployeeID, FullName, EndDate, DaysRemaining, TotalValue | "Active" contracts expiring in the next 30 days |
| vw_OpenFeedback | FeedbackID, CustomerID, CustomerName, FeedbackType, Content, Priority, PriorityName, FeedbackStatus, EmployeeID, FullName, CreatedTime, DueDate, IsOverdue (0/1) | Status New or InProgress. Should be `ORDER BY Priority, DueDate` |
| vw_CareSchedule | CareID, CustomerID, CustomerName, Phone, EmployeeID, FullName, CareType, Content, NextAppointmentDate, ScheduleStatus (Overdue / Today / Upcoming) | The appointment of each active customer's **most recent** care record, due within 7 days |
| vw_InteractionHistory | CustomerID, LogTime, Category (Contact / Care / Feedback), SubType, Content, Result, EmployeeID, FullName | A customer's timeline, `ORDER BY LogTime DESC` |
| vw_ServiceRequestInfo | RequestID, CustomerID, CustomerName, ServiceTypeID, TypeName, ContractID, Title, Content, Priority, Status, CreatedTime, AssignedEmployeeID, AssigneeName, CompletedDate, Response | Service-request list: customer, type and assignee labels resolved |
| vw_InvoiceInfo | InvoiceID, InvoiceNo, ContractID, CustomerID, CustomerName, CustomerEmail, IssuedDate, DueDate, SubTotal, TaxAmount, TotalAmount, Status, Note, IssuedByEmployeeID, PaymentID, PaymentStatus, SubmittedTime, ProofFileName, RejectReason | Invoice plus the **last** payment attempt (`OUTER APPLY TOP 1`); staff and portal both read it |
| vw_SystemSettings | SettingKey, SettingValue, DataType, Category, Description, UpdatedDate | The system-wide defaults (`EmployeeID IS NULL`): what an anonymous visitor and the settings page read |
| vw_EffectiveSettings | EmployeeID, FullName, DepartmentID, SettingKey, SettingValue, IsOverridden (0/1), DataType, Category, Description, UpdatedDate | The value each employee really gets: personal row wins, system default is the fallback. 1 row per employee and key; the app must not re-implement this rule |

## Stored procedures

| Procedure | Parameters | Returns | Errors it may throw |
|---|---|---|---|
| sp_AddContract | @CustomerID, @EmployeeID, @EndDate, @DetailJson, @SignDate=NULL (today), @Note=NULL, @Status='Draft' (or 'Active' for sample data / legacy import), @ContractID OUTPUT | ContractID through OUTPUT | 50006, 50007, 50014, 50015, 50008, 50001, 50011, 50009, 50010 |
| sp_SignContract | @ContractID, @SignDate=NULL | none | 50013, 50016 - **DEPRECATED**: the sign step is replaced by `sp_RespondContract` + `sp_ConfirmPayment`; it always throws 50016 |
| sp_SendContract | @ContractID, @EmployeeID=NULL | none (Draft -> Sent, SentDate set, CONTRACT_EVENT 'Sent') | 50013, 50016 |
| sp_RespondContract | @ContractID, @CustomerID, @Accept BIT, @Reason=NULL (required when rejecting) | none (Sent -> AwaitingPayment or Rejected, RespondedDate set) | 50013, 50022, 50016, 50017 |
| sp_IssueInvoice | @ContractID, @IssuedByEmployeeID=NULL, @DueDate=NULL (today + 7 days), @InvoiceID OUTPUT | InvoiceID through OUTPUT; InvoiceNo `INV-yyyymmdd-0001` | 50013, 50016, 50019, 50028, 50015 |
| sp_SubmitPayment | @InvoiceID, @CustomerID, @Amount, @Method='BankTransfer' (or 'Cash'), @Reference=NULL, @ProofFilePath, @ProofFileName, @PaymentID OUTPUT | PaymentID through OUTPUT; contract -> PaymentSubmitted | 50018, 50022, 50016, 50029 |
| sp_ConfirmPayment | @PaymentID, @EmployeeID | none; payment Confirmed, invoice Paid, contract -> Active (SignDate/CompletedDate = today) | 50020, 50021, 50016, 50015 |
| sp_RejectPayment | @PaymentID, @EmployeeID, @Reason (required) | none; payment Rejected, contract back to AwaitingPayment, customer may resubmit | 50020, 50021, 50017, 50016 |
| sp_RenewContract | @ContractID, @NewEndDate | none (CONTRACT_EVENT 'Renewed') | 50013, 50014, 50015 |
| sp_CancelContract | @ContractID, @Reason=NULL | none (the reason is appended to Note; CONTRACT_EVENT 'Cancelled') | 50013, 50014 |
| sp_ExpireContracts | none | UpdatedContracts | none; also writes CONTRACT_EVENT 'Expired'. Called by the app at start-up and daily (no SQL Agent) |
| sp_SearchCustomer | @Keyword=NULL, @Tier=NULL, @OwnerEmployeeID=NULL, @ActiveOnly=1, @PageNumber=1, @PageSize=20, @SortBy=N'Name' (`Name`/`CreatedDate`/`TotalValue`), @SortDesc=0 | CustomerID, CustomerName, CustomerType, Email, Phone, Address, Tier, CreatedDate, OwnerEmployeeID, OwnerName, IsActive, TotalValue, TotalRows | none; paging and ordering happen inside, `@PageSize` is clamped to 1-100, an unknown `@SortBy` falls back to `Name`, and `TotalRows` (`COUNT(*) OVER ()`) counts the matches before paging - an empty result carries no row at all |
| sp_SetCustomerStatus | @CustomerID, @IsActive | none | 50006 |
| sp_AssignFeedback | @FeedbackID, @EmployeeID | none (moves New to InProgress) | 50002, 50003 |
| sp_UpdateFeedbackStatus | @FeedbackID, @Status, @Note=NULL | none | 50012, 50002, 50004 |
| sp_AssignServiceRequest | @RequestID, @EmployeeID | none (sets the assignee; New -> InProgress) | 50023, 50003 |
| sp_UpdateServiceRequestStatus | @RequestID, @Status, @Response=NULL | none (Completed/Cancelled fill CompletedDate; InProgress/Completed require an assignee) | 50024, 50023 |
| sp_ApproveCustomerAccount | @CustomerAccountID, @EmployeeID, @Approve BIT, @Reason=NULL | none (sets IsApproved, approver and date; a rejection stores the reason) | 50022 |
| sp_SetCustomerAccountStatus | @CustomerAccountID, @IsActive | none (lock / unlock the portal account) | 50022 |
| sp_MonthlyRevenue | @Year | 12 rows: Month, ContractCount, Revenue | none |
| sp_MonthlyCareStats | @Year | Month, CareType, VisitCount, AvgSatisfaction | none |
| sp_DashboardSummary | none | 1 row: TotalCustomers, NewCustomers30Days, ActiveContracts, ExpiringContracts, OpenFeedback, OverdueFeedback, RevenueThisYear, AvgSatisfaction180Days | none |

`@DetailJson` is a JSON array whose property names are **case-sensitive**:
`[{"ProductID":1,"Quantity":2},{"ProductID":4,"Quantity":1,"UnitPrice":2500000}]`. Omit
`UnitPrice` (or set it null) to use the product's current price. No duplicate ProductID;
Quantity must be a positive integer.

Contract status transitions: Draft -> Sent (send) | Cancelled; Sent -> AwaitingPayment | Rejected
(customer) | Cancelled; Rejected -> Cancelled; AwaitingPayment -> PaymentSubmitted (proof) |
Cancelled; PaymentSubmitted -> Active (confirm) | AwaitingPayment (reject proof) | Cancelled;
Active -> Expired (end date passed, by sp_ExpireContracts) | renew (stays Active) | Cancelled;
Expired -> renew (back to Active); Cancelled -> nowhere. Renewal: the new date must be after the
current end date and not in the past; confirming a payment on a contract whose end date already
passed is refused - renew it instead.

## Functions (scalar)

`dbo.fn_CustomerContractTotal(@CustomerID)`, `dbo.fn_CustomerTier(@TotalValue)`,
`dbo.fn_CustomerAge(@CustomerID)` (NULL when there is no date of birth),
`dbo.fn_ContractDaysRemaining(@ContractID)` (negative = already overdue).

## Triggers

| Trigger | Table | Job |
|---|---|---|
| trg_ContractDetail_UpdateTotal | CONTRACT_DETAIL | Recompute CONTRACT.SubTotal / TaxAmount / TotalValue (tax per line rounded to whole VND) |
| trg_Contract_UpdateTier | CONTRACT | Re-rank the customer Tier (needs nested triggers = ON, the default) |
| trg_Care_ValidateSatisfaction | CARE | Reject a SatisfactionScore on a care type with `RequiresSurvey = 0` (50025) |
| trg_Feedback_FillResolvedDate | FEEDBACK | Fill ResolvedDate on Resolved/Closed; clear it when reopened |
| trg_Customer_PreventDelete | CUSTOMER (INSTEAD OF DELETE) | Block deletion while contracts remain (50005); otherwise delete the related contacts, care and feedback |
| trg_Contract_AuditLog | CONTRACT | Write AUDIT_LOG: Insert, StatusChange, Delete |
| trg_Feedback_AuditLog | FEEDBACK | Write AUDIT_LOG: StatusChange, Assign |
| trg_Product_AuditLog | PRODUCT_SERVICE | Write AUDIT_LOG: Insert, Update, Delete (values, not sentences) |
| trg_Employee_AuditLog | EMPLOYEE | Write AUDIT_LOG: Insert, Update, Delete |
| trg_Account_AuditLog | ACCOUNT | Write AUDIT_LOG: Insert, Update, Delete; never records the password hash, and skips a hash-only update |

## Custom error codes (SqlException.Number)

| Code | Meaning |
|---|---|
| 50001 | Contract has no detail lines |
| 50002 | Feedback not found |
| 50003 | Employee not found |
| 50004 | Feedback has no assigned employee |
| 50005 | Customer still has contracts, cannot delete |
| 50006 | Invalid customer (does not exist or is no longer active) |
| 50007 | Invalid employee |
| 50008 | Invalid contract detail JSON |
| 50009 | Duplicate product in the details |
| 50010 | Product does not exist |
| 50011 | Invalid quantity |
| 50012 | Invalid feedback status |
| 50013 | Contract not found |
| 50014 | Contract status forbids the action |
| 50015 | Invalid date (end date before sign date, due date in the past, confirming a payment on an already-expired contract) |
| 50016 | Wrong workflow step (signing is deprecated, only a draft can be sent, only a sent contract can be answered, only an accepted contract can be invoiced, invoice/contract no longer open for payment, contract not awaiting confirmation) |
| 50017 | A rejection must state a reason (contract or payment) |
| 50018 | Invoice not found |
| 50019 | The contract already has an open invoice |
| 50020 | Payment not found |
| 50021 | The payment is not waiting for confirmation |
| 50022 | Not the owner's record: contract/invoice does not belong to the customer, or customer account not found |
| 50023 | Service request not found |
| 50024 | Invalid service request status, or processing it without an assignee |
| 50025 | A satisfaction score is only allowed for a care type that requires a survey |
| 50026, 50027 | The header of file 02 reserves these for an invalid care / service type; the app maps them to "the type is in use". File 07 therefore uses 50040 for an invalid care type |
| 50028 | No active default COMPANY_BANK_ACCOUNT - the invoice/QR cannot be issued |
| 50029 | Invalid payment (method not BankTransfer/Cash, amount differs from the invoice total, proof file missing) |
| 50032 | Care task not found |
| 50033 | The care task is not `Planned` (cannot be completed / rescheduled / cancelled) |
| 50034 | The scheduled date is not valid (in the past) |
| 50035 | The contact person does not belong to this customer or is inactive |
| 50036 | Invalid survey source (wrong customer, or more than one source) |
| 50037 | A survey already exists for this source |
| 50038 | A reason is required (cancelling a care task) |
| 50039 | A linked record (contract, feedback, contact person, care task) belongs to another customer |
| 50040 | Invalid care type (file 07; see 50026) |

Common system errors: 547 (CHECK or foreign-key violation, the constraint name is in the
message), 2601 and 2627 (unique violation: email, phone, username, product name, department
name, department manager, setting scope, invoice number, open invoice per contract).

## SQL roles

`role_Manager` (full control in schema dbo), `role_Sales`, `role_Support`. The web app's login
`app_ccm` is a member of `role_Manager`, so **the real authorization lives in the application**
using the role in the login (cookie) claim. The other three roles exist to demo DB-level
authorization.

## Portal chat (file 06)

The chat between a customer and the staff. The application never writes `CONVERSATION` or
`MESSAGE` directly: the procedures below are the only write path, so "one open conversation per
customer", the auto-claim and the SLA cannot be bypassed. `role_Sales` / `role_Support` get
`SELECT` on the tables, the view and `CHAT_POLICY`, plus `EXECUTE` on the procedures - never
`INSERT`.

| Object | Notes |
|---|---|
| CHAT_POLICY | One row (`PolicyID = 1`): `FirstResponseHours` (4) and `EscalateHours` (8); `EscalateHours > FirstResponseHours`, both 1-72 |
| CONVERSATION | `CustomerID`, `AssignedEmployeeID`, `Status` (`Waiting`/`Open`/`Closed`), `OpenedTime`, `LastMessageTime`, `LastCustomerMessageTime` (the SLA clock), `FirstResponseTime`, `EscalationLevel` 0-2, `ClosedTime`, `ClosedByEmployeeID`. Filtered unique index `UX_Conversation_OpenCustomer` = one open conversation per customer |
| MESSAGE | `ConversationID`, `SenderType` (`Customer`/`Employee`/`System`) with exactly the matching sender id, `Body` (not blank, max 2000), `SentTime`, `ReadTime`. `ON DELETE CASCADE` from CONVERSATION |
| vw_ConversationInbox | One row per conversation with customer/owner/assignee names, the last message preview and sender, and the computed `WaitingMinutes`, `IsSlaBreached`, `IsAwaitingReply` (plus the policy hours). `WaitingMinutes` is 0 once staff answered - the app must not recompute it |
| sp_SendCustomerMessage | @CustomerID, @Body -> opens the conversation when none is open (pre-filling the customer's owner, still `Waiting`) and returns `ConversationID` | 50006, 50054 |
| sp_SendStaffMessage | @ConversationID, @EmployeeID, @Body -> the **first** reply claims the conversation (auto-claim: the pre-filled owner gives way), stamps `FirstResponseTime` once, resets `EscalationLevel`; later replies need the assignee or a Manager | 50003, 50050, 50051, 50053, 50054 |
| sp_StartConversationByStaff | @CustomerID, @EmployeeID, @Body -> proactive conversation, assignee and `FirstResponseTime` set at once | 50003, 50006, 50052, 50054 |
| sp_AssignConversation | @ConversationID, @EmployeeID, @ActorEmployeeID (Manager only) | 50003, 50050, 50053 |
| sp_CloseConversation | @ConversationID, @EmployeeID -> `Closed` + `ClosedTime` + `ClosedByEmployeeID`; before the first reply the pre-filled owner is only a hint, so anybody may close it | 50050, 50051, 50053 |
| sp_RunChatJobs | none -> `EscalatedLevel1`, `EscalatedLevel2`, `AutoClosed`. One run reaches the level the waiting time already passed (level 2 first), and closes conversations with no message for 14 days. Called by the app every 15 minutes (no SQL Agent) |
| trg_Message_Validate | MESSAGE AFTER INSERT: refuses a message into a closed conversation (50051) or from a customer of another conversation (50055), and maintains `LastMessageTime` / `LastCustomerMessageTime` |

New error codes: **50050** conversation not found, **50051** the conversation is closed,
**50052** the conversation already has an assignee / the customer already has an open
conversation, **50053** the employee is not the assignee (or not a manager), **50054** the
message body is empty or too long, **50055** the customer does not belong to the conversation.
50003 and 50006 are reused from file 02.

`CONVERSATION` and `MESSAGE` are **not** written by EF Core: file 06 adds a trigger on `MESSAGE`
only, and `ApplicationDbContext.Custom.cs` turns `OUTPUT` off for it anyway.
## Care enhancement (file 07)

`CARE` stops being a log of finished visits and becomes a task with a lifecycle. File 07 needs file
06 (the timeline reads `CONVERSATION`, and the customer-delete trigger also removes the chat rows).
The application never writes `CARE`, `CUSTOMER_SURVEY` or `FEEDBACK_HISTORY` directly: every write
goes through the procedures below, so the shape of a row, the SLA and the escalation cannot be
bypassed.

| Object | Notes |
|---|---|
| CARE (new columns) | `Status` (`Planned`/`Done`/`Cancelled`), `AssignedEmployeeID`, `ScheduledDate`, `ContractID`, `FeedbackID`, `ContactPersonID`, `RuleID`, `SourceKey`, `CancelReason`; `EmployeeID` / `CareDate` become NULL-able. `CHK_Care_PlannedShape` (planned = scheduled date + assignee and **no** performed date/employee), `CHK_Care_DoneShape`, `CHK_Care_CancelShape`, `CHK_Care_ScoreDone` (a score only on a Done row). `UX_Care_RuleEvent (RuleID, CustomerID, SourceKey)` = a rule creates one task per customer per event |
| CARE_RULE / CARE_POLICY / SLA_POLICY | Rules (8 seeded), how many days each tier may go without care (Diamond 30 ... Standard 180), and the first-response / resolve hours per feedback priority (1/2/3), counted in working hours by file 10. No admin screen: the Manager edits them with SQL |
| CUSTOMER_CONTACT_PERSON | Contact persons of a customer (mainly Business customers); every link is checked to belong to the same customer (50039) |
| CUSTOMER_SURVEY | CSAT 1-5, NPS 0-10, at most ONE source (`CareID` / `FeedbackID` / `ServiceRequestID`, 50036) and one survey per source (50037). `Channel` `Portal` (customer answered) or `Staff` (employee typed it, `SubmittedByEmployeeID` required) |
| FEEDBACK_HISTORY | One row per creation / status / assignee change with the actor from `SESSION_CONTEXT` (trigger-owned) |
| CONTACT (new columns) | `Direction` (`Inbound`/`Outbound`) plus links to care, contract, feedback and contact person |
| FEEDBACK (new columns) | `Channel`, `FirstResponseTime` (filled when an employee is assigned the first time), `EscalationLevel` 0-2 |
| vw_CareSchedule | **Changed meaning**: only `Planned` tasks of active customers with `ScheduledDate` within 7 days, same column names as before |
| vw_MyCareTasks | Every open task with `DaysUntilDue`, for the "my tasks" tab |
| vw_PendingSurvey | Done `Survey`-type care tasks of the last 90 days with no survey answer yet (portal invitations) |
| vw_NeglectedCustomers / vw_CustomerHealth | Customers whose last *touch* (a `Done` care task or an `Outbound` contact) is older than their tier's care interval, and the 0-100 health score with a Good / Watch / AtRisk band. The score is four 25-point parts: recency of the last *touch* (25 / 18 / 10 against the tier policy), the latest satisfaction answer (15 when there is none), open/overdue feedback, and time left on the nearest active contract. Time alone cannot push it below 45 when nothing else is wrong |
| vw_FeedbackSla / vw_SatisfactionScores / vw_CareAlerts | SLA state per open feedback, every satisfaction answer in one place, and one row per thing that belongs on a staff bell |
| sp_AddCareTask | @CustomerID, @CareType, @AssignedEmployeeID, @ScheduledDate (+ links) -> returns `CareID` in a result set. Refuses a past date (50034), an unknown/inactive type (50040), a contact person of another customer (50035) |
| sp_CompleteCare | @CareID, @EmployeeID, @Result (+ content, score, next date/type) -> `Done` and optionally plans the next task in the same transaction; returns `NextCareID` |
| sp_RescheduleCare / sp_CancelCare | Only a `Planned` task (50033); cancelling needs a reason (50038) |
| sp_SubmitSurvey | @CustomerID + exactly one source + CSAT/NPS -> inserts `CUSTOMER_SURVEY`; CSAT <= 2 makes `trg_Survey_LowScore` open a `Priority = 1` complaint with `Channel = 'Survey'` |
| sp_GenerateCareTasks / sp_RunCareJobs | Rules -> tasks (idempotent through `UX_Care_RuleEvent`), then `sp_EscalateOverdueFeedback`. **Generated tasks never get a past date.** The app calls `sp_RunCareJobs` at start-up and every 24 hours (`CareJobService`) |
| sp_EscalateOverdueFeedback | One run lifts a feedback to the level it already reached: level 2 from 2 days overdue, level 1 otherwise |
| sp_CareKpiReport / sp_CareDashboard | On-time care rate, CSAT, NPS, SLA rate, renewal rate; overdue/today tasks, neglected and at-risk customers |
| sp_MonthlyCareStats / sp_DashboardSummary | Re-created: the first counts `Status = 'Done'` only; the second adds `SubTotalThisYear`, `TaxThisYear`, `OpenInvoices`, `OpenServiceRequests`, `AvgSatisfaction180Days` (the old columns keep their names, so the app keeps working) |
| Triggers | `trg_Care_ValidateLinks` / `trg_Contact_ValidateLinks` (50039), `trg_Customer_CancelCareOnDeactivate`, `trg_Feedback_SetDueBySLA`, `trg_Feedback_History`, `trg_Survey_LowScore`, and `trg_Customer_PreventDelete` re-created with the new child tables. `trg_Feedback_History` starts with `IF NOT EXISTS (SELECT 1 FROM inserted) RETURN;` because an AFTER trigger also fires for a statement that touched no row - without it the trigger re-fires itself through `trg_Feedback_FillResolvedDate` and hits error 217 |

Every query that lists care **history** (customer detail, `/care` log tab, `/portal/care`) must
filter `Status = 'Done'`, because `CareDate` / `EmployeeID` are NULL on a `Planned` row.
## Care operations (file 08)

File 08 needs file 07. It adds no trigger; nothing in this file is owned by the database beyond the
daily snapshot, so EF Core may write `CONTRACT_FILE` directly (no `OUTPUT` problem).

| Object | Notes |
|---|---|
| CUSTOMER_HEALTH_SNAPSHOT | `CustomerID`, `SnapshotDate`, `HealthScore` 0-100, `HealthStatus` (`Good`/`Watch`/`AtRisk`) and the four 25-point parts. UQ `(CustomerID, SnapshotDate)` = one picture per customer per day |
| CONTRACT_FILE | `ContractID` (cascade delete), `FileName`, `ContentType`, `FileSize` 1..10 MB (`CHK_ContractFile_Size`), `FileData VARBINARY(MAX)`, `UploadedByEmployeeID`, `UploadedTime`. No trigger |
| vw_CareAlerts (re-created) | Adds `CareUpcoming`: a `Planned` task due from tomorrow to today+3. The old `CareOverdue` / `CareToday` / `FeedbackOverdue` rows are unchanged |
| vw_CustomerHealthTrend | The live score plus `PreviousScore` / `PreviousSnapshotDate` from the latest snapshot **before today** and `ScoreChange` (NULL until a previous day exists) |
| sp_SnapshotCustomerHealth | `@SnapshotDate DATE = NULL`; deletes that day's rows and writes the current `vw_CustomerHealth`, so running it twice the same day is safe. Returns `RowsSaved` |
| sp_RunCareJobs (re-created) | `sp_GenerateCareTasks`, `sp_EscalateOverdueFeedback`, then `sp_SnapshotCustomerHealth`; the hosted service therefore records history once a day |

`CARE_RULE`, `CARE_POLICY` and `SLA_POLICY` remain trigger-free and are now edited from
`/admin/care-rules` (Manager only). Their CHECK constraints are the validation source:
`CHK_CareRule_Event`, `CHK_CareRule_Tier`, `CHK_CareRule_Offset`, `CHK_CarePolicy_Tier`,
`CHK_CarePolicy_Days` (7..730), `CHK_Sla_Priority` (1..3), `CHK_Sla_Hours`
(`ResolveHours >= FirstResponseHours > 0`).

## Global search (file 09)

File 09 needs files 01-03 and 07 (it reads `vw_ContractInfo` and the care tables). It adds no table and
no trigger; it only re-creates one procedure, so it is safe to run every time.

| Object | Notes |
|---|---|
| sp_GlobalSearch | `@Keyword NVARCHAR(100)`, `@Role NVARCHAR(20)`, `@Take INT = 5` (clamped 1..20). One resultset: `Section`, `RefID`, `Title`, `Line1`, `Line2`, `Code`, `CodeGroup`, `EventDate`, `TotalRows`. Sections in order: `Customer` (name/email/phone), `Contract` (customer name, note, contract number), `Feedback` (content, customer name, service-request title, every status), `Care` (content, customer name, phone, every status). `TotalRows` = all matches of that section, counted before `@Take` caps the rows. A keyword shorter than 2 characters returns the same columns with zero rows |
| Role filter | Inside the procedure, not on the screen: `Support` never receives a `Contract` row; `Manager` and `Sales` receive all four sections |
| GRANT | `EXECUTE` to `role_Sales` and `role_Support`; `role_Manager` already has it through the schema grant |

The page `/search?q=` calls it once and draws at most `WorkConstants.Search.PerSectionRows` (5) rows per
section, with a "see all" link to the filtered list when `TotalRows` is larger.

## Working-hour SLA (file 10)

File 10 needs file 07 (`SLA_POLICY`, `FEEDBACK`, `vw_FeedbackSla`) and **must run after it**: it
re-creates `trg_Feedback_SetDueBySLA` and `vw_FeedbackSla`, so running 07 again puts the old clock-hour
version back and 10 has to be run again. Safe to run every time: the tables are created only when
missing and only missing weekdays/holidays are inserted.

| Object | Notes |
|---|---|
| WORKING_HOUR | One row per weekday: `DayOfWeek` 1 = Monday ... 7 = Sunday (independent of `DATEFIRST`), `IsWorking`, `StartTime`, `EndTime` (NULL on a day off). Seeded Monday-Friday 08:00-17:00. `CHK_WorkingHour_Day`, `CHK_WorkingHour_Time` |
| HOLIDAY | `HolidayDate` PK, `HolidayName`. Seeded Vietnamese public holidays for 2026-2027; a day listed here is skipped even when it is a weekday |
| fn_AddWorkingHours | `(@Start DATETIME2(0), @Hours INT) RETURNS DATETIME2(0)`. Adds working hours only: nights, weekends and holidays do not count; a start outside the window moves to the next working moment. `@Hours <= 0` returns `@Start` |
| trg_Feedback_SetDueBySLA | `DueDate = CAST(dbo.fn_AddWorkingHours(CreatedTime, ResolveHours) AS DATE)` when the row arrives with `DueDate IS NULL`; an explicit due date is kept |
| vw_FeedbackSla | Same columns as in file 07; `FirstResponseDueTime` and `FirstResponseBreached` now use `fn_AddWorkingHours` |

The application does not compute the SLA itself: `FeedbackService` keeps reading `vw_FeedbackSla`, and
the KPI/report procedures keep reading `DueDate`, so they inherit the working-hour rule automatically.
Only feedback inserted after file 10 runs gets the new due date; existing `DueDate` values are kept
because an explicit due date typed by an employee cannot be told apart from one the old trigger set.
There is no admin screen, like `SLA_POLICY`: the Manager edits `WORKING_HOUR` / `HOLIDAY` with SQL.
Example: a Priority 1 feedback created Friday 16:00 has its first response due Monday 11:00 and its
`DueDate` on Wednesday (24 working hours).

