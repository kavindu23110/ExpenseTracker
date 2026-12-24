using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExpenseTracker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OrganizationBills : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Role",
                table: "Users",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "DecidedByUserId",
                table: "Bills",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DecidedOn",
                table: "Bills",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DeletedByUserId",
                table: "Bills",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DeletedOn",
                table: "Bills",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EnteredByUserId",
                table: "Bills",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EnteredOn",
                table: "Bills",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RejectedReason",
                table: "Bills",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "Bills",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "BillChanges",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BillId = table.Column<int>(type: "int", nullable: true),
                    ByUserId = table.Column<int>(type: "int", nullable: true),
                    On = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Details = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillChanges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BillChanges_Bills_BillId",
                        column: x => x.BillId,
                        principalTable: "Bills",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "BillPayments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PaidFrom = table.Column<int>(type: "int", nullable: false),
                    BillId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillPayments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BillPayments_Bills_BillId",
                        column: x => x.BillId,
                        principalTable: "Bills",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OrganizationSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    PartsOn = table.Column<int>(type: "int", nullable: false),
                    ApprovalLimit = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Address = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Phone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    RegistrationNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    TaxNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationSettings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BillChanges_BillId",
                table: "BillChanges",
                column: "BillId");

            migrationBuilder.CreateIndex(
                name: "IX_BillPayments_BillId",
                table: "BillPayments",
                column: "BillId");

            // Names are written as links by a converter the model can't see, so these links are added by hand.
            foreach (var (table, column) in new[] { ("Bills", "EnteredByUserId"), ("Bills", "DecidedByUserId"), ("Bills", "DeletedByUserId"), ("BillChanges", "ByUserId") })
                migrationBuilder.AddForeignKey(name: $"FK_{table}_Users_{column}", table: table, column: column, principalTable: "Users", principalColumn: "Id");

            // Reports leave out bills that are waiting, rejected or deleted.
            migrationBuilder.Sql("""
                ALTER VIEW dbo.ReportBillLines AS
                SELECT b.Id AS BillId, b.[Date] AS BillDate, s.Name COLLATE Latin1_General_100_CI_AS_SC AS Shop, bc.Name AS BillCategory,
                       i.Name AS Item, i.NameSi AS ItemSinhala, COALESCE(ic.Name, bc.Name) AS Category,
                       i.Qty, i.Unit, i.Price, ROUND(i.Qty * i.Price, 2) AS Amount, u.Name AS PaidBy, b.Scanned, b.Lang AS BillLanguage
                FROM dbo.BillItems i JOIN dbo.Bills b ON b.Id = i.BillId JOIN dbo.Shops s ON s.Id = b.ShopId LEFT JOIN dbo.Users u ON u.Id = b.PaidByUserId
                JOIN dbo.Categories bc ON bc.Id = b.CategoryId LEFT JOIN dbo.Categories ic ON ic.Id = i.CategoryId
                WHERE b.Status = 0 AND b.DeletedOn IS NULL
                UNION ALL
                SELECT b.Id, b.[Date], s.Name COLLATE Latin1_General_100_CI_AS_SC, bc.Name, c.Label, c.LabelSi, bc.Name,
                       NULL, NULL, NULL, c.Amount, u.Name, b.Scanned, b.Lang
                FROM dbo.BillCharges c JOIN dbo.Bills b ON b.Id = c.BillId JOIN dbo.Shops s ON s.Id = b.ShopId LEFT JOIN dbo.Users u ON u.Id = b.PaidByUserId
                JOIN dbo.Categories bc ON bc.Id = b.CategoryId
                WHERE b.Status = 0 AND b.DeletedOn IS NULL
                """);
            migrationBuilder.Sql("""
                ALTER VIEW dbo.ReportBills AS
                SELECT b.Id AS BillId, b.[Date] AS BillDate, s.Name COLLATE Latin1_General_100_CI_AS_SC AS Shop, c.Name AS Category, b.Amount, u.Name AS PaidBy, b.Scanned, b.Lang AS BillLanguage, b.Payment
                FROM dbo.Bills b JOIN dbo.Shops s ON s.Id = b.ShopId JOIN dbo.Categories c ON c.Id = b.CategoryId LEFT JOIN dbo.Users u ON u.Id = b.PaidByUserId
                WHERE b.Status = 0 AND b.DeletedOn IS NULL
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new System.NotSupportedException("Undoing this would bring deleted and rejected bills back into the totals; restore a backup to go back.");
    }
}
