using System;
using System.Collections.Generic;
using CcmWeb.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace CcmWeb.Models.EF;

public partial class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Account> Accounts { get; set; }

    public virtual DbSet<AuditLog> AuditLogs { get; set; }

    public virtual DbSet<Bank> Banks { get; set; }

    public virtual DbSet<Care> Cares { get; set; }

    public virtual DbSet<CarePolicy> CarePolicies { get; set; }

    public virtual DbSet<CareRule> CareRules { get; set; }

    public virtual DbSet<CareType> CareTypes { get; set; }

    public virtual DbSet<ChatPolicy> ChatPolicies { get; set; }

    public virtual DbSet<CompanyBankAccount> CompanyBankAccounts { get; set; }

    public virtual DbSet<Contact> Contacts { get; set; }

    public virtual DbSet<Contract> Contracts { get; set; }

    public virtual DbSet<ContractDetail> ContractDetails { get; set; }

    public virtual DbSet<ContractFile> ContractFiles { get; set; }

    public virtual DbSet<CustomerHealthSnapshot> CustomerHealthSnapshots { get; set; }

    public virtual DbSet<ContractEvent> ContractEvents { get; set; }

    public virtual DbSet<Conversation> Conversations { get; set; }

    public virtual DbSet<Customer> Customers { get; set; }

    public virtual DbSet<CustomerAccount> CustomerAccounts { get; set; }

    public virtual DbSet<CustomerContactPerson> CustomerContactPeople { get; set; }

    public virtual DbSet<CustomerSurvey> CustomerSurveys { get; set; }

    public virtual DbSet<Department> Departments { get; set; }

    public virtual DbSet<Employee> Employees { get; set; }

    public virtual DbSet<Feedback> Feedbacks { get; set; }

    public virtual DbSet<FeedbackHistory> FeedbackHistories { get; set; }

    public virtual DbSet<Invoice> Invoices { get; set; }

    public virtual DbSet<Message> Messages { get; set; }

    public virtual DbSet<Payment> Payments { get; set; }

    public virtual DbSet<ProductService> ProductServices { get; set; }

    public virtual DbSet<Province> Provinces { get; set; }

    public virtual DbSet<ServiceRequest> ServiceRequests { get; set; }

    public virtual DbSet<ServiceType> ServiceTypes { get; set; }

    public virtual DbSet<Setting> Settings { get; set; }

    public virtual DbSet<SlaPolicy> SlaPolicies { get; set; }

    public virtual DbSet<VwCareAlert> VwCareAlerts { get; set; }

    public virtual DbSet<VwCareSchedule> VwCareSchedules { get; set; }

    public virtual DbSet<VwContractDetail> VwContractDetails { get; set; }

    public virtual DbSet<VwContractInfo> VwContractInfos { get; set; }

    public virtual DbSet<VwConversationInbox> VwConversationInboxes { get; set; }

    public virtual DbSet<VwCustomerHealth> VwCustomerHealths { get; set; }

    public virtual DbSet<VwCustomerHealthTrend> VwCustomerHealthTrends { get; set; }

    public virtual DbSet<VwCustomerRevenue> VwCustomerRevenues { get; set; }

    public virtual DbSet<VwEffectiveSetting> VwEffectiveSettings { get; set; }

    public virtual DbSet<VwExpiringContract> VwExpiringContracts { get; set; }

    public virtual DbSet<VwFeedbackSla> VwFeedbackSlas { get; set; }

    public virtual DbSet<VwInteractionHistory> VwInteractionHistories { get; set; }

    public virtual DbSet<VwInvoiceInfo> VwInvoiceInfos { get; set; }

    public virtual DbSet<VwMyCareTask> VwMyCareTasks { get; set; }

    public virtual DbSet<VwNeglectedCustomer> VwNeglectedCustomers { get; set; }

    public virtual DbSet<VwOpenFeedback> VwOpenFeedbacks { get; set; }

    public virtual DbSet<VwPendingSurvey> VwPendingSurveys { get; set; }

    public virtual DbSet<VwSatisfactionScore> VwSatisfactionScores { get; set; }

    public virtual DbSet<VwServiceRequestInfo> VwServiceRequestInfos { get; set; }

    public virtual DbSet<VwSystemSetting> VwSystemSettings { get; set; }

    public virtual DbSet<Ward> Wards { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Account>(entity =>
        {
            entity.HasKey(e => e.AccountId).HasName("PK__ACCOUNT__349DA586B7F1E366");

            entity.ToTable("ACCOUNT", tb => tb.HasTrigger("trg_Account_AuditLog"));

            entity.HasIndex(e => e.Username, "UQ__ACCOUNT__536C85E47B8375F7").IsUnique();

            entity.HasIndex(e => e.EmployeeId, "UQ__ACCOUNT__7AD04FF0ED522BEF").IsUnique();

            entity.Property(e => e.AccountId).HasColumnName("AccountID");
            entity.Property(e => e.EmployeeId).HasColumnName("EmployeeID");
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.PasswordHash)
                .HasMaxLength(255)
                .IsUnicode(false);
            entity.Property(e => e.Role).HasMaxLength(30);
            entity.Property(e => e.Username).HasMaxLength(50);

            entity.HasOne(d => d.Employee).WithOne(p => p.Account)
                .HasForeignKey<Account>(d => d.EmployeeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Account_Employee");
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.HasKey(e => e.LogId).HasName("PK__AUDIT_LO__5E5499A8CD6864B2");

            entity.ToTable("AUDIT_LOG");

            entity.HasIndex(e => e.LogTime, "IDX_AuditLog_LogTime").IsDescending();

            entity.HasIndex(e => new { e.TableName, e.RecordId }, "IDX_AuditLog_Table_Record");

            entity.Property(e => e.LogId).HasColumnName("LogID");
            entity.Property(e => e.Action).HasMaxLength(30);
            entity.Property(e => e.Detail).HasMaxLength(500);
            entity.Property(e => e.EmployeeId).HasColumnName("EmployeeID");
            entity.Property(e => e.LogTime)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysdatetime())");
            entity.Property(e => e.RecordId).HasColumnName("RecordID");
            entity.Property(e => e.TableName).HasMaxLength(50);

            entity.HasOne(d => d.Employee).WithMany(p => p.AuditLogs)
                .HasForeignKey(d => d.EmployeeId)
                .HasConstraintName("FK_AuditLog_Employee");
        });

        modelBuilder.Entity<Bank>(entity =>
        {
            entity.HasKey(e => e.BankBin).HasName("PK__BANK__B7C9FACF38F16CC0");

            entity.ToTable("BANK");

            entity.Property(e => e.BankBin)
                .HasMaxLength(6)
                .IsUnicode(false)
                .IsFixedLength();
            entity.Property(e => e.BankName).HasMaxLength(100);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.ShortName).HasMaxLength(30);
        });

        modelBuilder.Entity<Care>(entity =>
        {
            entity.HasKey(e => e.CareId).HasName("PK__CARE__544993E771F6B829");

            entity.ToTable("CARE", tb =>
                {
                    tb.HasTrigger("trg_Care_ValidateLinks");
                    tb.HasTrigger("trg_Care_ValidateSatisfaction");
                });

            entity.HasIndex(e => new { e.AssignedEmployeeId, e.Status }, "IDX_Care_Assigned");

            entity.HasIndex(e => e.ContractId, "IDX_Care_Contract").HasFilter("([ContractID] IS NOT NULL)");

            entity.HasIndex(e => new { e.CustomerId, e.CareDate }, "IDX_Care_CustomerID_CareDate");

            entity.HasIndex(e => e.EmployeeId, "IDX_Care_EmployeeID");

            entity.HasIndex(e => e.NextAppointmentDate, "IDX_Care_NextAppointmentDate");

            entity.HasIndex(e => new { e.Status, e.ScheduledDate }, "IDX_Care_Status_Scheduled");

            entity.HasIndex(e => new { e.RuleId, e.CustomerId, e.SourceKey }, "UX_Care_RuleEvent")
                .IsUnique()
                .HasFilter("([SourceKey] IS NOT NULL)");

            entity.Property(e => e.CareId).HasColumnName("CareID");
            entity.Property(e => e.AssignedEmployeeId).HasColumnName("AssignedEmployeeID");
            entity.Property(e => e.CancelReason).HasMaxLength(300);
            entity.Property(e => e.CareDate).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.CareType).HasMaxLength(80);
            entity.Property(e => e.ContactPersonId).HasColumnName("ContactPersonID");
            entity.Property(e => e.Content).HasMaxLength(1000);
            entity.Property(e => e.ContractId).HasColumnName("ContractID");
            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.EmployeeId).HasColumnName("EmployeeID");
            entity.Property(e => e.FeedbackId).HasColumnName("FeedbackID");
            entity.Property(e => e.Result).HasMaxLength(200);
            entity.Property(e => e.RuleId).HasColumnName("RuleID");
            entity.Property(e => e.SourceKey).HasMaxLength(100);
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("Done", "DF_Care_Status");

            entity.HasOne(d => d.AssignedEmployee).WithMany(p => p.CareAssignedEmployees)
                .HasForeignKey(d => d.AssignedEmployeeId)
                .HasConstraintName("FK_Care_Assigned");

            entity.HasOne(d => d.CareTypeNavigation).WithMany(p => p.Cares)
                .HasPrincipalKey(p => p.TypeName)
                .HasForeignKey(d => d.CareType)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Care_Type");

            entity.HasOne(d => d.ContactPerson).WithMany(p => p.Cares)
                .HasForeignKey(d => d.ContactPersonId)
                .HasConstraintName("FK_Care_ContactPerson");

            entity.HasOne(d => d.Contract).WithMany(p => p.Cares)
                .HasForeignKey(d => d.ContractId)
                .HasConstraintName("FK_Care_Contract");

            entity.HasOne(d => d.Customer).WithMany(p => p.Cares)
                .HasForeignKey(d => d.CustomerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Care_Customer");

            entity.HasOne(d => d.Employee).WithMany(p => p.CareEmployees)
                .HasForeignKey(d => d.EmployeeId)
                .HasConstraintName("FK_Care_Employee");

            entity.HasOne(d => d.Feedback).WithMany(p => p.Cares)
                .HasForeignKey(d => d.FeedbackId)
                .HasConstraintName("FK_Care_Feedback");

            entity.HasOne(d => d.Rule).WithMany(p => p.Cares)
                .HasForeignKey(d => d.RuleId)
                .HasConstraintName("FK_Care_Rule");
        });

        modelBuilder.Entity<CarePolicy>(entity =>
        {
            entity.HasKey(e => e.Tier).HasName("PK__CARE_POL__8E798A1B733827BD");

            entity.ToTable("CARE_POLICY");

            entity.Property(e => e.Tier).HasMaxLength(50);
        });

        modelBuilder.Entity<CareRule>(entity =>
        {
            entity.HasKey(e => e.RuleId).HasName("PK__CARE_RUL__110458C2C9DED80D");

            entity.ToTable("CARE_RULE");

            entity.HasIndex(e => e.RuleName, "UQ__CARE_RUL__B88BAC0E50050BAD").IsUnique();

            entity.Property(e => e.RuleId).HasColumnName("RuleID");
            entity.Property(e => e.CareType).HasMaxLength(80);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.RuleName).HasMaxLength(100);
            entity.Property(e => e.TierFilter).HasMaxLength(50);
            entity.Property(e => e.TriggerEvent).HasMaxLength(30);

            entity.HasOne(d => d.CareTypeNavigation).WithMany(p => p.CareRules)
                .HasPrincipalKey(p => p.TypeName)
                .HasForeignKey(d => d.CareType)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_CareRule_Type");
        });

        modelBuilder.Entity<CareType>(entity =>
        {
            entity.HasKey(e => e.CareTypeId).HasName("PK__CARE_TYP__53A18794A2712A7F");

            entity.ToTable("CARE_TYPE");

            entity.HasIndex(e => e.TypeName, "UQ__CARE_TYP__D4E7DFA87251FCBA").IsUnique();

            entity.Property(e => e.CareTypeId).HasColumnName("CareTypeID");
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.TypeName).HasMaxLength(80);
        });

        modelBuilder.Entity<ChatPolicy>(entity =>
        {
            entity.HasKey(e => e.PolicyId).HasName("PK__CHAT_POL__2E133944927CC862");

            entity.ToTable("CHAT_POLICY");

            entity.Property(e => e.PolicyId).HasColumnName("PolicyID");
        });

        modelBuilder.Entity<CompanyBankAccount>(entity =>
        {
            entity.HasKey(e => e.AccountId).HasName("PK__COMPANY___349DA586B80B8835");

            entity.ToTable("COMPANY_BANK_ACCOUNT");

            entity.HasIndex(e => new { e.BankBin, e.AccountNumber }, "UQ_CompanyBankAccount").IsUnique();

            entity.HasIndex(e => e.IsDefault, "UX_CompanyBankAccount_Default")
                .IsUnique()
                .HasFilter("([IsDefault]=(1))");

            entity.Property(e => e.AccountId).HasColumnName("AccountID");
            entity.Property(e => e.AccountHolder).HasMaxLength(100);
            entity.Property(e => e.AccountNumber).HasMaxLength(30);
            entity.Property(e => e.BankBin)
                .HasMaxLength(6)
                .IsUnicode(false)
                .IsFixedLength();
            entity.Property(e => e.IsActive).HasDefaultValue(true);

            entity.HasOne(d => d.BankBinNavigation).WithMany(p => p.CompanyBankAccounts)
                .HasForeignKey(d => d.BankBin)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_CompanyBankAccount_Bank");
        });

        modelBuilder.Entity<Contact>(entity =>
        {
            entity.HasKey(e => e.ContactId).HasName("PK__CONTACT__5C6625BBA0A14A38");

            entity.ToTable("CONTACT", tb => tb.HasTrigger("trg_Contact_ValidateLinks"));

            entity.HasIndex(e => e.CareId, "IDX_Contact_Care").HasFilter("([CareID] IS NOT NULL)");

            entity.HasIndex(e => new { e.CustomerId, e.ContactTime }, "IDX_Contact_CustomerID_ContactTime");

            entity.HasIndex(e => e.EmployeeId, "IDX_Contact_EmployeeID");

            entity.HasIndex(e => e.FeedbackId, "IDX_Contact_Feedback").HasFilter("([FeedbackID] IS NOT NULL)");

            entity.Property(e => e.ContactId).HasColumnName("ContactID");
            entity.Property(e => e.CareId).HasColumnName("CareID");
            entity.Property(e => e.Channel).HasMaxLength(50);
            entity.Property(e => e.ContactPersonId).HasColumnName("ContactPersonID");
            entity.Property(e => e.ContactTime)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.Content).HasMaxLength(1000);
            entity.Property(e => e.ContractId).HasColumnName("ContractID");
            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.Direction)
                .HasMaxLength(10)
                .HasDefaultValue("Outbound", "DF_Contact_Direction");
            entity.Property(e => e.EmployeeId).HasColumnName("EmployeeID");
            entity.Property(e => e.FeedbackId).HasColumnName("FeedbackID");
            entity.Property(e => e.Result).HasMaxLength(200);

            entity.HasOne(d => d.Care).WithMany(p => p.Contacts)
                .HasForeignKey(d => d.CareId)
                .HasConstraintName("FK_Contact_Care");

            entity.HasOne(d => d.ContactPerson).WithMany(p => p.Contacts)
                .HasForeignKey(d => d.ContactPersonId)
                .HasConstraintName("FK_Contact_ContactPerson");

            entity.HasOne(d => d.Contract).WithMany(p => p.Contacts)
                .HasForeignKey(d => d.ContractId)
                .HasConstraintName("FK_Contact_Contract");

            entity.HasOne(d => d.Customer).WithMany(p => p.Contacts)
                .HasForeignKey(d => d.CustomerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Contact_Customer");

            entity.HasOne(d => d.Employee).WithMany(p => p.Contacts)
                .HasForeignKey(d => d.EmployeeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Contact_Employee");

            entity.HasOne(d => d.Feedback).WithMany(p => p.Contacts)
                .HasForeignKey(d => d.FeedbackId)
                .HasConstraintName("FK_Contact_Feedback");
        });

        modelBuilder.Entity<Contract>(entity =>
        {
            entity.HasKey(e => e.ContractId).HasName("PK__CONTRACT__C90D3409DC92384F");

            entity.ToTable("CONTRACT", tb =>
                {
                    tb.HasTrigger("trg_Contract_AuditLog");
                    tb.HasTrigger("trg_Contract_UpdateTier");
                });

            entity.HasIndex(e => new { e.CustomerId, e.Status }, "IDX_Contract_CustomerID_Status");

            entity.HasIndex(e => e.EmployeeId, "IDX_Contract_EmployeeID");

            entity.HasIndex(e => e.SignDate, "IDX_Contract_SignDate");

            entity.HasIndex(e => new { e.Status, e.EndDate }, "IDX_Contract_Status_EndDate");

            entity.Property(e => e.ContractId).HasColumnName("ContractID");
            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.EmployeeId).HasColumnName("EmployeeID");
            entity.Property(e => e.Note).HasMaxLength(500);
            entity.Property(e => e.RejectReason).HasMaxLength(500);
            entity.Property(e => e.SignDate).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.Status)
                .HasMaxLength(30)
                .HasDefaultValue("Draft");
            entity.Property(e => e.SubTotal).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TaxAmount).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TotalValue).HasColumnType("decimal(18, 2)");

            entity.HasOne(d => d.Customer).WithMany(p => p.Contracts)
                .HasForeignKey(d => d.CustomerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Contract_Customer");

            entity.HasOne(d => d.Employee).WithMany(p => p.Contracts)
                .HasForeignKey(d => d.EmployeeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Contract_Employee");
        });

        modelBuilder.Entity<ContractDetail>(entity =>
        {
            entity.HasKey(e => new { e.ContractId, e.ProductId }).HasName("PK_ContractDetail");

            entity.ToTable("CONTRACT_DETAIL", tb => tb.HasTrigger("trg_ContractDetail_UpdateTotal"));

            entity.HasIndex(e => e.ProductId, "IDX_ContractDetail_ProductID");

            entity.Property(e => e.ContractId).HasColumnName("ContractID");
            entity.Property(e => e.ProductId).HasColumnName("ProductID");
            entity.Property(e => e.Quantity).HasDefaultValue(1);
            entity.Property(e => e.TaxRate)
                .HasDefaultValue(10m)
                .HasColumnType("decimal(5, 2)");
            entity.Property(e => e.UnitPrice).HasColumnType("decimal(18, 2)");

            entity.HasOne(d => d.Contract).WithMany(p => p.ContractDetails)
                .HasForeignKey(d => d.ContractId)
                .HasConstraintName("FK_ContractDetail_Contract");

            entity.HasOne(d => d.Product).WithMany(p => p.ContractDetails)
                .HasForeignKey(d => d.ProductId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ContractDetail_Product");
        });

        modelBuilder.Entity<ContractEvent>(entity =>
        {
            entity.HasKey(e => e.EventId).HasName("PK__CONTRACT__7944C870305A4F19");

            entity.ToTable("CONTRACT_EVENT");

            entity.HasIndex(e => new { e.ContractId, e.EventTime }, "IDX_ContractEvent_Contract");

            entity.Property(e => e.EventId).HasColumnName("EventID");
            entity.Property(e => e.ActorCustomerId).HasColumnName("ActorCustomerID");
            entity.Property(e => e.ActorEmployeeId).HasColumnName("ActorEmployeeID");
            entity.Property(e => e.ActorType).HasMaxLength(10);
            entity.Property(e => e.ContractId).HasColumnName("ContractID");
            entity.Property(e => e.Detail).HasMaxLength(500);
            entity.Property(e => e.EventTime)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysdatetime())");
            entity.Property(e => e.EventType).HasMaxLength(30);

            entity.HasOne(d => d.ActorCustomer).WithMany(p => p.ContractEvents)
                .HasForeignKey(d => d.ActorCustomerId)
                .HasConstraintName("FK_ContractEvent_Customer");

            entity.HasOne(d => d.ActorEmployee).WithMany(p => p.ContractEvents)
                .HasForeignKey(d => d.ActorEmployeeId)
                .HasConstraintName("FK_ContractEvent_Employee");

            entity.HasOne(d => d.Contract).WithMany(p => p.ContractEvents)
                .HasForeignKey(d => d.ContractId)
                .HasConstraintName("FK_ContractEvent_Contract");
        });

        modelBuilder.Entity<Conversation>(entity =>
        {
            entity.HasKey(e => e.ConversationId).HasName("PK__CONVERSA__C050D897F9BD3DA6");

            entity.ToTable("CONVERSATION");

            entity.HasIndex(e => new { e.AssignedEmployeeId, e.Status }, "IDX_Conversation_Assignee");

            entity.HasIndex(e => new { e.Status, e.LastCustomerMessageTime }, "IDX_Conversation_Status");

            entity.HasIndex(e => e.CustomerId, "UX_Conversation_OpenCustomer")
                .IsUnique()
                .HasFilter("([Status] IN (N'Waiting', N'Open'))");

            entity.Property(e => e.ConversationId).HasColumnName("ConversationID");
            entity.Property(e => e.AssignedEmployeeId).HasColumnName("AssignedEmployeeID");
            entity.Property(e => e.ClosedByEmployeeId).HasColumnName("ClosedByEmployeeID");
            entity.Property(e => e.ClosedTime).HasPrecision(0);
            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.FirstResponseTime).HasPrecision(0);
            entity.Property(e => e.LastCustomerMessageTime).HasPrecision(0);
            entity.Property(e => e.LastMessageTime).HasPrecision(0);
            entity.Property(e => e.OpenedTime)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysdatetime())", "DF_Conversation_Opened");
            entity.Property(e => e.Status)
                .HasMaxLength(10)
                .HasDefaultValue("Waiting", "DF_Conversation_Status");

            entity.HasOne(d => d.AssignedEmployee).WithMany(p => p.ConversationAssignedEmployees)
                .HasForeignKey(d => d.AssignedEmployeeId)
                .HasConstraintName("FK_Conversation_Assignee");

            entity.HasOne(d => d.ClosedByEmployee).WithMany(p => p.ConversationClosedByEmployees)
                .HasForeignKey(d => d.ClosedByEmployeeId)
                .HasConstraintName("FK_Conversation_ClosedBy");

            entity.HasOne(d => d.Customer).WithOne(p => p.Conversation)
                .HasForeignKey<Conversation>(d => d.CustomerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Conversation_Customer");
        });

        modelBuilder.Entity<Customer>(entity =>
        {
            entity.HasKey(e => e.CustomerId).HasName("PK__CUSTOMER__A4AE64B8044513F0");

            entity.ToTable("CUSTOMER", tb =>
                {
                    tb.HasTrigger("trg_Customer_CancelCareOnDeactivate");
                    tb.HasTrigger("trg_Customer_PreventDelete");
                });

            entity.HasIndex(e => e.OwnerEmployeeId, "IDX_Customer_Owner");

            entity.HasIndex(e => e.Email, "UX_Customer_Email")
                .IsUnique()
                .HasFilter("([Email] IS NOT NULL)");

            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.Address).HasMaxLength(255);
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.CustomerName).HasMaxLength(100);
            entity.Property(e => e.CustomerType)
                .HasMaxLength(20)
                .HasDefaultValue("Individual");
            entity.Property(e => e.Email).HasMaxLength(100);
            entity.Property(e => e.Gender).HasMaxLength(10);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.OwnerEmployeeId).HasColumnName("OwnerEmployeeID");
            entity.Property(e => e.Phone).HasMaxLength(15);
            entity.Property(e => e.Source).HasMaxLength(50);
            entity.Property(e => e.Tier)
                .HasMaxLength(50)
                .HasDefaultValue("Standard");

            entity.HasOne(d => d.OwnerEmployee).WithMany(p => p.Customers)
                .HasForeignKey(d => d.OwnerEmployeeId)
                .HasConstraintName("FK_Customer_Owner");

            entity.HasOne(d => d.ProvinceCodeNavigation).WithMany(p => p.Customers)
                .HasForeignKey(d => d.ProvinceCode)
                .HasConstraintName("FK_Customer_Province");

            entity.HasOne(d => d.WardCodeNavigation).WithMany(p => p.Customers)
                .HasForeignKey(d => d.WardCode)
                .HasConstraintName("FK_Customer_Ward");
        });

        modelBuilder.Entity<CustomerAccount>(entity =>
        {
            entity.HasKey(e => e.CustomerAccountId).HasName("PK__CUSTOMER__4212CC6AF12986F1");

            entity.ToTable("CUSTOMER_ACCOUNT");

            entity.HasIndex(e => e.Username, "UQ__CUSTOMER__536C85E433EE3F36").IsUnique();

            entity.HasIndex(e => e.CustomerId, "UQ__CUSTOMER__A4AE64B9FB26F584").IsUnique();

            entity.HasIndex(e => e.Email, "UQ__CUSTOMER__A9D105347E691199").IsUnique();

            entity.Property(e => e.CustomerAccountId).HasColumnName("CustomerAccountID");
            entity.Property(e => e.ApprovedByEmployeeId).HasColumnName("ApprovedByEmployeeID");
            entity.Property(e => e.ApprovedDate).HasColumnType("datetime");
            entity.Property(e => e.CreatedDate)
                .HasDefaultValueSql("(sysdatetime())")
                .HasColumnType("datetime");
            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.Email).HasMaxLength(100);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.LastLoginTime).HasColumnType("datetime");
            entity.Property(e => e.PasswordHash)
                .HasMaxLength(255)
                .IsUnicode(false);
            entity.Property(e => e.RejectReason).HasMaxLength(300);
            entity.Property(e => e.Username).HasMaxLength(50);

            entity.HasOne(d => d.ApprovedByEmployee).WithMany(p => p.CustomerAccounts)
                .HasForeignKey(d => d.ApprovedByEmployeeId)
                .HasConstraintName("FK_CustomerAccount_Employee");

            entity.HasOne(d => d.Customer).WithOne(p => p.CustomerAccount)
                .HasForeignKey<CustomerAccount>(d => d.CustomerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_CustomerAccount_Customer");
        });

        modelBuilder.Entity<CustomerContactPerson>(entity =>
        {
            entity.HasKey(e => e.ContactPersonId).HasName("PK__CUSTOMER__97C702DEE4B17D79");

            entity.ToTable("CUSTOMER_CONTACT_PERSON");

            entity.HasIndex(e => e.CustomerId, "IDX_ContactPerson_Customer");

            entity.HasIndex(e => e.CustomerId, "UX_ContactPerson_Primary")
                .IsUnique()
                .HasFilter("([IsPrimary]=(1))");

            entity.Property(e => e.ContactPersonId).HasColumnName("ContactPersonID");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.Email).HasMaxLength(100);
            entity.Property(e => e.FullName).HasMaxLength(100);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.Phone).HasMaxLength(15);
            entity.Property(e => e.Position).HasMaxLength(100);
            entity.Property(e => e.Role)
                .HasMaxLength(20)
                .HasDefaultValue("Other");

            entity.HasOne(d => d.Customer).WithOne(p => p.CustomerContactPerson)
                .HasForeignKey<CustomerContactPerson>(d => d.CustomerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ContactPerson_Customer");
        });

        modelBuilder.Entity<CustomerSurvey>(entity =>
        {
            entity.HasKey(e => e.SurveyId).HasName("PK__CUSTOMER__A5481F9D45EAEAF2");

            entity.ToTable("CUSTOMER_SURVEY", tb => tb.HasTrigger("trg_Survey_LowScore"));

            entity.HasIndex(e => new { e.CustomerId, e.SubmittedTime }, "IDX_Survey_Customer_Time");

            entity.HasIndex(e => e.CareId, "UX_Survey_Care")
                .IsUnique()
                .HasFilter("([CareID] IS NOT NULL)");

            entity.HasIndex(e => e.FeedbackId, "UX_Survey_Feedback")
                .IsUnique()
                .HasFilter("([FeedbackID] IS NOT NULL)");

            entity.HasIndex(e => e.ServiceRequestId, "UX_Survey_ServiceRequest")
                .IsUnique()
                .HasFilter("([ServiceRequestID] IS NOT NULL)");

            entity.Property(e => e.SurveyId).HasColumnName("SurveyID");
            entity.Property(e => e.CareId).HasColumnName("CareID");
            entity.Property(e => e.Channel)
                .HasMaxLength(10)
                .HasDefaultValue("Portal");
            entity.Property(e => e.Comment).HasMaxLength(500);
            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.FeedbackId).HasColumnName("FeedbackID");
            entity.Property(e => e.ServiceRequestId).HasColumnName("ServiceRequestID");
            entity.Property(e => e.SubmittedByEmployeeId).HasColumnName("SubmittedByEmployeeID");
            entity.Property(e => e.SubmittedTime)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysdatetime())");

            entity.HasOne(d => d.Care).WithOne(p => p.CustomerSurvey)
                .HasForeignKey<CustomerSurvey>(d => d.CareId)
                .HasConstraintName("FK_Survey_Care");

            entity.HasOne(d => d.Customer).WithMany(p => p.CustomerSurveys)
                .HasForeignKey(d => d.CustomerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Survey_Customer");

            entity.HasOne(d => d.Feedback).WithOne(p => p.CustomerSurvey)
                .HasForeignKey<CustomerSurvey>(d => d.FeedbackId)
                .HasConstraintName("FK_Survey_Feedback");

            entity.HasOne(d => d.ServiceRequest).WithOne(p => p.CustomerSurvey)
                .HasForeignKey<CustomerSurvey>(d => d.ServiceRequestId)
                .HasConstraintName("FK_Survey_ServiceRequest");

            entity.HasOne(d => d.SubmittedByEmployee).WithMany(p => p.CustomerSurveys)
                .HasForeignKey(d => d.SubmittedByEmployeeId)
                .HasConstraintName("FK_Survey_Employee");
        });

        modelBuilder.Entity<Department>(entity =>
        {
            entity.HasKey(e => e.DepartmentId).HasName("PK__DEPARTME__B2079BCD7A4123E6");

            entity.ToTable("DEPARTMENT");

            entity.HasIndex(e => e.DepartmentName, "UQ__DEPARTME__D949CC34F15CB5D9").IsUnique();

            entity.Property(e => e.DepartmentId).HasColumnName("DepartmentID");
            entity.Property(e => e.DepartmentName).HasMaxLength(100);
        });

        modelBuilder.Entity<Employee>(entity =>
        {
            entity.HasKey(e => e.EmployeeId).HasName("PK__EMPLOYEE__7AD04FF104EA0748");

            entity.ToTable("EMPLOYEE", tb => tb.HasTrigger("trg_Employee_AuditLog"));

            entity.HasIndex(e => e.DepartmentId, "IDX_Employee_DepartmentID");

            entity.HasIndex(e => e.Phone, "UQ__EMPLOYEE__5C7E359E913A00A4").IsUnique();

            entity.HasIndex(e => e.Email, "UQ__EMPLOYEE__A9D1053439259659").IsUnique();

            entity.HasIndex(e => e.DepartmentId, "UX_Employee_DepartmentManager")
                .IsUnique()
                .HasFilter("([Position]=N'Manager')");

            entity.Property(e => e.EmployeeId).HasColumnName("EmployeeID");
            entity.Property(e => e.DepartmentId).HasColumnName("DepartmentID");
            entity.Property(e => e.Email).HasMaxLength(100);
            entity.Property(e => e.FullName).HasMaxLength(100);
            entity.Property(e => e.Gender).HasMaxLength(10);
            entity.Property(e => e.Phone).HasMaxLength(15);
            entity.Property(e => e.Position).HasMaxLength(50);

            entity.HasOne(d => d.Department).WithOne(p => p.Employee)
                .HasForeignKey<Employee>(d => d.DepartmentId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Employee_Department");
        });

        modelBuilder.Entity<Feedback>(entity =>
        {
            entity.HasKey(e => e.FeedbackId).HasName("PK__FEEDBACK__6A4BEDF686A08C51");

            entity.ToTable("FEEDBACK", tb =>
                {
                    tb.HasTrigger("trg_Feedback_AuditLog");
                    tb.HasTrigger("trg_Feedback_FillResolvedDate");
                    tb.HasTrigger("trg_Feedback_History");
                    tb.HasTrigger("trg_Feedback_SetDueBySLA");
                });

            entity.HasIndex(e => e.CustomerId, "IDX_Feedback_CustomerID");

            entity.HasIndex(e => e.EmployeeId, "IDX_Feedback_EmployeeID");

            entity.HasIndex(e => e.ServiceRequestId, "IDX_Feedback_ServiceRequest");

            entity.HasIndex(e => e.FeedbackStatus, "IDX_Feedback_Status");

            entity.Property(e => e.FeedbackId).HasColumnName("FeedbackID");
            entity.Property(e => e.Channel).HasMaxLength(20);
            entity.Property(e => e.Content).HasMaxLength(2000);
            entity.Property(e => e.CreatedTime)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.EmployeeId).HasColumnName("EmployeeID");
            entity.Property(e => e.FeedbackStatus)
                .HasMaxLength(50)
                .HasDefaultValue("New");
            entity.Property(e => e.FeedbackType).HasMaxLength(50);
            entity.Property(e => e.FirstResponseTime).HasColumnType("datetime");
            entity.Property(e => e.Note).HasMaxLength(500);
            entity.Property(e => e.Priority).HasDefaultValue((byte)2);
            entity.Property(e => e.ServiceRequestId).HasColumnName("ServiceRequestID");

            entity.HasOne(d => d.Customer).WithMany(p => p.Feedbacks)
                .HasForeignKey(d => d.CustomerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Feedback_Customer");

            entity.HasOne(d => d.Employee).WithMany(p => p.Feedbacks)
                .HasForeignKey(d => d.EmployeeId)
                .HasConstraintName("FK_Feedback_Employee");

            entity.HasOne(d => d.PriorityNavigation).WithMany(p => p.Feedbacks)
                .HasForeignKey(d => d.Priority)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Feedback_Sla");

            entity.HasOne(d => d.ServiceRequest).WithMany(p => p.Feedbacks)
                .HasForeignKey(d => d.ServiceRequestId)
                .HasConstraintName("FK_Feedback_ServiceRequest");
        });

        modelBuilder.Entity<FeedbackHistory>(entity =>
        {
            entity.HasKey(e => e.HistoryId).HasName("PK__FEEDBACK__4D7B4ADDC0ED150E");

            entity.ToTable("FEEDBACK_HISTORY");

            entity.HasIndex(e => new { e.FeedbackId, e.ChangedTime }, "IDX_FeedbackHistory_Feedback");

            entity.Property(e => e.HistoryId).HasColumnName("HistoryID");
            entity.Property(e => e.ChangedByEmployeeId).HasColumnName("ChangedByEmployeeID");
            entity.Property(e => e.ChangedTime)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysdatetime())");
            entity.Property(e => e.FeedbackId).HasColumnName("FeedbackID");
            entity.Property(e => e.NewEmployeeId).HasColumnName("NewEmployeeID");
            entity.Property(e => e.NewStatus).HasMaxLength(50);
            entity.Property(e => e.Note).HasMaxLength(500);
            entity.Property(e => e.OldEmployeeId).HasColumnName("OldEmployeeID");
            entity.Property(e => e.OldStatus).HasMaxLength(50);

            entity.HasOne(d => d.ChangedByEmployee).WithMany(p => p.FeedbackHistories)
                .HasForeignKey(d => d.ChangedByEmployeeId)
                .HasConstraintName("FK_FeedbackHistory_Changer");

            entity.HasOne(d => d.Feedback).WithMany(p => p.FeedbackHistories)
                .HasForeignKey(d => d.FeedbackId)
                .HasConstraintName("FK_FeedbackHistory_Feedback");
        });

        modelBuilder.Entity<Invoice>(entity =>
        {
            entity.HasKey(e => e.InvoiceId).HasName("PK__INVOICE__D796AAD591DE94AD");

            entity.ToTable("INVOICE");

            entity.HasIndex(e => e.ContractId, "IDX_Invoice_Contract");

            entity.HasIndex(e => e.InvoiceNo, "UQ__INVOICE__D796B22744B1DA65").IsUnique();

            entity.HasIndex(e => e.ContractId, "UX_Invoice_OpenContract")
                .IsUnique()
                .HasFilter("([Status]=N'Issued')");

            entity.Property(e => e.InvoiceId).HasColumnName("InvoiceID");
            entity.Property(e => e.ContractId).HasColumnName("ContractID");
            entity.Property(e => e.InvoiceNo).HasMaxLength(30);
            entity.Property(e => e.IssuedByEmployeeId).HasColumnName("IssuedByEmployeeID");
            entity.Property(e => e.IssuedDate).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.Note).HasMaxLength(500);
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("Issued");
            entity.Property(e => e.SubTotal).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TaxAmount).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TotalAmount).HasColumnType("decimal(18, 2)");

            entity.HasOne(d => d.Contract).WithOne(p => p.Invoice)
                .HasForeignKey<Invoice>(d => d.ContractId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Invoice_Contract");

            entity.HasOne(d => d.IssuedByEmployee).WithMany(p => p.Invoices)
                .HasForeignKey(d => d.IssuedByEmployeeId)
                .HasConstraintName("FK_Invoice_Employee");
        });

        modelBuilder.Entity<Message>(entity =>
        {
            entity.HasKey(e => e.MessageId).HasName("PK__MESSAGE__C87C037CA7625172");

            entity.ToTable("MESSAGE", tb => tb.HasTrigger("trg_Message_Validate"));

            entity.HasIndex(e => new { e.ConversationId, e.MessageId }, "IDX_Message_Conversation");

            entity.Property(e => e.MessageId).HasColumnName("MessageID");
            entity.Property(e => e.Body).HasMaxLength(2000);
            entity.Property(e => e.ConversationId).HasColumnName("ConversationID");
            entity.Property(e => e.ReadTime).HasPrecision(0);
            entity.Property(e => e.SenderCustomerId).HasColumnName("SenderCustomerID");
            entity.Property(e => e.SenderEmployeeId).HasColumnName("SenderEmployeeID");
            entity.Property(e => e.SenderType).HasMaxLength(10);
            entity.Property(e => e.SentTime)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysdatetime())", "DF_Message_Sent");

            entity.HasOne(d => d.Conversation).WithMany(p => p.Messages)
                .HasForeignKey(d => d.ConversationId)
                .HasConstraintName("FK_Message_Conversation");

            entity.HasOne(d => d.SenderCustomer).WithMany(p => p.Messages)
                .HasForeignKey(d => d.SenderCustomerId)
                .HasConstraintName("FK_Message_Customer");

            entity.HasOne(d => d.SenderEmployee).WithMany(p => p.Messages)
                .HasForeignKey(d => d.SenderEmployeeId)
                .HasConstraintName("FK_Message_Employee");
        });

        modelBuilder.Entity<Payment>(entity =>
        {
            entity.HasKey(e => e.PaymentId).HasName("PK__PAYMENT__9B556A588384A0EE");

            entity.ToTable("PAYMENT");

            entity.HasIndex(e => e.InvoiceId, "IDX_Payment_Invoice");

            entity.Property(e => e.PaymentId).HasColumnName("PaymentID");
            entity.Property(e => e.Amount).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.ConfirmedByEmployeeId).HasColumnName("ConfirmedByEmployeeID");
            entity.Property(e => e.ConfirmedTime).HasColumnType("datetime");
            entity.Property(e => e.InvoiceId).HasColumnName("InvoiceID");
            entity.Property(e => e.Method)
                .HasMaxLength(20)
                .HasDefaultValue("BankTransfer");
            entity.Property(e => e.ProofFileName).HasMaxLength(200);
            entity.Property(e => e.ProofFilePath).HasMaxLength(300);
            entity.Property(e => e.Reference).HasMaxLength(100);
            entity.Property(e => e.RejectReason).HasMaxLength(300);
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("Submitted");
            entity.Property(e => e.SubmittedTime)
                .HasDefaultValueSql("(sysdatetime())")
                .HasColumnType("datetime");

            entity.HasOne(d => d.ConfirmedByEmployee).WithMany(p => p.Payments)
                .HasForeignKey(d => d.ConfirmedByEmployeeId)
                .HasConstraintName("FK_Payment_Employee");

            entity.HasOne(d => d.Invoice).WithMany(p => p.Payments)
                .HasForeignKey(d => d.InvoiceId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Payment_Invoice");
        });

        modelBuilder.Entity<ProductService>(entity =>
        {
            entity.HasKey(e => e.ProductId).HasName("PK__PRODUCT___B40CC6ED1AD1084C");

            entity.ToTable("PRODUCT_SERVICE", tb => tb.HasTrigger("trg_Product_AuditLog"));

            entity.HasIndex(e => e.ProductName, "UQ__PRODUCT___DD5A978A6EF938F9").IsUnique();

            entity.Property(e => e.ProductId).HasColumnName("ProductID");
            entity.Property(e => e.Description).HasMaxLength(500);
            entity.Property(e => e.ProductName).HasMaxLength(150);
            entity.Property(e => e.ProductType).HasMaxLength(50);
            entity.Property(e => e.TaxRate)
                .HasDefaultValue(10m)
                .HasColumnType("decimal(5, 2)");
            entity.Property(e => e.UnitPrice).HasColumnType("decimal(18, 2)");
        });

        modelBuilder.Entity<Province>(entity =>
        {
            entity.HasKey(e => e.ProvinceCode).HasName("PK__PROVINCE__11D9FAD467728863");

            entity.ToTable("PROVINCE");

            entity.Property(e => e.ProvinceCode).ValueGeneratedNever();
            entity.Property(e => e.DivisionType).HasMaxLength(50);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.ProvinceName).HasMaxLength(100);
        });

        modelBuilder.Entity<ServiceRequest>(entity =>
        {
            entity.HasKey(e => e.RequestId).HasName("PK__SERVICE___33A8519AD1B7E709");

            entity.ToTable("SERVICE_REQUEST");

            entity.HasIndex(e => new { e.CustomerId, e.CreatedTime }, "IDX_ServiceRequest_Customer").IsDescending(false, true);

            entity.HasIndex(e => e.AssignedEmployeeId, "IDX_ServiceRequest_Employee");

            entity.HasIndex(e => e.Status, "IDX_ServiceRequest_Status");

            entity.Property(e => e.RequestId).HasColumnName("RequestID");
            entity.Property(e => e.AssignedEmployeeId).HasColumnName("AssignedEmployeeID");
            entity.Property(e => e.Content).HasMaxLength(2000);
            entity.Property(e => e.ContractId).HasColumnName("ContractID");
            entity.Property(e => e.CreatedTime)
                .HasDefaultValueSql("(sysdatetime())")
                .HasColumnType("datetime");
            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.Priority).HasDefaultValue((byte)2);
            entity.Property(e => e.Response).HasMaxLength(1000);
            entity.Property(e => e.ServiceTypeId).HasColumnName("ServiceTypeID");
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("New");
            entity.Property(e => e.Title).HasMaxLength(200);

            entity.HasOne(d => d.AssignedEmployee).WithMany(p => p.ServiceRequests)
                .HasForeignKey(d => d.AssignedEmployeeId)
                .HasConstraintName("FK_ServiceRequest_Employee");

            entity.HasOne(d => d.Contract).WithMany(p => p.ServiceRequests)
                .HasForeignKey(d => d.ContractId)
                .HasConstraintName("FK_ServiceRequest_Contract");

            entity.HasOne(d => d.Customer).WithMany(p => p.ServiceRequests)
                .HasForeignKey(d => d.CustomerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ServiceRequest_Customer");

            entity.HasOne(d => d.ServiceType).WithMany(p => p.ServiceRequests)
                .HasForeignKey(d => d.ServiceTypeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ServiceRequest_Type");
        });

        modelBuilder.Entity<ServiceType>(entity =>
        {
            entity.HasKey(e => e.ServiceTypeId).HasName("PK__SERVICE___8ADFAA0C0FD8AB59");

            entity.ToTable("SERVICE_TYPE");

            entity.HasIndex(e => e.TypeName, "UQ__SERVICE___D4E7DFA80B96BA56").IsUnique();

            entity.Property(e => e.ServiceTypeId).HasColumnName("ServiceTypeID");
            entity.Property(e => e.Description).HasMaxLength(300);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.TypeName).HasMaxLength(100);
        });

        modelBuilder.Entity<Setting>(entity =>
        {
            entity.HasKey(e => e.SettingId).HasName("PK__SETTINGS__54372AFD6A21DB9C");

            entity.ToTable("SETTINGS");

            entity.HasIndex(e => new { e.EmployeeId, e.SettingKey }, "UQ_Settings_Scope").IsUnique();

            entity.Property(e => e.SettingId).HasColumnName("SettingID");
            entity.Property(e => e.Category)
                .HasMaxLength(30)
                .IsUnicode(false);
            entity.Property(e => e.DataType)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.Description).HasMaxLength(300);
            entity.Property(e => e.EmployeeId).HasColumnName("EmployeeID");
            entity.Property(e => e.SettingKey).HasMaxLength(50);
            entity.Property(e => e.SettingValue).HasMaxLength(100);
            entity.Property(e => e.UpdatedDate)
                .HasDefaultValueSql("(sysdatetime())")
                .HasColumnType("datetime");

            entity.HasOne(d => d.Employee).WithMany(p => p.Settings)
                .HasForeignKey(d => d.EmployeeId)
                .HasConstraintName("FK_Settings_Employee");
        });

        modelBuilder.Entity<SlaPolicy>(entity =>
        {
            entity.HasKey(e => e.Priority).HasName("PK__SLA_POLI__534DF97A571DB503");

            entity.ToTable("SLA_POLICY");
        });

        modelBuilder.Entity<VwCareAlert>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_CareAlerts");

            entity.Property(e => e.AlertType).HasMaxLength(15);
            entity.Property(e => e.EmployeeId).HasColumnName("EmployeeID");
            entity.Property(e => e.RefId).HasColumnName("RefID");
            entity.Property(e => e.RefTable).HasMaxLength(8);
        });

        modelBuilder.Entity<VwCareSchedule>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_CareSchedule");

            entity.Property(e => e.CareId).HasColumnName("CareID");
            entity.Property(e => e.CareType).HasMaxLength(80);
            entity.Property(e => e.Content).HasMaxLength(1000);
            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.CustomerName).HasMaxLength(100);
            entity.Property(e => e.EmployeeId).HasColumnName("EmployeeID");
            entity.Property(e => e.FullName).HasMaxLength(100);
            entity.Property(e => e.Phone).HasMaxLength(15);
            entity.Property(e => e.ScheduleStatus).HasMaxLength(8);
        });

        modelBuilder.Entity<VwContractDetail>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_ContractDetail");

            entity.Property(e => e.ContractId).HasColumnName("ContractID");
            entity.Property(e => e.LineSubTotal).HasColumnType("decimal(29, 2)");
            entity.Property(e => e.LineTaxAmount).HasColumnType("numeric(38, 6)");
            entity.Property(e => e.LineTotal).HasColumnType("numeric(38, 6)");
            entity.Property(e => e.ProductId).HasColumnName("ProductID");
            entity.Property(e => e.ProductName).HasMaxLength(150);
            entity.Property(e => e.ProductType).HasMaxLength(50);
            entity.Property(e => e.TaxRate).HasColumnType("decimal(5, 2)");
            entity.Property(e => e.UnitPrice).HasColumnType("decimal(18, 2)");
        });

        modelBuilder.Entity<VwContractInfo>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_ContractInfo");

            entity.Property(e => e.ContractId).HasColumnName("ContractID");
            entity.Property(e => e.CustomerEmail).HasMaxLength(100);
            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.CustomerName).HasMaxLength(100);
            entity.Property(e => e.DepartmentName).HasMaxLength(100);
            entity.Property(e => e.EmployeeId).HasColumnName("EmployeeID");
            entity.Property(e => e.FullName).HasMaxLength(100);
            entity.Property(e => e.Note).HasMaxLength(500);
            entity.Property(e => e.RejectReason).HasMaxLength(500);
            entity.Property(e => e.Status).HasMaxLength(30);
            entity.Property(e => e.SubTotal).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TaxAmount).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TotalValue).HasColumnType("decimal(18, 2)");
        });

        modelBuilder.Entity<VwConversationInbox>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_ConversationInbox");

            entity.Property(e => e.AssignedEmployeeId).HasColumnName("AssignedEmployeeID");
            entity.Property(e => e.AssignedName).HasMaxLength(100);
            entity.Property(e => e.ClosedTime).HasPrecision(0);
            entity.Property(e => e.ConversationId).HasColumnName("ConversationID");
            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.CustomerName).HasMaxLength(100);
            entity.Property(e => e.FirstResponseTime).HasPrecision(0);
            entity.Property(e => e.LastCustomerMessageTime).HasPrecision(0);
            entity.Property(e => e.LastMessagePreview).HasMaxLength(80);
            entity.Property(e => e.LastMessageTime).HasPrecision(0);
            entity.Property(e => e.LastSenderType).HasMaxLength(10);
            entity.Property(e => e.OpenedTime).HasPrecision(0);
            entity.Property(e => e.OwnerEmployeeId).HasColumnName("OwnerEmployeeID");
            entity.Property(e => e.OwnerName).HasMaxLength(100);
            entity.Property(e => e.Phone).HasMaxLength(15);
            entity.Property(e => e.Status).HasMaxLength(10);
            entity.Property(e => e.Tier).HasMaxLength(50);
        });

        modelBuilder.Entity<VwCustomerHealth>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_CustomerHealth");

            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.CustomerName).HasMaxLength(100);
            entity.Property(e => e.HealthStatus).HasMaxLength(6);
            entity.Property(e => e.OwnerEmployeeId).HasColumnName("OwnerEmployeeID");
            entity.Property(e => e.Tier).HasMaxLength(50);
        });

        modelBuilder.Entity<VwCustomerRevenue>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_CustomerRevenue");

            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.CustomerName).HasMaxLength(100);
            entity.Property(e => e.CustomerType).HasMaxLength(20);
            entity.Property(e => e.OwnerEmployeeId).HasColumnName("OwnerEmployeeID");
            entity.Property(e => e.Tier).HasMaxLength(50);
            entity.Property(e => e.TotalSubTotal).HasColumnType("decimal(38, 2)");
            entity.Property(e => e.TotalTax).HasColumnType("decimal(38, 2)");
            entity.Property(e => e.TotalValue).HasColumnType("decimal(38, 2)");
        });

        modelBuilder.Entity<VwEffectiveSetting>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_EffectiveSettings");

            entity.Property(e => e.Category)
                .HasMaxLength(30)
                .IsUnicode(false);
            entity.Property(e => e.DataType)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.DepartmentId).HasColumnName("DepartmentID");
            entity.Property(e => e.Description).HasMaxLength(300);
            entity.Property(e => e.EmployeeId).HasColumnName("EmployeeID");
            entity.Property(e => e.FullName).HasMaxLength(100);
            entity.Property(e => e.SettingKey).HasMaxLength(50);
            entity.Property(e => e.SettingValue).HasMaxLength(100);
            entity.Property(e => e.UpdatedDate).HasColumnType("datetime");
        });

        modelBuilder.Entity<VwExpiringContract>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_ExpiringContract");

            entity.Property(e => e.ContractId).HasColumnName("ContractID");
            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.CustomerName).HasMaxLength(100);
            entity.Property(e => e.EmployeeId).HasColumnName("EmployeeID");
            entity.Property(e => e.FullName).HasMaxLength(100);
            entity.Property(e => e.Phone).HasMaxLength(15);
            entity.Property(e => e.TotalValue).HasColumnType("decimal(18, 2)");
        });

        modelBuilder.Entity<VwFeedbackSla>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_FeedbackSla");

            entity.Property(e => e.CreatedTime).HasColumnType("datetime");
            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.CustomerName).HasMaxLength(100);
            entity.Property(e => e.EmployeeId).HasColumnName("EmployeeID");
            entity.Property(e => e.FeedbackId).HasColumnName("FeedbackID");
            entity.Property(e => e.FeedbackStatus).HasMaxLength(50);
            entity.Property(e => e.FirstResponseDueTime).HasColumnType("datetime");
            entity.Property(e => e.FirstResponseTime).HasColumnType("datetime");
            entity.Property(e => e.FullName).HasMaxLength(100);
        });

        modelBuilder.Entity<VwInteractionHistory>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_InteractionHistory");

            entity.Property(e => e.Category).HasMaxLength(14);
            entity.Property(e => e.Content).HasMaxLength(2000);
            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.EmployeeId).HasColumnName("EmployeeID");
            entity.Property(e => e.FullName).HasMaxLength(100);
            entity.Property(e => e.LogTime).HasColumnType("datetime");
            entity.Property(e => e.Result).HasMaxLength(200);
            entity.Property(e => e.SubType).HasMaxLength(100);
        });

        modelBuilder.Entity<VwInvoiceInfo>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_InvoiceInfo");

            entity.Property(e => e.ContractId).HasColumnName("ContractID");
            entity.Property(e => e.CustomerEmail).HasMaxLength(100);
            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.CustomerName).HasMaxLength(100);
            entity.Property(e => e.InvoiceId).HasColumnName("InvoiceID");
            entity.Property(e => e.InvoiceNo).HasMaxLength(30);
            entity.Property(e => e.IssuedByEmployeeId).HasColumnName("IssuedByEmployeeID");
            entity.Property(e => e.Note).HasMaxLength(500);
            entity.Property(e => e.PaymentId).HasColumnName("PaymentID");
            entity.Property(e => e.PaymentStatus).HasMaxLength(20);
            entity.Property(e => e.ProofFileName).HasMaxLength(200);
            entity.Property(e => e.RejectReason).HasMaxLength(300);
            entity.Property(e => e.Status).HasMaxLength(20);
            entity.Property(e => e.SubTotal).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.SubmittedTime).HasColumnType("datetime");
            entity.Property(e => e.TaxAmount).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TotalAmount).HasColumnType("decimal(18, 2)");
        });

        modelBuilder.Entity<VwMyCareTask>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_MyCareTasks");

            entity.Property(e => e.AssignedEmployeeId).HasColumnName("AssignedEmployeeID");
            entity.Property(e => e.AssignedName).HasMaxLength(100);
            entity.Property(e => e.CareId).HasColumnName("CareID");
            entity.Property(e => e.CareType).HasMaxLength(80);
            entity.Property(e => e.ContactPersonId).HasColumnName("ContactPersonID");
            entity.Property(e => e.ContactPersonName).HasMaxLength(100);
            entity.Property(e => e.Content).HasMaxLength(1000);
            entity.Property(e => e.ContractId).HasColumnName("ContractID");
            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.CustomerName).HasMaxLength(100);
            entity.Property(e => e.FeedbackId).HasColumnName("FeedbackID");
            entity.Property(e => e.Phone).HasMaxLength(15);
            entity.Property(e => e.RuleId).HasColumnName("RuleID");
            entity.Property(e => e.RuleName).HasMaxLength(100);
            entity.Property(e => e.ScheduleStatus).HasMaxLength(8);
            entity.Property(e => e.Tier).HasMaxLength(50);
        });

        modelBuilder.Entity<VwNeglectedCustomer>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_NeglectedCustomers");

            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.CustomerName).HasMaxLength(100);
            entity.Property(e => e.OwnerEmployeeId).HasColumnName("OwnerEmployeeID");
            entity.Property(e => e.OwnerName).HasMaxLength(100);
            entity.Property(e => e.Phone).HasMaxLength(15);
            entity.Property(e => e.Tier).HasMaxLength(50);
        });

        modelBuilder.Entity<VwOpenFeedback>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_OpenFeedback");

            entity.Property(e => e.Content).HasMaxLength(2000);
            entity.Property(e => e.CreatedTime).HasColumnType("datetime");
            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.CustomerName).HasMaxLength(100);
            entity.Property(e => e.EmployeeId).HasColumnName("EmployeeID");
            entity.Property(e => e.FeedbackId).HasColumnName("FeedbackID");
            entity.Property(e => e.FeedbackStatus).HasMaxLength(50);
            entity.Property(e => e.FeedbackType).HasMaxLength(50);
            entity.Property(e => e.FullName).HasMaxLength(100);
            entity.Property(e => e.PriorityName).HasMaxLength(6);
            entity.Property(e => e.ServiceRequestId).HasColumnName("ServiceRequestID");
            entity.Property(e => e.ServiceRequestTitle).HasMaxLength(200);
        });

        modelBuilder.Entity<VwPendingSurvey>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_PendingSurvey");

            entity.Property(e => e.CareId).HasColumnName("CareID");
            entity.Property(e => e.CareType).HasMaxLength(80);
            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.CustomerName).HasMaxLength(100);
            entity.Property(e => e.Email).HasMaxLength(100);
            entity.Property(e => e.EmployeeId).HasColumnName("EmployeeID");
            entity.Property(e => e.EmployeeName).HasMaxLength(100);
        });

        modelBuilder.Entity<VwSatisfactionScore>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_SatisfactionScores");

            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.EmployeeId).HasColumnName("EmployeeID");
            entity.Property(e => e.Source).HasMaxLength(6);
        });

        modelBuilder.Entity<VwServiceRequestInfo>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_ServiceRequestInfo");

            entity.Property(e => e.AssignedEmployeeId).HasColumnName("AssignedEmployeeID");
            entity.Property(e => e.AssigneeName).HasMaxLength(100);
            entity.Property(e => e.Content).HasMaxLength(2000);
            entity.Property(e => e.ContractId).HasColumnName("ContractID");
            entity.Property(e => e.CreatedTime).HasColumnType("datetime");
            entity.Property(e => e.CustomerId).HasColumnName("CustomerID");
            entity.Property(e => e.CustomerName).HasMaxLength(100);
            entity.Property(e => e.RequestId).HasColumnName("RequestID");
            entity.Property(e => e.Response).HasMaxLength(1000);
            entity.Property(e => e.ServiceTypeId).HasColumnName("ServiceTypeID");
            entity.Property(e => e.Status).HasMaxLength(20);
            entity.Property(e => e.Title).HasMaxLength(200);
            entity.Property(e => e.TypeName).HasMaxLength(100);
        });

        modelBuilder.Entity<VwSystemSetting>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_SystemSettings");

            entity.Property(e => e.Category)
                .HasMaxLength(30)
                .IsUnicode(false);
            entity.Property(e => e.DataType)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.Description).HasMaxLength(300);
            entity.Property(e => e.SettingKey).HasMaxLength(50);
            entity.Property(e => e.SettingValue).HasMaxLength(100);
            entity.Property(e => e.UpdatedDate).HasColumnType("datetime");
        });

        modelBuilder.Entity<Ward>(entity =>
        {
            entity.HasKey(e => e.WardCode).HasName("PK__WARD__1A7FBFF12DEA82C8");

            entity.ToTable("WARD");

            entity.HasIndex(e => e.ProvinceCode, "IX_Ward_Province");

            entity.Property(e => e.WardCode).ValueGeneratedNever();
            entity.Property(e => e.DivisionType).HasMaxLength(50);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.WardName).HasMaxLength(100);

            entity.HasOne(d => d.ProvinceCodeNavigation).WithMany(p => p.Wards)
                .HasForeignKey(d => d.ProvinceCode)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Ward_Province");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
