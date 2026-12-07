namespace CcmWeb.Helpers;

using System.Globalization;

/// <summary>
/// Values shared with the database CHECK constraints and the role names.
/// They are added module by module: a list lives here only when a screen actually needs it.
/// </summary>
public static class WorkConstants
{
    public static class Roles
    {
        public const string Manager = "Manager";
        public const string Sales = "Sales";
        public const string Support = "Support";

        /// <summary>Portal accounts only; never stored in <c>ACCOUNT.Role</c> (<c>CHK_Account_Role</c>).</summary>
        public const string Customer = "Customer";

        public static readonly string[] All = [Manager, Sales, Support];
    }

    /// <summary>
    /// Named authorization policies. <c>SignedIn</c> means "any authenticated principal, employee or
    /// customer": sign-out uses it so a portal customer can still end the session.
    /// </summary>
    public static class AuthPolicies
    {
        public const string SignedIn = "SignedIn";
    }

    /// <summary>
    /// Values of <c>EMPLOYEE.Position</c> (<c>CHK_Employee_Position</c>): the job level inside a
    /// department. It is not the same thing as <c>ACCOUNT.Role</c>, which decides what a person may
    /// open after signing in.
    /// </summary>
    public static class Positions
    {
        public const string Manager = "Manager";
        public const string Staff = "Staff";

        public static readonly string[] All = [Manager, Staff];
    }

    /// <summary>Values of <c>EMPLOYEE.Gender</c> (<c>CHK_Employee_Gender</c>).</summary>
    public static class EmployeeGenders
    {
        public const string Male = "Male";
        public const string Female = "Female";
        public const string Other = "Other";

        public static readonly string[] All = [Male, Female, Other];
    }

    /// <summary>Values of <c>PRODUCT_SERVICE.ProductType</c> (<c>CHK_Product_Type</c>).</summary>
    public static class ProductTypes
    {
        public const string Product = "Product";
        public const string Service = "Service";

        public static readonly string[] All = [Product, Service];
    }

    /// <summary>
    /// Limits of a login account, checked here before the hash is written. The database only keeps
    /// the hash, so the length rule lives in the application (see the <c>ccm-auth-security</c> skill).
    /// </summary>
    public static class Accounts
    {
        public const int PasswordMinLength = 8;
        public const int PasswordMaxLength = 100;
        public const int UsernameMaxLength = 50;
    }

    /// <summary>
    /// The tables and actions the audit screen can filter by. Both lists must cover every value the
    /// triggers of file 02 actually write, otherwise the filter would hide real rows.
    /// </summary>
    public static class Audit
    {
        public static readonly string[] Tables =
            ["CONTRACT", "FEEDBACK", "PRODUCT_SERVICE", "EMPLOYEE", "ACCOUNT"];

        public static readonly string[] Actions =
            ["Insert", "Update", "StatusChange", "Assign", "Delete"];
    }

    /// <summary>Values of <c>vw_CareSchedule.ScheduleStatus</c> (design.md 2.2).</summary>
    public static class ScheduleStatus
    {
        public const string Overdue = "Overdue";
        public const string Today = "Today";
        public const string Upcoming = "Upcoming";
        public const string Later = "Later";
    }

    /// <summary>Values of <c>CARE.Status</c> (<c>CHK_Care_Status</c>): the lifecycle of a care task.</summary>
    public static class CareStatus
    {
        public const string Planned = "Planned";
        public const string Done = "Done";
        public const string Cancelled = "Cancelled";

        public static readonly string[] All = [Planned, Done, Cancelled];

        /// <summary>
        /// The log filter that means "every status". Not a value stored in the table; the list of the
        /// global search opens with it (M16).
        /// </summary>
        public const string FilterAll = "All";
    }

    /// <summary>Values of <c>CONTACT.Direction</c> (<c>CHK_Contact_Direction</c>).</summary>
    public static class ContactDirection
    {
        public const string Inbound = "Inbound";
        public const string Outbound = "Outbound";

        public static readonly string[] All = [Inbound, Outbound];
    }

    /// <summary>Values of <c>FEEDBACK.Channel</c> (<c>CHK_Feedback_Channel</c>).</summary>
    public static class FeedbackChannel
    {
        public const string Portal = "Portal";
        public const string Phone = "Phone";
        public const string Email = "Email";
        public const string Zalo = "Zalo";
        public const string InPerson = "InPerson";
        public const string Survey = "Survey";
        public const string Other = "Other";

