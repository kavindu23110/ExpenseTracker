using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExpenseTracker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    /// <summary>Moves categories into one Categories table that every table links to by Id, and gives every table an Id.</summary>
    public partial class CategoriesTable : Migration
    {
        // Hand-written so existing data is kept: category names become CategoryId links to the new
        // Categories table, and every table without one gets an Id primary key.
        private static readonly (string Table, bool Required, bool Cascade)[] CategoryColumns =
        [
            ("Bills", true, false), ("BillItems", false, false), ("Budgets", true, false), ("RecurringBills", true, false),
            ("ItemCategoryRules", true, true), ("LearnedMerchants", true, true), ("CustomCharts", false, false), ("InflationRates", false, false),
        ];

        private static readonly (string Table, string OldKey, string Index, string Columns)[] NewIds =
        [
            ("AlertDigests", "PK_AlertDigests", "IX_AlertDigests_Day", "Day"),
            ("ItemCategoryRules", "PK_ItemCategoryRules", "IX_ItemCategoryRules_Key", "[Key]"),
            ("ItemMappings", "PK_ItemMappings", "IX_ItemMappings_KeyA_KeyB", "KeyA, KeyB"),
            ("LearnedMerchants", "PK_LearnedMerchants", "IX_LearnedMerchants_Merchant", "Merchant"),
            ("MarketPrices", "PK_MarketPrices", "IX_MarketPrices_Key", "[Key]"),
            ("ToBuyMonthlyFills", "PK_ToBuyMonthlyFills", "IX_ToBuyMonthlyFills_Month", "Month"),
            ("Budgets", "PK_Budgets", null!, null!),
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP VIEW IF EXISTS dbo.ReportBills");
            migrationBuilder.Sql("DROP VIEW IF EXISTS dbo.ReportBillLines");

            migrationBuilder.CreateTable(
                name: "Categories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    BuiltIn = table.Column<bool>(type: "bit", nullable: false),
                    InPantry = table.Column<bool>(type: "bit", nullable: false),
                },
                constraints: table => table.PrimaryKey("PK_Categories", x => x.Id));
            migrationBuilder.CreateIndex(name: "IX_Categories_Name", table: "Categories", column: "Name", unique: true);

            // Built-in categories first, in their usual order, then the household's own, then any name still in use.
            migrationBuilder.Sql("""
                INSERT INTO dbo.Categories (Name, BuiltIn, InPantry)
                SELECT v.Name, 1, 0 FROM (VALUES (1, N'Groceries'), (2, N'Dining'), (3, N'Transport'), (4, N'Utilities'),
                    (5, N'Shopping'), (6, N'Health'), (7, N'Credit card'), (8, N'Other')) v(Sort, Name) ORDER BY v.Sort
                """);
            migrationBuilder.Sql("INSERT INTO dbo.Categories (Name, BuiltIn, InPantry) SELECT Name, 0, 0 FROM dbo.CustomCategories WHERE Name NOT IN (SELECT Name FROM dbo.Categories) ORDER BY Name");
            migrationBuilder.Sql("""
                INSERT INTO dbo.Categories (Name, BuiltIn, InPantry)
                SELECT DISTINCT n.Name, 0, 0 FROM (
                    SELECT Category AS Name FROM dbo.Bills UNION SELECT Category FROM dbo.BillItems UNION SELECT Category FROM dbo.Budgets
                    UNION SELECT Category FROM dbo.RecurringBills UNION SELECT Category FROM dbo.ItemCategoryRules UNION SELECT Category FROM dbo.LearnedMerchants
                    UNION SELECT Category FROM dbo.CustomCharts UNION SELECT Category FROM dbo.InflationRates) n
                WHERE n.Name IS NOT NULL AND n.Name NOT IN (SELECT Name FROM dbo.Categories)
                """);
            migrationBuilder.Sql("UPDATE dbo.Categories SET InPantry = 1 WHERE Name IN (SELECT Name FROM dbo.PantryCategories)");

            foreach (var (table, oldKey, index, columns) in NewIds)
            {
                migrationBuilder.Sql($"ALTER TABLE dbo.{table} DROP CONSTRAINT {oldKey}");
                migrationBuilder.Sql($"ALTER TABLE dbo.{table} ADD Id int IDENTITY(1,1) NOT NULL");
                migrationBuilder.Sql($"ALTER TABLE dbo.{table} ADD CONSTRAINT {oldKey} PRIMARY KEY (Id)");
                if (index is not null) migrationBuilder.Sql($"CREATE UNIQUE INDEX {index} ON dbo.{table} ({columns})");
            }

            foreach (var (table, required, cascade) in CategoryColumns)
            {
                migrationBuilder.Sql($"ALTER TABLE dbo.{table} ADD CategoryId int NULL");
                migrationBuilder.Sql($"UPDATE t SET CategoryId = c.Id FROM dbo.{table} t JOIN dbo.Categories c ON c.Name = t.Category");
                migrationBuilder.Sql($"ALTER TABLE dbo.{table} DROP COLUMN Category");
                if (required) migrationBuilder.Sql($"ALTER TABLE dbo.{table} ALTER COLUMN CategoryId int NOT NULL");
                migrationBuilder.Sql($"ALTER TABLE dbo.{table} ADD CONSTRAINT FK_{table}_Categories_CategoryId FOREIGN KEY (CategoryId) REFERENCES dbo.Categories (Id){(cascade ? " ON DELETE CASCADE" : "")}");
                migrationBuilder.Sql($"CREATE {(table == "Budgets" ? "UNIQUE " : "")}INDEX IX_{table}_CategoryId ON dbo.{table} (CategoryId)");
            }

            migrationBuilder.DropTable(name: "CustomCategories");
            migrationBuilder.DropTable(name: "PantryCategories");

            // The Superset views keep their column names, now reading names from the Categories table.
            migrationBuilder.Sql("""
                CREATE VIEW dbo.ReportBillLines AS
                SELECT b.Id AS BillId, b.[Date] AS BillDate, b.Merchant AS Shop, bc.Name AS BillCategory,
                       i.Name AS Item, i.NameSi AS ItemSinhala, COALESCE(ic.Name, bc.Name) AS Category,
                       i.Qty, i.Unit, i.Price, ROUND(i.Qty * i.Price, 2) AS Amount, b.PaidBy, b.Scanned, b.Lang AS BillLanguage
                FROM dbo.BillItems i JOIN dbo.Bills b ON b.Id = i.BillId
                JOIN dbo.Categories bc ON bc.Id = b.CategoryId LEFT JOIN dbo.Categories ic ON ic.Id = i.CategoryId
                UNION ALL
                SELECT b.Id, b.[Date], b.Merchant, bc.Name, c.Label, c.LabelSi, bc.Name,
                       NULL, NULL, NULL, c.Amount, b.PaidBy, b.Scanned, b.Lang
                FROM dbo.BillCharges c JOIN dbo.Bills b ON b.Id = c.BillId JOIN dbo.Categories bc ON bc.Id = b.CategoryId
                """);
            migrationBuilder.Sql("""
                CREATE VIEW dbo.ReportBills AS
                SELECT b.Id AS BillId, b.[Date] AS BillDate, b.Merchant AS Shop, c.Name AS Category, b.Amount, b.PaidBy, b.Scanned, b.Lang AS BillLanguage, b.Payment
                FROM dbo.Bills b JOIN dbo.Categories c ON c.Id = b.CategoryId
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new NotSupportedException("Category names became CategoryId links; restore a backup to go back.");
    }
}
