using ExpenseTracker.Application.Services;
using ExpenseTracker.Domain.Household;
using ExpenseTracker.Domain.Organizations;
using ExpenseTracker.Domain.Plans;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Infrastructure.Persistence;

/// <summary>What all organizations share: the list of them, and the keys their sign-ins and secrets use. Kept in the first one's database.</summary>
public sealed class DirectoryDbContext(DbContextOptions<DirectoryDbContext> options) : DbContext(options), IDataProtectionKeyContext
{
    public const string Schema = "directory";

    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<Plan> Plans => Set<Plan>();
    public DbSet<OrganizationPlan> OrganizationPlans => Set<OrganizationPlan>();
    public DbSet<PlanPayment> PlanPayments => Set<PlanPayment>();
    public DbSet<PlanSlip> PlanSlips => Set<PlanSlip>();
    public DbSet<BillingSettings> BillingSettings => Set<BillingSettings>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema(Schema);
        b.Entity<Organization>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(Branding.MaxNameLength).UseCollation("Latin1_General_100_CI_AS_SC");
            e.HasIndex(x => x.Name).IsUnique();
            e.Property(x => x.DatabaseName).HasMaxLength(128);
            e.HasIndex(x => x.DatabaseName).IsUnique();
            e.HasData(new { Id = Organization.FirstId, Name = Organization.FirstName, DatabaseName = "", CreatedOn = new DateTimeOffset(2026, 12, 24, 0, 0, 0, TimeSpan.Zero), IsReady = true, Scans = 0 });
        });
        const OrganizationPart business = OrganizationPart.PettyCash | OrganizationPart.SupplierBills | OrganizationPart.TaxAndSuppliers | OrganizationPart.NotesAndFiles | OrganizationPart.Subscriptions;
        b.Entity<Plan>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Name).HasMaxLength(Plan.MaxNameLength);
            e.HasIndex(x => x.Name).IsUnique();
            e.Property(x => x.MonthlyPrice).HasPrecision(18, 2);
            e.Property(x => x.YearlyPrice).HasPrecision(18, 2);
            // The app's owner sets the prices.
            e.HasData(new Plan(Plan.FreeId, "Free", 3, 5, OrganizationPart.None), new Plan(Plan.BusinessId, "Business", 15, 30, business), new Plan(Plan.ProfessionalId, "Professional", null, 100, OrganizationRecords.Built));
        });
        b.Entity<OrganizationPlan>(e =>
        {
            e.HasKey(x => x.OrganizationId);
            e.Property(x => x.OrganizationId).ValueGeneratedNever();
            e.Property(x => x.PerDay).HasPrecision(18, 4);
            e.Property(x => x.Version).IsRowVersion();
            e.HasOne<Organization>().WithOne().HasForeignKey<OrganizationPlan>(x => x.OrganizationId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Plan>().WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Plan>().WithMany().HasForeignKey(x => x.NextPlanId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<PlanPayment>(e =>
        {
            e.Property(x => x.PlanName).HasMaxLength(Plan.MaxNameLength);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Reference).HasMaxLength(50);
            e.HasIndex(x => x.Reference).IsUnique();
            e.Property(x => x.By).HasMaxLength(100);
            e.Property(x => x.Reason).HasMaxLength(PlanPayment.MaxReasonLength);
            e.Property(x => x.CompanyPaymentId).HasMaxLength(100);
            e.Property(x => x.Version).IsRowVersion();
            e.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Plan>().WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<PlanSlip>(e =>
        {
            e.HasKey(x => x.PaymentId);
            e.Property(x => x.ContentType).HasMaxLength(50);
            e.HasOne(x => x.Payment).WithOne().HasForeignKey<PlanSlip>(x => x.PaymentId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<BillingSettings>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.BankDetails).HasMaxLength(Domain.Plans.BillingSettings.MaxBankDetailsLength);
            e.HasData(new BillingSettings());
        });
        // The first organization's own migrations made this table.
        b.Entity<DataProtectionKey>().ToTable("DataProtectionKeys", "dbo", t => t.ExcludeFromMigrations());
    }
}
