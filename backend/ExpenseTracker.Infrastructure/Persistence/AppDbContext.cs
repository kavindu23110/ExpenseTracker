using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Categorisation;
using ExpenseTracker.Domain.Household;
using ExpenseTracker.Domain.PriceWatch;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Infrastructure.Persistence;

/// <summary>The SQL Server database for bills and price reference data.</summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IDataProtectionKeyContext
{
    /// <summary>The link from a bill line to its item; only the database uses it.</summary>
    public const string ItemId = "ItemId";

    // Compares names exactly, like the domain does.
    private const string Exact = "Latin1_General_100_BIN2";

    public DbSet<Bill> Bills => Set<Bill>();
    public DbSet<BillFile> BillFiles => Set<BillFile>();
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
    public DbSet<MarketPrice> MarketPrices => Set<MarketPrice>();
    public DbSet<InflationRate> InflationRates => Set<InflationRate>();
    public DbSet<PriceTimeline> PriceTimelines => Set<PriceTimeline>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    /// <inheritdoc />
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        await LinkNamesAsync(cancellationToken);
        // Taken from the tracked rows, not re-read, so it also works inside an open transaction.
        var changed = ChangeTracker.Entries<SpendingCategory>().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Select(e => (e.Entity, Deleted: e.State == EntityState.Deleted)).ToList();
        var members = ChangeTracker.Entries<AppUser>().Where(e => e.State is EntityState.Added).Select(e => e.Entity).ToList();
        var saved = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        foreach (var (category, deleted) in changed)
        {
            if (deleted) NameRegistry.Categories.Forget(category.Id);
            else NameRegistry.Categories.Remember(category.Id, category.Name);
        }
        foreach (var member in members) NameRegistry.Members.Remember(member.Id, member.Name);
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
                    : converter == NameRegistry.Shops.Converter ? NameRegistry.Shops
                    : converter == NameRegistry.Items.Converter ? NameRegistry.Items : null;
                if (registry is not null && property.CurrentValue is string name) await registry.EnsureAsync(name, ct);
            }

            if (entry.Entity is not BillItem item) continue;
            // A market price that does not exist compares with nothing, so it is not kept.
            if (item.MarketKey is not null && !NameRegistry.MarketPrices.Knows(item.MarketKey, out _)) entry.Property(nameof(BillItem.MarketKey)).CurrentValue = null;
            var key = ItemTotals.KeyOf(item);
            if (key.Length > 0) await NameRegistry.Items.EnsureAsync(key, ct);
            entry.Property(ItemId).CurrentValue = key.Length > 0 ? NameRegistry.Items.IdOf(key) : null;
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
            e.Property(x => x.Merchant).HasConversion(NameRegistry.Shops.Converter).HasColumnName("ShopId");
            e.HasIndex(x => x.Merchant);
            e.Property(x => x.MerchantSi).HasMaxLength(200);
            e.Property(x => x.OriginalMerchant).HasConversion(NameRegistry.Shops.Converter).HasColumnName("OriginalShopId");
            e.HasIndex(x => x.OriginalMerchant);
            e.Property(x => x.Address).HasMaxLength(400);
            e.Property(x => x.AddressSi).HasMaxLength(400);
            e.Property(x => x.BillNo).HasMaxLength(100);
            e.Property(x => x.Category).HasConversion(NameRegistry.Categories.Converter).HasColumnName("CategoryId");
            e.Property(x => x.Payment).HasMaxLength(100);
            e.Property(x => x.PaymentSi).HasMaxLength(100);
            e.Property(x => x.FileName).HasMaxLength(260);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Paid).HasPrecision(18, 2);
            e.Property(x => x.PaidBy).HasConversion(NameRegistry.Members.Converter).HasColumnName("PaidByUserId");
            e.HasIndex(x => x.PaidBy);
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
                i.Property(x => x.MarketKey).HasConversion(NameRegistry.MarketPrices.Converter).HasColumnName("MarketPriceId");
                i.HasIndex(x => x.MarketKey);
                i.Property<int?>(ItemId);
                i.HasIndex(ItemId);
                i.Property(x => x.Category).HasConversion(NameRegistry.Categories.Converter).HasColumnName("CategoryId");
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

        b.Entity<BillFile>(e => e.Property(x => x.ContentType).HasMaxLength(50));

        b.Entity<LearnedMerchant>(e =>
        {
            e.HasIndex(x => x.Merchant).IsUnique();
            e.Property(x => x.Merchant).HasConversion(NameRegistry.Shops.Converter).HasColumnName("ShopId");
            e.Property(x => x.Category).HasConversion(NameRegistry.Categories.Converter).HasColumnName("CategoryId");
        });

        b.Entity<ItemMapping>(e =>
        {
            e.HasIndex(x => new { x.KeyA, x.KeyB }).IsUnique();
            e.Property(x => x.KeyA).HasConversion(NameRegistry.Items.Converter).HasColumnName("ItemAId");
            e.Property(x => x.KeyB).HasConversion(NameRegistry.Items.Converter).HasColumnName("ItemBId");
        });

        b.Entity<ShopAlias>(e =>
        {
            e.HasIndex(x => x.Name).IsUnique();
            e.Property(x => x.Name).HasConversion(NameRegistry.Shops.Converter).HasColumnName("ShopId");
            e.Property(x => x.Into).HasConversion(NameRegistry.Shops.Converter).HasColumnName("IntoShopId");
            e.HasIndex(x => x.Into);
        });

        b.Entity<ShopDifference>(e =>
        {
            e.HasIndex(x => new { x.ShopA, x.ShopB }).IsUnique();
            e.Property(x => x.ShopA).HasConversion(NameRegistry.Shops.Converter).HasColumnName("ShopAId");
            e.Property(x => x.ShopB).HasConversion(NameRegistry.Shops.Converter).HasColumnName("ShopBId");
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
            e.Property(x => x.Category).HasConversion(NameRegistry.Categories.Converter).HasColumnName("CategoryId");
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
            e.Property(x => x.Category).HasConversion(NameRegistry.Categories.Converter).HasColumnName("CategoryId");
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.OwnsMany(x => x.Changes, c =>
            {
                c.ToTable("RecurringBillChanges");
                c.WithOwner().HasForeignKey("RecurringBillId");
                c.HasKey(x => x.Id);
                c.Ignore(x => x.Terms);
                c.Property(x => x.Category).HasConversion(NameRegistry.Categories.Converter).HasColumnName("CategoryId");
                c.Property(x => x.Amount).HasPrecision(18, 2);
            });
        });

        b.Entity<PantryItem>(e =>
        {
            e.Property(x => x.Key).HasConversion(NameRegistry.Items.Converter).HasColumnName("ItemId");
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
            e.Property(x => x.Key).HasConversion(NameRegistry.Items.Converter).HasColumnName("ItemId");
            e.Property(x => x.Category).HasConversion(NameRegistry.Categories.Converter).HasColumnName("CategoryId");
        });

        b.Entity<Settlement>(e =>
        {
            e.Property(x => x.From).HasConversion(NameRegistry.Members.Converter).HasColumnName("FromUserId");
            e.Property(x => x.To).HasConversion(NameRegistry.Members.Converter).HasColumnName("ToUserId");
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
            e.Property(x => x.Category).HasConversion(NameRegistry.Categories.Converter).HasColumnName("CategoryId");
            e.Property(x => x.Shop).HasConversion(NameRegistry.Shops.Converter).HasColumnName("ShopId");
            e.HasIndex(x => x.Shop);
            e.Property(x => x.CreatedBy).HasConversion(NameRegistry.Members.Converter).HasColumnName("CreatedByUserId");
            e.HasIndex(x => x.CreatedBy);
        });

        b.Entity<AlertDigest>(e =>
        {
            e.HasIndex(x => x.Day).IsUnique();
            e.Property(x => x.Day).HasMaxLength(10);
        });

        b.Entity<ShoppingItem>(e =>
        {
            e.Property(x => x.Key).HasConversion(NameRegistry.Items.Converter).HasColumnName("ItemId");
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
            e.Property(x => x.Address).HasMaxLength(Invite.MaxEmailLength);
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
            e.Property(x => x.Category).HasConversion(NameRegistry.Categories.Converter).HasColumnName("CategoryId");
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
