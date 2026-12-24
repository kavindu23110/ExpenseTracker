using ExpenseTracker.Application.Services;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Cash;
using ExpenseTracker.Domain.Categorisation;
using ExpenseTracker.Domain.Household;
using ExpenseTracker.Domain.Organizations;
using ExpenseTracker.Domain.PriceWatch;
using ExpenseTracker.Domain.Records;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Infrastructure.Persistence;

/// <summary>One organization's SQL Server database: its bills, members and price reference data.</summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options, NameRegistries names, CurrentOrganization organization, CurrentMember member, TimeProvider clock) : DbContext(options)
{
    /// <summary>The names this database links by Id.</summary>
    public NameRegistries Names { get; } = names;

    /// <summary>The link from a bill line to its item; only the database uses it.</summary>
    public const string ItemId = "ItemId";

    // Compares names exactly, like the domain does.
    private const string Exact = "Latin1_General_100_BIN2";

    public DbSet<Bill> Bills => Set<Bill>();
    public DbSet<BillFile> BillFiles => Set<BillFile>();
    public DbSet<BillChange> BillChanges => Set<BillChange>();
    public DbSet<CashBox> CashBoxes => Set<CashBox>();
    public DbSet<CashMovement> CashMovements => Set<CashMovement>();
    public DbSet<CashAdvance> CashAdvances => Set<CashAdvance>();
    public DbSet<CashCount> CashCounts => Set<CashCount>();
    public DbSet<TopUpRequest> TopUpRequests => Set<TopUpRequest>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Attachment> Attachments => Set<Attachment>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<BankLine> BankLines => Set<BankLine>();
    public DbSet<MonthClosing> MonthClosings => Set<MonthClosing>();
    public DbSet<OrganizationSettings> OrganizationSettings => Set<OrganizationSettings>();
    public DbSet<LearnedMerchant> LearnedMerchants => Set<LearnedMerchant>();
    public DbSet<ItemMapping> ItemMappings => Set<ItemMapping>();
    public DbSet<ShopAlias> ShopAliases => Set<ShopAlias>();
    public DbSet<ShopDifference> ShopDifferences => Set<ShopDifference>();
    public DbSet<Budget> Budgets => Set<Budget>();
    public DbSet<WhatsAppMessage> WhatsAppMessages => Set<WhatsAppMessage>();
    public DbSet<WhatsAppConfig> WhatsAppConfigs => Set<WhatsAppConfig>();
    public DbSet<ToBuyMonthlyFill> ToBuyMonthlyFills => Set<ToBuyMonthlyFill>();
    public DbSet<SpendingCategory> Categories => Set<SpendingCategory>();
    public DbSet<SavingsGoal> SavingsGoals => Set<SavingsGoal>();
    public DbSet<RecurringBill> RecurringBills => Set<RecurringBill>();
    public DbSet<PantryItem> PantryItems => Set<PantryItem>();
    public DbSet<ItemCategoryRule> ItemCategoryRules => Set<ItemCategoryRule>();
    public DbSet<Settlement> Settlements => Set<Settlement>();
    public DbSet<AlertDigest> AlertDigests => Set<AlertDigest>();
    public DbSet<CustomChart> CustomCharts => Set<CustomChart>();
    public DbSet<ShoppingItem> ShoppingItems => Set<ShoppingItem>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<JoinRequest> JoinRequests => Set<JoinRequest>();
    public DbSet<Invite> Invites => Set<Invite>();
    public DbSet<EmailConfig> EmailConfigs => Set<EmailConfig>();
    public DbSet<Branding> Branding => Set<Branding>();
    public DbSet<MemberPhoto> MemberPhotos => Set<MemberPhoto>();
    public DbSet<PasswordReset> PasswordResets => Set<PasswordReset>();
    public DbSet<MarketPrice> MarketPrices => Set<MarketPrice>();
    public DbSet<InflationRate> InflationRates => Set<InflationRate>();
    public DbSet<PriceTimeline> PriceTimelines => Set<PriceTimeline>();

    /// <summary>Used in the first organization only, through <see cref="DirectoryDbContext"/>.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    /// <inheritdoc />
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        if (organization.Info.HasOrganizationRecords)
        {
            await ClosedMonths.CheckAsync(this, cancellationToken);
            BillHistory.Record(this, member.Name, clock.GetUtcNow());
        }

        await LinkNamesAsync(cancellationToken);
        // Taken from the tracked rows, not re-read, so it also works inside an open transaction.
        var changed = ChangeTracker.Entries<SpendingCategory>().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Select(e => (e.Entity, Deleted: e.State == EntityState.Deleted)).ToList();
        var members = ChangeTracker.Entries<AppUser>().Where(e => e.State is EntityState.Added || (e.State is EntityState.Modified && e.Property(u => u.Name).IsModified)).Select(e => e.Entity).ToList();
        int saved;
        try
        {
            saved = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateConcurrencyException e) when (e.Entries.Any(x => x.Entity is CashBox or TopUpRequest))
        {
            throw new DomainException("Someone else changed this cash box at the same moment. Try again.");
        }
        catch (DbUpdateConcurrencyException e) when (e.Entries.Any(x => x.Entity is Subscription))
        {
            throw new DomainException("Someone else changed this subscription at the same moment. Try again.");
        }
        catch (DbUpdateException e) when (e.Entries.Any(x => x.Entity is BankLine or MonthClosing))
        {
            throw new DomainException("Someone else changed this at the same moment. Try again.");
        }

        foreach (var (category, deleted) in changed)
        {
            if (deleted) Names.Categories.Forget(category.Id);
            else Names.Categories.Remember(category.Id, category.Name);
        }
        foreach (var member in members) Names.Members.Remember(member.Id, member.Name);
        return saved;
    }

    /// <summary>Gives every new shop and item name about to be saved a row to link to.</summary>
    private async Task LinkNamesAsync(CancellationToken ct)
    {
        foreach (var entry in ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified).ToList())
        {
            foreach (var property in entry.Properties)
            {
                var registry = property.Metadata.GetValueConverter() is not { } converter ? null
                    : converter == Names.Shops.Converter ? Names.Shops
                    : converter == Names.Items.Converter ? Names.Items : null;
                if (registry is not null && property.CurrentValue is string name) await registry.EnsureAsync(name, ct);
            }

            if (entry.Entity is not BillItem item) continue;
            // A market price that does not exist compares with nothing, so it is not kept.
            if (item.MarketKey is not null && !Names.MarketPrices.Knows(item.MarketKey, out _)) entry.Property(nameof(BillItem.MarketKey)).CurrentValue = null;
            var key = ItemTotals.KeyOf(item);
            if (key.Length > 0) await Names.Items.EnsureAsync(key, ct);
            entry.Property(ItemId).CurrentValue = key.Length > 0 ? Names.Items.IdOf(key) : null;
        }
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.UseCollation("Latin1_General_100_CI_AS_SC");

        b.Entity<ShopRow>(e =>
        {
            e.ToTable("Shops");
            e.Property(x => x.Name).HasMaxLength(200).UseCollation(Exact);
            e.HasIndex(x => x.Name).IsUnique();
        });

        b.Entity<ItemRow>(e =>
        {
            e.ToTable("Items");
            e.Property(x => x.Key).HasMaxLength(200).UseCollation(Exact);
            e.HasIndex(x => x.Key).IsUnique();
        });

        b.Entity<Bill>(e =>
        {
            e.Property(x => x.Lang).HasMaxLength(2);
            e.Property(x => x.Merchant).HasConversion(Names.Shops.Converter).HasColumnName("ShopId");
            e.HasIndex(x => x.Merchant);
            e.Property(x => x.MerchantSi).HasMaxLength(200);
            e.Property(x => x.OriginalMerchant).HasConversion(Names.Shops.Converter).HasColumnName("OriginalShopId");
            e.HasIndex(x => x.OriginalMerchant);
            e.Property(x => x.Address).HasMaxLength(400);
            e.Property(x => x.AddressSi).HasMaxLength(400);
            e.Property(x => x.BillNo).HasMaxLength(100);
            e.Property(x => x.Category).HasConversion(Names.Categories.Converter).HasColumnName("CategoryId");
            e.Property(x => x.Payment).HasMaxLength(100);
            e.Property(x => x.PaymentSi).HasMaxLength(100);
            e.Property(x => x.FileName).HasMaxLength(260);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Paid).HasPrecision(18, 2);
            e.Property(x => x.PaidBy).HasConversion(Names.Members.Converter).HasColumnName("PaidByUserId");
            e.HasIndex(x => x.PaidBy);
            foreach (var who in new[] { nameof(Bill.EnteredBy), nameof(Bill.DecidedBy), nameof(Bill.DeletedBy) })
                e.Property<string?>(who).HasConversion(Names.Members.Converter).HasColumnName($"{who}UserId");
            e.Property(x => x.RejectedReason).HasMaxLength(Bill.MaxReasonLength);
            e.Property(x => x.Refunded).HasPrecision(18, 2);
            e.Property(x => x.Recipient).HasMaxLength(Bill.MaxRecipientLength);
            e.Property(x => x.Note).HasMaxLength(Bill.MaxNoteLength);
            e.Property(x => x.Tax).HasPrecision(18, 2);
            e.Property(x => x.AccountCode).HasMaxLength(BillExtras.MaxCodeLength);
            e.Property(x => x.Currency).HasMaxLength(3);
            e.Property(x => x.ForeignAmount).HasPrecision(18, 2);
            e.Property(x => x.Rate).HasPrecision(18, 6);
            e.HasOne<Project>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<Subscription>().WithMany().HasForeignKey(x => x.SubscriptionId).OnDelete(DeleteBehavior.NoAction);
            e.Ignore(x => x.Extras);
            e.Ignore(x => x.PaidFrom);
            e.Ignore(x => x.MainPayment);
            e.OwnsMany(x => x.Payments, p =>
            {
                p.ToTable("BillPayments");
                p.WithOwner().HasForeignKey("BillId");
                p.HasKey(x => x.Id);
                p.Property(x => x.From).HasColumnName("PaidFrom");
                p.Ignore(x => x.Source);
                p.HasOne<CashBox>().WithMany().HasForeignKey(x => x.CashBoxId).OnDelete(DeleteBehavior.NoAction);
                p.HasOne<CashAdvance>().WithMany().HasForeignKey(x => x.AdvanceId).OnDelete(DeleteBehavior.NoAction);
                p.Property(x => x.Amount).HasPrecision(18, 2);
            });
            // Deleting a recurring bill keeps the expenses it logged.
            e.HasOne<RecurringBill>().WithMany().HasForeignKey(x => x.RecurringBillId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => x.Date);
            e.HasOne(x => x.File).WithOne().HasForeignKey<BillFile>(f => f.BillId).OnDelete(DeleteBehavior.Cascade);
            e.OwnsMany(x => x.Items, i =>
            {
                i.ToTable("BillItems");
                i.WithOwner().HasForeignKey("BillId");
                i.HasKey(x => x.Id);
                i.Property(x => x.Name).HasMaxLength(300);
                i.Property(x => x.NameSi).HasMaxLength(300);
                i.Property(x => x.Unit).HasMaxLength(20);
                i.Property(x => x.MarketKey).HasConversion(Names.MarketPrices.Converter).HasColumnName("MarketPriceId");
                i.HasIndex(x => x.MarketKey);
                i.Property<int?>(ItemId);
                i.HasIndex(ItemId);
                i.Property(x => x.Category).HasConversion(Names.Categories.Converter).HasColumnName("CategoryId");
                i.Property(x => x.Qty).HasPrecision(18, 3);
                i.Property(x => x.Price).HasPrecision(18, 2);
                i.Property(x => x.MarkedPrice).HasPrecision(18, 2);
            });
            e.OwnsMany(x => x.Charges, c =>
            {
                c.ToTable("BillCharges");
                c.WithOwner().HasForeignKey("BillId");
                c.HasKey(x => x.Id);
                c.Property(x => x.Label).HasMaxLength(200);
                c.Property(x => x.LabelSi).HasMaxLength(200);
                c.Property(x => x.Amount).HasPrecision(18, 2);
            });
        });

        b.Entity<BillChange>(e =>
        {
            e.Property(x => x.By).HasConversion(Names.Members.Converter).HasColumnName("ByUserId");
            e.Property(x => x.Action).HasMaxLength(BillChange.MaxActionLength);
            e.Property(x => x.Details).HasMaxLength(BillChange.MaxDetailsLength);
            // The history stays when its bill is deleted for good.
            e.HasOne(x => x.Bill).WithMany().HasForeignKey(x => x.BillId).OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<CashBox>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(CashBox.MaxNameLength);
            e.HasIndex(x => x.Name).IsUnique();
            e.Property(x => x.Holder).HasConversion(Names.Members.Converter).HasColumnName("HolderUserId");
            e.Property(x => x.HandoverTo).HasConversion(Names.Members.Converter).HasColumnName("HandoverToUserId");
            e.HasOne(x => x.HandoverCount).WithMany().HasForeignKey(x => x.HandoverCountId).OnDelete(DeleteBehavior.NoAction);
            foreach (var amount in new[] { nameof(CashBox.FixedAmount), nameof(CashBox.ApprovalLimit), nameof(CashBox.LowAt) }) e.Property(amount).HasPrecision(18, 2);
            e.Property(x => x.Version).IsRowVersion();
        });

        b.Entity<CashMovement>(e =>
        {
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Note).HasMaxLength(CashMovement.MaxNoteLength);
            e.Property(x => x.By).HasConversion(Names.Members.Converter).HasColumnName("ByUserId");
            e.Property(x => x.Member).HasConversion(Names.Members.Converter).HasColumnName("MemberUserId");
            e.HasOne<CashBox>().WithMany().HasForeignKey(x => x.BoxId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<CashBox>().WithMany().HasForeignKey(x => x.OtherBoxId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.Advance).WithMany().HasForeignKey(x => x.AdvanceId).OnDelete(DeleteBehavior.NoAction);
            // An entry can only be undone once.
            e.HasIndex(x => x.ReversesId).IsUnique();
            e.HasOne<CashMovement>().WithMany().HasForeignKey(x => x.ReversesId).OnDelete(DeleteBehavior.NoAction);
        });

        b.Entity<CashAdvance>(e =>
        {
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Purpose).HasMaxLength(CashMovement.MaxNoteLength);
            e.Property(x => x.Member).HasConversion(Names.Members.Converter).HasColumnName("MemberUserId");
            e.Property(x => x.By).HasConversion(Names.Members.Converter).HasColumnName("ByUserId");
            e.HasOne<CashBox>().WithMany().HasForeignKey(x => x.BoxId).OnDelete(DeleteBehavior.NoAction);
        });

        b.Entity<CashCount>(e =>
        {
            e.Property(x => x.Expected).HasPrecision(18, 2);
            e.Property(x => x.Counted).HasPrecision(18, 2);
            e.Property(x => x.Reason).HasMaxLength(CashMovement.MaxNoteLength);
            e.Property(x => x.By).HasConversion(Names.Members.Converter).HasColumnName("ByUserId");
            e.HasOne<CashBox>().WithMany().HasForeignKey(x => x.BoxId).OnDelete(DeleteBehavior.NoAction);
        });

        b.Entity<TopUpRequest>(e =>
        {
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Note).HasMaxLength(CashMovement.MaxNoteLength);
            e.Property(x => x.Reason).HasMaxLength(CashMovement.MaxNoteLength);
            e.Property(x => x.By).HasConversion(Names.Members.Converter).HasColumnName("ByUserId");
            e.Property(x => x.DecidedBy).HasConversion(Names.Members.Converter).HasColumnName("DecidedByUserId");
            e.Property(x => x.Version).IsRowVersion();
            e.HasOne<CashBox>().WithMany().HasForeignKey(x => x.BoxId).OnDelete(DeleteBehavior.NoAction);
        });

        b.Entity<Project>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(Project.MaxNameLength);
            e.HasIndex(x => x.Name).IsUnique();
            e.Property(x => x.Budget).HasPrecision(18, 2);
        });

        b.Entity<Supplier>(e =>
        {
            e.Property(x => x.Shop).HasConversion(Names.Shops.Converter).HasColumnName("ShopId");
            e.HasIndex(x => x.Shop).IsUnique();
            e.Property(x => x.TaxNumber).HasMaxLength(Domain.Organizations.OrganizationSettings.MaxShortLength);
            e.Property(x => x.Phone).HasMaxLength(Domain.Organizations.OrganizationSettings.MaxShortLength);
            e.Property(x => x.Email).HasMaxLength(Supplier.MaxEmailLength);
            e.Property(x => x.Address).HasMaxLength(Domain.Organizations.OrganizationSettings.MaxAddressLength);
        });

        b.Entity<Account>(e =>
        {
            e.Property(x => x.Category).HasConversion(Names.Categories.Converter).HasColumnName("CategoryId");
            e.HasIndex(x => x.Category).IsUnique();
            e.HasIndex(x => x.Kind).IsUnique();
            e.Property(x => x.Code).HasMaxLength(BillExtras.MaxCodeLength);
        });

        b.Entity<Subscription>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(Subscription.MaxNameLength);
            e.Property(x => x.Supplier).HasConversion(Names.Shops.Converter).HasColumnName("ShopId");
            e.Property(x => x.Category).HasConversion(Names.Categories.Converter).HasColumnName("CategoryId");
            e.Property(x => x.Responsible).HasConversion(Names.Members.Converter).HasColumnName("ResponsibleUserId");
            e.Property(x => x.Cost).HasPrecision(18, 2);
            e.Property(x => x.Currency).HasMaxLength(3);
            e.Property(x => x.Rate).HasPrecision(18, 6);
            e.Property(x => x.Note).HasMaxLength(Subscription.MaxNoteLength);
            e.Property(x => x.Version).IsRowVersion();
        });

        b.Entity<Attachment>(e =>
        {
            e.Property(x => x.FileName).HasMaxLength(Attachment.MaxNameLength);
            e.Property(x => x.ContentType).HasMaxLength(50);
            e.Property(x => x.By).HasConversion(Names.Members.Converter).HasColumnName("ByUserId");
            e.HasOne<Bill>().WithMany().HasForeignKey(x => x.BillId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Subscription>().WithMany().HasForeignKey(x => x.SubscriptionId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<BankLine>(e =>
        {
            e.Property(x => x.Description).HasMaxLength(BankLine.MaxDescriptionLength);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.IgnoredReason).HasMaxLength(BankLine.MaxReasonLength);
            e.Property(x => x.AddedBy).HasConversion(Names.Members.Converter).HasColumnName("AddedByUserId");
            e.Property(x => x.DecidedBy).HasConversion(Names.Members.Converter).HasColumnName("DecidedByUserId");
            // A payment goes through the bank once.
            e.HasIndex(x => x.PaymentId).IsUnique();
            e.HasIndex(x => x.MovementId).IsUnique();
            e.HasIndex(x => x.Date);
            e.HasOne<CashMovement>().WithMany().HasForeignKey(x => x.MovementId).OnDelete(DeleteBehavior.NoAction);
        });

        b.Entity<MonthClosing>(e =>
        {
            e.Property(x => x.Reason).HasMaxLength(MonthClosing.MaxReasonLength);
            e.Property(x => x.ClosedBy).HasConversion(Names.Members.Converter).HasColumnName("ClosedByUserId");
            e.Property(x => x.ReopenedBy).HasConversion(Names.Members.Converter).HasColumnName("ReopenedByUserId");
            e.HasIndex(x => x.Month).IsUnique().HasFilter("[ReopenedOn] IS NULL");
        });

        b.Entity<OrganizationSettings>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.ApprovalLimit).HasPrecision(18, 2);
            e.Property(x => x.Address).HasMaxLength(Domain.Organizations.OrganizationSettings.MaxAddressLength);
            e.Property(x => x.Phone).HasMaxLength(Domain.Organizations.OrganizationSettings.MaxShortLength);
            e.Property(x => x.RegistrationNumber).HasMaxLength(Domain.Organizations.OrganizationSettings.MaxShortLength);
            e.Property(x => x.TaxNumber).HasMaxLength(Domain.Organizations.OrganizationSettings.MaxShortLength);
        });

        b.Entity<BillFile>(e => e.Property(x => x.ContentType).HasMaxLength(50));

        b.Entity<LearnedMerchant>(e =>
        {
            e.HasIndex(x => x.Merchant).IsUnique();
            e.Property(x => x.Merchant).HasConversion(Names.Shops.Converter).HasColumnName("ShopId");
            e.Property(x => x.Category).HasConversion(Names.Categories.Converter).HasColumnName("CategoryId");
        });

        b.Entity<ItemMapping>(e =>
        {
            e.HasIndex(x => new { x.KeyA, x.KeyB }).IsUnique();
            e.Property(x => x.KeyA).HasConversion(Names.Items.Converter).HasColumnName("ItemAId");
            e.Property(x => x.KeyB).HasConversion(Names.Items.Converter).HasColumnName("ItemBId");
        });

        b.Entity<ShopAlias>(e =>
        {
            e.HasIndex(x => x.Name).IsUnique();
            e.Property(x => x.Name).HasConversion(Names.Shops.Converter).HasColumnName("ShopId");
            e.Property(x => x.Into).HasConversion(Names.Shops.Converter).HasColumnName("IntoShopId");
            e.HasIndex(x => x.Into);
        });

        b.Entity<ShopDifference>(e =>
        {
            e.HasIndex(x => new { x.ShopA, x.ShopB }).IsUnique();
            e.Property(x => x.ShopA).HasConversion(Names.Shops.Converter).HasColumnName("ShopAId");
            e.Property(x => x.ShopB).HasConversion(Names.Shops.Converter).HasColumnName("ShopBId");
        });

        b.Entity<SpendingCategory>(e =>
        {
            e.ToTable("Categories");
            e.Property(x => x.Name).HasMaxLength(BillCategory.MaxLength);
            e.HasIndex(x => x.Name).IsUnique();
        });

        b.Entity<ToBuyMonthlyFill>(e =>
        {
            e.HasIndex(x => x.Month).IsUnique();
            e.Property(x => x.Month).HasMaxLength(7);
        });

        b.Entity<Budget>(e =>
        {
            e.Property(x => x.Category).HasConversion(Names.Categories.Converter).HasColumnName("CategoryId");
            e.HasIndex(x => x.Category).IsUnique();
            e.Property(x => x.MonthlyLimit).HasPrecision(18, 2);
        });

        b.Entity<SavingsGoal>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Target).HasPrecision(18, 2);
            e.Property(x => x.Saved).HasPrecision(18, 2);
        });

        b.Entity<RecurringBill>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Category).HasConversion(Names.Categories.Converter).HasColumnName("CategoryId");
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.OwnsMany(x => x.Changes, c =>
            {
                c.ToTable("RecurringBillChanges");
                c.WithOwner().HasForeignKey("RecurringBillId");
                c.HasKey(x => x.Id);
                c.Ignore(x => x.Terms);
                c.Property(x => x.Category).HasConversion(Names.Categories.Converter).HasColumnName("CategoryId");
                c.Property(x => x.Amount).HasPrecision(18, 2);
            });
        });

        b.Entity<PantryItem>(e =>
        {
            e.Property(x => x.Key).HasConversion(Names.Items.Converter).HasColumnName("ItemId");
            e.HasIndex(x => x.Key);
            e.Property(x => x.Name).HasMaxLength(300);
            e.Property(x => x.Unit).HasMaxLength(20);
            e.Property(x => x.Qty).HasPrecision(18, 3);
            e.Ignore(x => x.IsOut);
            e.Ignore(x => x.IsLow);
            e.Property(x => x.Location).HasMaxLength(PantryItem.MaxLocationLength);
            e.Property(x => x.LowAt).HasPrecision(18, 3);
        });

        b.Entity<ItemCategoryRule>(e =>
        {
            e.HasIndex(x => x.Key).IsUnique();
            e.Property(x => x.Key).HasConversion(Names.Items.Converter).HasColumnName("ItemId");
            e.Property(x => x.Category).HasConversion(Names.Categories.Converter).HasColumnName("CategoryId");
        });

        b.Entity<Settlement>(e =>
        {
            e.Property(x => x.From).HasConversion(Names.Members.Converter).HasColumnName("FromUserId");
            e.Property(x => x.To).HasConversion(Names.Members.Converter).HasColumnName("ToUserId");
            e.HasIndex(x => x.From);
            e.HasIndex(x => x.To);
            e.Property(x => x.Amount).HasPrecision(18, 2);
        });

        b.Entity<CustomChart>(e =>
        {
            e.Property(x => x.Title).HasMaxLength(CustomChart.MaxTitleLength);
            e.Property(x => x.Measure).HasMaxLength(20);
            e.Property(x => x.GroupBy).HasMaxLength(20);
            e.Property(x => x.Period).HasMaxLength(20);
            e.Property(x => x.ChartType).HasMaxLength(20);
            e.Property(x => x.Category).HasConversion(Names.Categories.Converter).HasColumnName("CategoryId");
            e.Property(x => x.Shop).HasConversion(Names.Shops.Converter).HasColumnName("ShopId");
            e.HasIndex(x => x.Shop);
            e.Property(x => x.CreatedBy).HasConversion(Names.Members.Converter).HasColumnName("CreatedByUserId");
            e.HasIndex(x => x.CreatedBy);
        });

        b.Entity<AlertDigest>(e =>
        {
            e.HasIndex(x => x.Day).IsUnique();
            e.Property(x => x.Day).HasMaxLength(10);
        });

        b.Entity<ShoppingItem>(e =>
        {
            e.Property(x => x.Key).HasConversion(Names.Items.Converter).HasColumnName("ItemId");
            e.HasIndex(x => x.Key);
            e.Property(x => x.Name).HasMaxLength(300);
            e.Property(x => x.Qty).HasPrecision(18, 3);
            e.Property(x => x.Unit).HasMaxLength(20);
        });

        b.Entity<WhatsAppConfig>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.PhoneNumberId).HasMaxLength(50);
        });

        b.Entity<WhatsAppMessage>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasMaxLength(200);
        });

        b.Entity<AppUser>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(50);
            e.Property(x => x.PasswordHash).HasMaxLength(500);
            e.Property(x => x.WhatsAppNumber).HasMaxLength(15);
            e.Property(x => x.Email).HasMaxLength(Invite.MaxEmailLength);
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.MainColour).HasMaxLength(7);
            e.Property(x => x.HighlightColour).HasMaxLength(7);
            // A removed member stays in the table for their payments, out of sight, and frees the name.
            e.HasQueryFilter(x => !x.IsRemoved);
            e.HasIndex(x => x.Name).IsUnique().HasFilter("[IsRemoved] = 0");
        });

        b.Entity<JoinRequest>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(50);
            e.HasIndex(x => x.Name).IsUnique();
            e.Property(x => x.PasswordHash).HasMaxLength(500);
        });

        b.Entity<Invite>(e =>
        {
            e.Property(x => x.Email).HasMaxLength(Invite.MaxEmailLength);
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.TokenHash).HasMaxLength(64);
        });

        b.Entity<EmailConfig>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Host).HasMaxLength(255);
            e.Property(x => x.SiteAddress).HasMaxLength(300);
            e.Property(x => x.Address).HasMaxLength(Invite.MaxEmailLength);
        });

        b.Entity<MemberPhoto>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Type).HasMaxLength(20);
            e.HasOne<AppUser>().WithOne().HasForeignKey<MemberPhoto>(x => x.Id);
        });

        b.Entity<PasswordReset>(e =>
        {
            e.Property(x => x.TokenHash).HasMaxLength(64);
            e.HasOne<AppUser>().WithOne().HasForeignKey<PasswordReset>(x => x.UserId);
        });

        b.Entity<Branding>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Name).HasMaxLength(Domain.Household.Branding.MaxNameLength);
            e.Property(x => x.MainColour).HasMaxLength(7);
            e.Property(x => x.HighlightColour).HasMaxLength(7);
            e.Property(x => x.LogoType).HasMaxLength(20);
        });

        b.Entity<MarketPrice>(e =>
        {
            e.HasIndex(x => x.Key).IsUnique();
            e.Property(x => x.Key).HasMaxLength(100);
            e.Property(x => x.Price).HasPrecision(18, 2);
            e.Property(x => x.Unit).HasMaxLength(20);
            e.Property(x => x.Label).HasMaxLength(200);
            e.Property(x => x.Description).HasMaxLength(200);
        });

        b.Entity<InflationRate>(e =>
        {
            e.Property(x => x.Label).HasMaxLength(100);
            e.Property(x => x.Category).HasConversion(Names.Categories.Converter).HasColumnName("CategoryId");
            e.Property(x => x.Note).HasMaxLength(100);
            e.Property(x => x.Rate).HasPrecision(5, 2);
            e.Property(x => x.PreviousRate).HasPrecision(5, 2);
        });

        b.Entity<PriceTimeline>(e =>
        {
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.Summary).HasMaxLength(400);
            e.Property(x => x.Foot).HasMaxLength(400);
            e.Property(x => x.BasePrice).HasPrecision(18, 2);
            e.OwnsMany(x => x.Points, p =>
            {
                p.ToTable("PriceTimelinePoints");
                p.WithOwner().HasForeignKey("PriceTimelineId");
                p.HasKey(x => x.Id);
                p.Property(x => x.Label).HasMaxLength(200);
                p.Property(x => x.Price).HasPrecision(18, 2);
            });
        });
    }
}