        public static readonly string[] All = [Portal, Phone, Email, Zalo, InPerson, Survey, Other];
    }

    /// <summary>Values of <c>CUSTOMER_SURVEY.Channel</c> (<c>CHK_Survey_Channel</c>).</summary>
    public static class SurveyChannel
    {
        public const string Portal = "Portal";
        public const string Staff = "Staff";
    }

    /// <summary>Values of <c>vw_CustomerHealth.HealthStatus</c>.</summary>
    public static class CustomerHealth
    {
        public const string Good = "Good";
        public const string Watch = "Watch";
        public const string AtRisk = "AtRisk";

        public static readonly string[] All = [Good, Watch, AtRisk];
    }

    /// <summary>Answers of <c>vw_CareAlerts.AlertType</c>.</summary>
    public static class CareAlertType
    {
        public const string CareOverdue = "CareOverdue";
        public const string CareToday = "CareToday";
        public const string FeedbackOverdue = "FeedbackOverdue";

        /// <summary>M15: a planned task due from tomorrow to three days from today.</summary>
        public const string CareUpcoming = "CareUpcoming";
    }

    /// <summary>
    /// Values of <c>CARE_RULE.TriggerEvent</c> (<c>CHK_CareRule_Event</c>) and the M15 admin screen.
    /// </summary>
    public static class CareRuleEvents
    {
        public const string Birthday = "Birthday";
        public const string ContractActivated = "ContractActivated";
        public const string ContractExpiring = "ContractExpiring";
        public const string FeedbackResolved = "FeedbackResolved";
        public const string NoRecentCare = "NoRecentCare";

        public static readonly string[] All =
            [Birthday, ContractActivated, ContractExpiring, FeedbackResolved, NoRecentCare];
    }

    /// <summary>Giới hạn của thao tác hàng loạt và import khách hàng (M17).</summary>
    public static class Customers
    {
        /// <summary>Số khách tối đa một lần thao tác hàng loạt.</summary>
        public const int BulkMax = 100;

        /// <summary>Số dòng dữ liệu tối đa của một tệp CSV.</summary>
        public const int ImportMaxRows = 500;

        /// <summary>Kích thước tệp CSV tối đa (2 MB).</summary>
        public const int ImportMaxBytes = 2 * 1024 * 1024;

        /// <summary>Hành động hàng loạt mà endpoint nhận; giá trị lạ bị từ chối.</summary>
        public static class BulkActions
        {
            public const string Assign = "Assign";
            public const string Deactivate = "Deactivate";
            public const string Activate = "Activate";

            public static readonly string[] All = [Assign, Deactivate, Activate];
        }
    }

    /// <summary>Values of <c>CUSTOMER.CustomerType</c> (<c>CHK_Customer_Type</c>).</summary>
    public static class CustomerTypes
    {
        public const string Individual = "Individual";
        public const string Business = "Business";

        public static readonly string[] All = [Individual, Business];

        /// <summary>A business has no gender and no date of birth (<c>CHK_Customer_Business</c>).</summary>
        public static bool IsBusiness(string? type) => type == Business;
    }

    /// <summary>Values of <c>CUSTOMER.Gender</c> (<c>CHK_Customer_Gender</c>).</summary>
    public static class CustomerGenders
    {
        public const string Male = "Male";
        public const string Female = "Female";
        public const string Other = "Other";

        public static readonly string[] All = [Male, Female, Other];
    }

    /// <summary>
    /// Values of <c>CUSTOMER.Tier</c> (<c>CHK_Customer_Tier</c>), lowest rank first. Read-only in the
    /// application: <c>trg_Contract_UpdateTier</c> owns the column (AGENTS.md 4).
    /// </summary>
    public static class CustomerTiers
    {
        public const string Standard = "Standard";
        public const string Silver = "Silver";
        public const string Gold = "Gold";
        public const string Diamond = "Diamond";

        public static readonly string[] All = [Standard, Silver, Gold, Diamond];
    }

    /// <summary>
    /// Status of a contract, from <c>CHK_Contract_Status</c>. Every change goes through a procedure
    /// (file 02), never through a direct EF update.
    /// </summary>
    public static class ContractStatus
    {
        public const string Draft = "Draft";
        public const string Sent = "Sent";
        public const string Rejected = "Rejected";
        public const string AwaitingPayment = "AwaitingPayment";
        public const string PaymentSubmitted = "PaymentSubmitted";
        public const string Active = "Active";
        public const string Expired = "Expired";
        public const string Cancelled = "Cancelled";

