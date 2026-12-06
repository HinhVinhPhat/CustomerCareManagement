using CcmWeb.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace CcmWeb.Models.EF;

/// <summary>
/// Everything that the scaffold would overwrite on the next run lives here instead of in
/// <c>ApplicationDbContext.cs</c>. See the ccm-mvc-architecture skill.
/// </summary>
public partial class ApplicationDbContext
{
    /// <summary>
    /// Connection of the project database exactly as it looks in SQL Server Management Studio:
    /// instance <c>localhost\SQLEXPRESS</c>, Windows Authentication, database <c>CustomerCareDB</c>
    /// (created by <c>database/01</c>-<c>04</c>). The running application reaches the same database
    /// through the <c>ConnectionStrings:DefaultConnection</c> setting (User Secrets) and signs in as
    /// <c>app_ccm</c>; this constant is what EF uses when the context is built without options, for
    /// example from a scratch console, a script or a design-time tool.
    /// </summary>
    public const string FallbackConnectionString =
        @"Server=localhost\SQLEXPRESS;Database=CustomerCareDB;Trusted_Connection=True;TrustServerCertificate=True";

    /// <summary>
    /// Parameterless constructor, needed when the context is built without options so that
    /// <see cref="OnConfiguring"/> can apply <see cref="FallbackConnectionString"/>.
    /// </summary>
    public ApplicationDbContext()
    {
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        // Dependency injection already configured the provider for the web application, so never
        // overwrite it; only help when nothing else did.
        if (optionsBuilder.IsConfigured)
        {
            return;
        }

        optionsBuilder.UseSqlServer(FallbackConnectionString);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        // These four tables have triggers. SQL Server rejects OUTPUT (without INTO) on such a
        // table, which is what EF sends by default, so it must be turned off or every
        // SaveChanges fails with error 334.
        modelBuilder.Entity<Contract>().ToTable(tb => tb.UseSqlOutputClause(false));
        modelBuilder.Entity<ContractDetail>().ToTable(tb => tb.UseSqlOutputClause(false));
        modelBuilder.Entity<Customer>().ToTable(tb => tb.UseSqlOutputClause(false));
        modelBuilder.Entity<Feedback>().ToTable(tb => tb.UseSqlOutputClause(false));

        // M06 gave these three tables an audit trigger as well, so the same rule applies to them.
        modelBuilder.Entity<ProductService>().ToTable(tb => tb.UseSqlOutputClause(false));
        modelBuilder.Entity<Employee>().ToTable(tb => tb.UseSqlOutputClause(false));
        modelBuilder.Entity<Account>().ToTable(tb => tb.UseSqlOutputClause(false));

        // M09 added a validation trigger on CARE (satisfaction score only for survey types).
        modelBuilder.Entity<Care>().ToTable(tb => tb.UseSqlOutputClause(false));

        // M12 added trg_Message_Validate on MESSAGE (closed conversation, foreign customer).
        modelBuilder.Entity<Message>().ToTable(tb => tb.UseSqlOutputClause(false));

        // M14 (file 07) added a validation trigger on CONTACT and the low-score trigger on
        // CUSTOMER_SURVEY; both must be written without OUTPUT.
        modelBuilder.Entity<Contact>().ToTable(tb => tb.UseSqlOutputClause(false));
        modelBuilder.Entity<CustomerSurvey>().ToTable(tb => tb.UseSqlOutputClause(false));

        // M15 (file 08). The scaffold has not been run for these three objects yet, so their mapping
        // lives here. CONTRACT_FILE and CUSTOMER_HEALTH_SNAPSHOT have no trigger, so EF keeps OUTPUT
        // on them; the trend is a view and is read only.
        modelBuilder.Entity<ContractFile>(entity =>
        {
            entity.ToTable("CONTRACT_FILE");
            entity.HasKey(e => e.FileId).HasName("PK_ContractFile");

            entity.Property(e => e.FileName).HasMaxLength(255);
            entity.Property(e => e.ContentType).HasMaxLength(120);

            entity.HasOne(d => d.Contract)
                .WithMany()
                .HasForeignKey(d => d.ContractId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_ContractFile_Contract");

            entity.HasOne(d => d.UploadedByEmployee)
                .WithMany()
                .HasForeignKey(d => d.UploadedByEmployeeId)
                .HasConstraintName("FK_ContractFile_Employee");
        });

        modelBuilder.Entity<CustomerHealthSnapshot>(entity =>
        {
            entity.ToTable("CUSTOMER_HEALTH_SNAPSHOT");
            entity.HasKey(e => e.SnapshotId).HasName("PK_CustomerHealthSnapshot");

            entity.HasIndex(e => new { e.CustomerId, e.SnapshotDate })
                .IsUnique()
                .HasDatabaseName("UQ_CustomerHealthSnapshot_Day");

            entity.Property(e => e.HealthStatus).HasMaxLength(20);

            entity.HasOne(d => d.Customer)
                .WithMany()
                .HasForeignKey(d => d.CustomerId)
                .HasConstraintName("FK_CustomerHealthSnapshot_Customer");
        });

        modelBuilder.Entity<VwCustomerHealthTrend>(entity =>
        {
            entity.HasNoKey().ToView("vw_CustomerHealthTrend");
        });
    }
}
