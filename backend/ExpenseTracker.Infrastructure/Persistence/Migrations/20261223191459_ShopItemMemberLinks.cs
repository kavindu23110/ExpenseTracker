using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExpenseTracker.Infrastructure.Persistence.Migrations
{
    /// <summary>Gives shops and items their own tables, and turns every shop, item, member and market price stored as text into a foreign key.</summary>
    public partial class ShopItemMemberLinks : Migration
    {
        // Hand-written so existing data is kept: each name is looked up and stored as an Id, and the
        // migration stops, changing nothing, if a name finds no row to link to.
        private const string Exact = "Latin1_General_100_BIN2";

        private static readonly (string Table, string Column)[] ShopNames =
        [
            ("Bills", "Merchant"), ("Bills", "OriginalMerchant"), ("ShopAliases", "Into"), ("ShopAliases", "Name"),
            ("LearnedMerchants", "Merchant"), ("CustomCharts", "Shop"),
        ];

        private static readonly (string Table, string Column)[] ItemKeys =
            [("PantryItems", "Key"), ("ShoppingItems", "Key"), ("ItemCategoryRules", "Key"), ("ItemMappings", "KeyA"), ("ItemMappings", "KeyB")];

        private static readonly (string Table, string Column)[] MemberNames =
            [("Bills", "PaidBy"), ("Settlements", "From"), ("Settlements", "To"), ("CustomCharts", "CreatedBy")];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP VIEW IF EXISTS dbo.ReportBills");
            migrationBuilder.Sql("DROP VIEW IF EXISTS dbo.ReportBillLines");

            CreateNames(migrationBuilder, "Shops", "Name", ShopNames);
            CreateNames(migrationBuilder, "Items", "Key", ItemKeys);

            // "Different shops" answers held lower-case names; one that matches no shop is kept as a shop name.
            migrationBuilder.Sql("""
                INSERT INTO dbo.Shops (Name)
                SELECT DISTINCT d.Name FROM (SELECT KeyA AS Name FROM dbo.ShopDifferences UNION SELECT KeyB FROM dbo.ShopDifferences) d
                WHERE NOT EXISTS (SELECT 1 FROM dbo.Shops s WHERE LOWER(s.Name) = d.Name COLLATE Latin1_General_100_BIN2)
                """);
            foreach (var side in new[] { "A", "B" })
                migrationBuilder.Sql($"UPDATE d SET Key{side} = (SELECT TOP 1 s.Name FROM dbo.Shops s WHERE LOWER(s.Name) = d.Key{side} COLLATE {Exact} ORDER BY s.Id) FROM dbo.ShopDifferences d");

            // Members can now be removed without losing their name, and anyone named on a payment but already gone comes back as removed.
            migrationBuilder.DropIndex(name: "IX_Users_Name", table: "Users");
            migrationBuilder.AddColumn<bool>(name: "IsRemoved", table: "Users", type: "bit", nullable: false, defaultValue: false);
            migrationBuilder.Sql($"""
                INSERT INTO dbo.Users (Name, PasswordHash, IsOwner, IsRemoved)
                SELECT MIN(n.Name), N'', 0, 1 FROM ({Union(MemberNames)}) n
                WHERE n.Name NOT IN (SELECT Name FROM dbo.Users) GROUP BY n.Name
                """);
            migrationBuilder.CreateIndex(name: "IX_Users_Name", table: "Users", column: "Name", unique: true, filter: "[IsRemoved] = 0");

            // Links that must not dangle once they are checked by the database.
            migrationBuilder.Sql("UPDATE dbo.BillItems SET MarketKey = NULL WHERE MarketKey NOT IN (SELECT [Key] FROM dbo.MarketPrices)");
            migrationBuilder.Sql("UPDATE dbo.Bills SET RecurringBillId = NULL WHERE RecurringBillId NOT IN (SELECT Id FROM dbo.RecurringBills)");

            migrationBuilder.DropIndex(name: "IX_LearnedMerchants_Merchant", table: "LearnedMerchants");
            migrationBuilder.DropIndex(name: "IX_ShopAliases_Name", table: "ShopAliases");
            migrationBuilder.DropIndex(name: "IX_ShopDifferences_KeyA_KeyB", table: "ShopDifferences");
            migrationBuilder.DropIndex(name: "IX_ItemMappings_KeyA_KeyB", table: "ItemMappings");
            migrationBuilder.DropIndex(name: "IX_ItemCategoryRules_Key", table: "ItemCategoryRules");

            Link(migrationBuilder, "Bills", "Merchant", "ShopId", "Shops", required: true);
            Link(migrationBuilder, "Bills", "OriginalMerchant", "OriginalShopId", "Shops");
            Link(migrationBuilder, "Bills", "PaidBy", "PaidByUserId", "Users");
            Link(migrationBuilder, "BillItems", "MarketKey", "MarketPriceId", "MarketPrices", onDelete: " ON DELETE SET NULL");
            Link(migrationBuilder, "LearnedMerchants", "Merchant", "ShopId", "Shops", required: true, index: Index.Unique);
            Link(migrationBuilder, "ShopAliases", "Name", "ShopId", "Shops", required: true, index: Index.Unique);
            Link(migrationBuilder, "ShopAliases", "Into", "IntoShopId", "Shops", required: true);
            Link(migrationBuilder, "ShopDifferences", "KeyA", "ShopAId", "Shops", required: true, index: Index.None);
            Link(migrationBuilder, "ShopDifferences", "KeyB", "ShopBId", "Shops", required: true, index: Index.None);
            Link(migrationBuilder, "ItemMappings", "KeyA", "ItemAId", "Items", required: true, index: Index.None);
            Link(migrationBuilder, "ItemMappings", "KeyB", "ItemBId", "Items", required: true, index: Index.None);
            Link(migrationBuilder, "ItemCategoryRules", "Key", "ItemId", "Items", required: true, index: Index.Unique);
            Link(migrationBuilder, "PantryItems", "Key", "ItemId", "Items", required: true);
            Link(migrationBuilder, "ShoppingItems", "Key", "ItemId", "Items", required: true);
            Link(migrationBuilder, "Settlements", "From", "FromUserId", "Users", required: true);
            Link(migrationBuilder, "Settlements", "To", "ToUserId", "Users", required: true);
            Link(migrationBuilder, "CustomCharts", "Shop", "ShopId", "Shops");
            Link(migrationBuilder, "CustomCharts", "CreatedBy", "CreatedByUserId", "Users", required: true);

            migrationBuilder.CreateIndex(name: "IX_ShopDifferences_ShopAId_ShopBId", table: "ShopDifferences", columns: ["ShopAId", "ShopBId"], unique: true);
            migrationBuilder.CreateIndex(name: "IX_ItemMappings_ItemAId_ItemBId", table: "ItemMappings", columns: ["ItemAId", "ItemBId"], unique: true);

            // Item keys are worked out by the app, so it links the saved bill lines when it next starts.
            migrationBuilder.AddColumn<int>(name: "ItemId", table: "BillItems", type: "int", nullable: true);
            migrationBuilder.CreateIndex(name: "IX_BillItems_ItemId", table: "BillItems", column: "ItemId");
            migrationBuilder.AddForeignKey(name: "FK_BillItems_Items_ItemId", table: "BillItems", column: "ItemId", principalTable: "Items", principalColumn: "Id");

            migrationBuilder.CreateIndex(name: "IX_Bills_RecurringBillId", table: "Bills", column: "RecurringBillId");
            migrationBuilder.AddForeignKey(name: "FK_Bills_RecurringBills_RecurringBillId", table: "Bills", column: "RecurringBillId",
                principalTable: "RecurringBills", principalColumn: "Id", onDelete: ReferentialAction.SetNull);

            // The Superset views keep their column names and still group shop names without regard to capitals.
            migrationBuilder.Sql("""
                CREATE VIEW dbo.ReportBillLines AS
                SELECT b.Id AS BillId, b.[Date] AS BillDate, s.Name COLLATE Latin1_General_100_CI_AS_SC AS Shop, bc.Name AS BillCategory,
                       i.Name AS Item, i.NameSi AS ItemSinhala, COALESCE(ic.Name, bc.Name) AS Category,
                       i.Qty, i.Unit, i.Price, ROUND(i.Qty * i.Price, 2) AS Amount, u.Name AS PaidBy, b.Scanned, b.Lang AS BillLanguage
                FROM dbo.BillItems i JOIN dbo.Bills b ON b.Id = i.BillId JOIN dbo.Shops s ON s.Id = b.ShopId LEFT JOIN dbo.Users u ON u.Id = b.PaidByUserId
                JOIN dbo.Categories bc ON bc.Id = b.CategoryId LEFT JOIN dbo.Categories ic ON ic.Id = i.CategoryId
                UNION ALL
                SELECT b.Id, b.[Date], s.Name COLLATE Latin1_General_100_CI_AS_SC, bc.Name, c.Label, c.LabelSi, bc.Name,
                       NULL, NULL, NULL, c.Amount, u.Name, b.Scanned, b.Lang
                FROM dbo.BillCharges c JOIN dbo.Bills b ON b.Id = c.BillId JOIN dbo.Shops s ON s.Id = b.ShopId LEFT JOIN dbo.Users u ON u.Id = b.PaidByUserId
                JOIN dbo.Categories bc ON bc.Id = b.CategoryId
                """);
            migrationBuilder.Sql("""
                CREATE VIEW dbo.ReportBills AS
                SELECT b.Id AS BillId, b.[Date] AS BillDate, s.Name COLLATE Latin1_General_100_CI_AS_SC AS Shop, c.Name AS Category, b.Amount, u.Name AS PaidBy, b.Scanned, b.Lang AS BillLanguage, b.Payment
                FROM dbo.Bills b JOIN dbo.Shops s ON s.Id = b.ShopId JOIN dbo.Categories c ON c.Id = b.CategoryId LEFT JOIN dbo.Users u ON u.Id = b.PaidByUserId
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new NotSupportedException("Names became Id links; restore a backup to go back.");

        private enum Index { None, Plain, Unique }

        private static string Union((string Table, string Column)[] sources) =>
            string.Join(" UNION ", sources.Select(s => $"SELECT [{s.Column}] AS Name FROM dbo.{s.Table} WHERE [{s.Column}] IS NOT NULL"));

        // Creates a table of names, filled with every different one in use.
        private static void CreateNames(MigrationBuilder migrationBuilder, string table, string column, (string Table, string Column)[] sources)
        {
            migrationBuilder.Sql($"CREATE TABLE dbo.{table} (Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_{table} PRIMARY KEY, [{column}] nvarchar(200) COLLATE {Exact} NOT NULL)");
            var names = string.Join(" UNION ", sources.Select(s => $"SELECT [{s.Column}] COLLATE {Exact} AS Name FROM dbo.{s.Table} WHERE [{s.Column}] IS NOT NULL"));
            migrationBuilder.Sql($"INSERT INTO dbo.{table} ([{column}]) SELECT n.Name FROM ({names}) n ORDER BY n.Name");
            migrationBuilder.CreateIndex(name: $"IX_{table}_{column}", table: table, column: column, unique: true);
        }

        // Replaces a name column with a foreign key to the row that has the name.
        private static void Link(MigrationBuilder migrationBuilder, string table, string column, string link, string target, bool required = false, Index index = Index.Plain, string onDelete = "")
        {
            var match = target switch
            {
                "Users" => $"r.Id = (SELECT TOP 1 u.Id FROM dbo.Users u WHERE u.Name = t.[{column}] ORDER BY u.IsRemoved, u.Id)",
                "MarketPrices" => $"r.[Key] = t.[{column}]",
                "Items" => $"r.[Key] = t.[{column}] COLLATE {Exact}",
                _ => $"r.Name = t.[{column}] COLLATE {Exact}",
            };
            migrationBuilder.Sql($"ALTER TABLE dbo.{table} ADD {link} int NULL");
            migrationBuilder.Sql($"UPDATE t SET {link} = r.Id FROM dbo.{table} t JOIN dbo.{target} r ON {match}");
            migrationBuilder.Sql($"IF EXISTS (SELECT 1 FROM dbo.{table} WHERE [{column}] IS NOT NULL AND {link} IS NULL) THROW 50000, 'Some {table}.{column} values have nothing to link to.', 1");
            migrationBuilder.DropColumn(name: column, table: table);
            if (required) migrationBuilder.Sql($"ALTER TABLE dbo.{table} ALTER COLUMN {link} int NOT NULL");
            migrationBuilder.Sql($"ALTER TABLE dbo.{table} ADD CONSTRAINT FK_{table}_{target}_{link} FOREIGN KEY ({link}) REFERENCES dbo.{target} (Id){onDelete}");
            if (index != Index.None) migrationBuilder.CreateIndex(name: $"IX_{table}_{link}", table: table, column: link, unique: index == Index.Unique);
        }
    }
}