        public static readonly string[] All =
            [Draft, Sent, Rejected, AwaitingPayment, PaymentSubmitted, Active, Expired, Cancelled];

        /// <summary>Statuses that count as revenue (the database uses the same pair).</summary>
        public static readonly string[] Effective = [Active, Expired];

        /// <summary>Statuses the company may cancel (requirements.md 3).</summary>
        public static readonly string[] Cancellable = [Draft, Sent, AwaitingPayment, PaymentSubmitted];
    }

    /// <summary>Values of <c>INVOICE.Status</c> (<c>CHK_Invoice_Status</c>).</summary>
    public static class InvoiceStatus
    {
        public const string Issued = "Issued";
        public const string Paid = "Paid";
        public const string Void = "Void";

        public static readonly string[] All = [Issued, Paid, Void];
    }

    /// <summary>Values of <c>PAYMENT.Status</c> (<c>CHK_Payment_Status</c>).</summary>
    public static class PaymentStatus
    {
        public const string Submitted = "Submitted";
        public const string Confirmed = "Confirmed";
        public const string Rejected = "Rejected";

        public static readonly string[] All = [Submitted, Confirmed, Rejected];
    }

    /// <summary>Values of <c>PAYMENT.Method</c> (<c>CHK_Payment_Method</c>).</summary>
    public static class PaymentMethods
    {
        public const string BankTransfer = "BankTransfer";
        public const string Cash = "Cash";

        public static readonly string[] All = [BankTransfer, Cash];
    }

    /// <summary>Values of <c>SERVICE_REQUEST.Status</c> (<c>CHK_ServiceRequest_Status</c>).</summary>
    public static class ServiceRequestStatus
    {
        public const string New = "New";
        public const string InProgress = "InProgress";
        public const string Completed = "Completed";
        public const string Cancelled = "Cancelled";

        public static readonly string[] All = [New, InProgress, Completed, Cancelled];
    }

    /// <summary>Values of <c>CONTRACT_EVENT.EventType</c> (written by the procedures in file 02).</summary>
    public static class ContractEventTypes
    {
        public static readonly string[] All =
        [
            "Created", "Sent", "Accepted", "Rejected", "InvoiceIssued", "PaymentSubmitted",
            "PaymentConfirmed", "PaymentRejected", "Cancelled", "Renewed", "Expired"
        ];
    }

    /// <summary>Values of <c>CONTACT.Channel</c> (<c>CHK_Contact_Channel</c>).</summary>
    public static class ContactChannels
    {
        public const string Phone = "Phone";
        public const string Email = "Email";
        public const string Zalo = "Zalo";
        public const string InPerson = "InPerson";
        public const string Other = "Other";

        public static readonly string[] All = [Phone, Email, Zalo, InPerson, Other];
    }

    /// <summary>Values of <c>CARE.CareType</c> (<c>CHK_Care_Type</c>).</summary>
    public static class CareTypes
    {
        public const string Renewal = "Renewal";
        public const string Upsell = "Upsell";
        public const string Birthday = "Birthday";
        public const string Survey = "Survey";
        public const string RenewalReminder = "RenewalReminder";
        public const string Other = "Other";

        public static readonly string[] All = [Renewal, Upsell, Birthday, Survey, RenewalReminder, Other];
    }

    /// <summary>
    /// Values of <c>CONVERSATION.Status</c> (<c>CHK_Conversation_Status</c>): <c>Waiting</c> = nobody
    /// has answered yet (it sits in the shared inbox), <c>Open</c> = somebody claimed it,
    /// <c>Closed</c> = finished (a new customer message starts a new conversation).
    /// </summary>
    public static class ChatStatus
    {
        public const string Waiting = "Waiting";
        public const string Open = "Open";
        public const string Closed = "Closed";

        public static readonly string[] All = [Waiting, Open, Closed];
    }

    /// <summary>Values of <c>MESSAGE.SenderType</c> (<c>CHK_Message_SenderType</c>).</summary>
    public static class ChatSenderType
    {
        public const string Customer = "Customer";
        public const string Employee = "Employee";
        public const string System = "System";
    }

    /// <summary>State of the staff inbox, kept in the query string so a tab can be linked.</summary>
    public static class InboxTabs
    {
        public const string Waiting = "waiting";
        public const string Mine = "mine";

        public static readonly string[] All = [Waiting, Mine];

        public static string Normalise(string? tab) =>
            tab is not null && All.Contains(tab) ? tab : Waiting;
    }

    /// <summary>Values of <c>FEEDBACK.FeedbackType</c> (<c>CHK_Feedback_Type</c>).</summary>
    public static class FeedbackTypes
    {
        public const string Complaint = "Complaint";
        public const string Suggestion = "Suggestion";
        public const string GeneralFeedback = "GeneralFeedback";
        public const string Compliment = "Compliment";

        public static readonly string[] All = [Complaint, Suggestion, GeneralFeedback, Compliment];
    }

    /// <summary>Values of <c>FEEDBACK.FeedbackStatus</c> (<c>CHK_Feedback_Status</c>).</summary>
    public static class FeedbackStatuses
    {
        public const string New = "New";
        public const string InProgress = "InProgress";
        public const string Resolved = "Resolved";
        public const string Closed = "Closed";

        public static readonly string[] All = [New, InProgress, Resolved, Closed];
    }

    /// <summary>Values of <c>FEEDBACK.Priority</c> (<c>CHK_Feedback_Priority</c>): 1 high, 3 low.</summary>
    public static class FeedbackPriorities
    {
        public const byte High = 1;
        public const byte Medium = 2;
        public const byte Low = 3;

        public static readonly byte[] All = [High, Medium, Low];
    }

    /// <summary>
    /// The report tabs (design.md 6.12) and the roles each one is for. The same lists feed the
    /// <c>[Authorize]</c> attributes of <c>ReportsController</c> and the visibility of the links, so a
    /// tab cannot be offered to a role the server would refuse.
    /// </summary>
    public static class Reports
    {
        public const string TabRevenue = "revenue";
        public const string TabCustomers = "customers";
        public const string TabCare = "care";
        public const string TabCareKpi = "care-kpi";

        public static readonly string[] RevenueRoles = [Roles.Manager, Roles.Sales];
        public static readonly string[] CustomerRoles = [Roles.Manager, Roles.Sales];
        public static readonly string[] CareRoles = [Roles.Manager, Roles.Support];

        /// <summary>Các tab mà vai trò được mở, theo thứ tự trên thanh tab.</summary>
        public static string[] TabsForRole(string? role)
        {
            var tabs = new List<string>(3);

            if (role is not null && RevenueRoles.Contains(role))
            {
                tabs.Add(TabRevenue);
                tabs.Add(TabCustomers);
            }

            if (role is not null && CareRoles.Contains(role))
            {
                tabs.Add(TabCare);
            }

            return [.. tabs];
        }

        /// <summary>Tab đầu tiên của vai trò, dùng cho <c>/reports</c>.</summary>
        public static string? FirstTabFor(string? role) => TabsForRole(role).FirstOrDefault();
    }

    /// <summary>Con số của trang tổng quan (design.md 6.2).</summary>
    public static class Dashboard
    {
        /// <summary>Số khách hàng trong bảng "Khách hàng hàng đầu".</summary>
        public const int TopCustomerCount = 5;
    }

    /// <summary>The customer portal (M09 GĐ4).</summary>
    public static class Portal
    {
        /// <summary>Rows the home page shows from each list; the full list lives in its own tab.</summary>
        public const int RecentItemCount = 5;

        /// <summary>Dòng tối đa của khối "Việc cần làm" trên tổng quan portal (M10).</summary>
        public const int TodoItemCount = 5;
    }

    /// <summary>Chuông thông báo trên thanh trên cùng (design.md 3.2).</summary>
    public static class Bell
    {
        /// <summary>Số việc tối đa mỗi nhóm; phần còn lại xem ở trang đầy đủ.</summary>
        public const int ItemsPerGroup = 3;

        /// <summary>Chuông portal coi hóa đơn "sắp đến hạn" khi còn trong khoảng này.</summary>
        public const int PortalInvoiceDueDays = 7;

        /// <summary>M15: a care task counts as "upcoming" from tomorrow to this many days ahead.</summary>
        public const int CareUpcomingDays = 3;
    }

    /// <summary>Limits of the chat screen (M12). The body length matches <c>CHK_Message_Body</c>.</summary>
    public static class Chat
    {
        /// <summary>Số tin tối đa mỗi lần hỏi tin mới; màn hình chỉ giữ chừng này tin gần nhất.</summary>
        public const int PollBatch = 200;

        /// <summary>Độ dài tối đa của một tin nhắn (<c>MESSAGE.Body</c> là NVARCHAR(2000)).</summary>
        public const int BodyMaxLength = 2000;
    }

    /// <summary>Ô tìm nhanh khách hàng trên thanh trên cùng.</summary>
    public static class Search
    {
        /// <summary>Số gợi ý tối đa trả về (design.md 3.2).</summary>
        public const int SuggestionCount = 8;

        /// <summary>Gõ ít hơn số ký tự này thì chưa gọi cơ sở dữ liệu.</summary>
        public const int MinKeywordLength = 2;

        /// <summary>Tối đa bao nhiêu dòng mỗi nhóm trên trang <c>/search</c> (M16).</summary>
        public const int PerSectionRows = 5;

        /// <summary>Tên nhóm do <c>sp_GlobalSearch</c> trả về, khớp cột <c>Section</c>.</summary>
        public static class Sections
        {
            public const string Customer = "Customer";
            public const string Contract = "Contract";
            public const string Feedback = "Feedback";
            public const string Care = "Care";
        }
    }

    /// <summary>
    /// Suggestions for the free-text <c>CUSTOMER.Source</c> column: the five values the sample data
    /// uses. This is business data, so it stays Vietnamese while the code around it is English
    /// (<c>ccm-language</c>); the form accepts anything the user types.
    /// </summary>
    public static readonly string[] CustomerSources =
        ["Website", "Giới thiệu", "Sự kiện", "Facebook", "Điện thoại"];

    /// <summary>
    /// Keys and legal values of the <c>SETTINGS</c> table. They must stay in step with
    /// <c>CHK_Settings_Key</c> and <c>CHK_Settings_Value</c> in <c>database/01_CreateTables.sql</c>:
    /// the database is the authority, this list only lets the application validate before it writes.
    /// </summary>
    public static class Settings
    {
        public const string Language = "Language";
        public const string Theme = "Theme";
        public const string PageSize = "PageSize";

        public static readonly string[] Keys = [Language, Theme, PageSize];

        /// <summary>Rows per page for every list. The database refuses anything outside 1-100.</summary>
        public const int DefaultPageSize = 20;
        public const int MinPageSize = 1;
        public const int MaxPageSize = 100;

        /// <summary>Sizes the pager offers; the URL may ask for any size in 1-100.</summary>
        public static readonly int[] PageSizeOptions = [10, 20, 50];

        public static class Languages
        {
            public const string Vietnamese = "vi";
            public const string English = "en";

            public static readonly string[] All = [Vietnamese, English];
        }

        public static class Themes
        {
            public const string Light = "light";
            public const string Dark = "dark";

            public static readonly string[] All = [Light, Dark];
        }

        /// <summary>
        /// Values <c>CHK_Settings_Value</c> accepts for a key; empty for a key whose value is free
        /// (PageSize is a number, so it has no list).
        /// </summary>
        public static string[] AllowedValues(string? key) => key switch
        {
            Language => Languages.All,
            Theme => Themes.All,
            _ => []
        };

        /// <summary>
        /// The <c>DataType</c> stored with a key. It must match <c>CHK_Settings_Value</c>, which ties
        /// the type to the key: a bare value would let sqlcmd store garbage.
        /// </summary>
        public static string DataTypeOf(string key) => key switch
        {
            PageSize => "Int",
            _ => "String"
        };

        public static bool IsKnownKey(string? key) => Keys.Contains(key);

        public static bool IsValidValue(string? key, string? value) =>
            key == PageSize
                ? IsValidPageSize(value)
                : value is not null && AllowedValues(key).Contains(value);

        /// <summary>
        /// A page size the database accepts and a list can use: digits only (no sign, no space - the
        /// CHECK says the same) within 1-100.
        /// </summary>
        public static bool IsValidPageSize(string? value) =>
            int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var size)
            && size is >= MinPageSize and <= MaxPageSize;
    }

    /// <summary>Fallbacks used when neither the cookie, the account nor the database decides.</summary>
    public const string DefaultLanguage = Settings.Languages.Vietnamese;
    public const string DefaultTheme = Settings.Themes.Light;

    /// <summary>
    /// Cookie holding the chosen theme. The chosen language uses the framework's own culture cookie
    /// (<c>CookieRequestCultureProvider</c>), so the built-in provider reads back what we wrote.
    /// </summary>
    public const string ThemeCookieName = ".CcmWeb.Theme";

    /// <summary>Name of the rate-limiting policy applied to the login POST.</summary>
    public const string LoginRateLimitPolicy = "login";
}
