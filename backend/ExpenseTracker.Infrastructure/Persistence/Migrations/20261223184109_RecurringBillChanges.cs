using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExpenseTracker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RecurringBillChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RecurringBillId",
                table: "Bills",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RecurringBillChanges",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    From = table.Column<DateOnly>(type: "date", nullable: false),
                    Until = table.Column<DateOnly>(type: "date", nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DayOfMonth = table.Column<int>(type: "int", nullable: false),
                    CategoryId = table.Column<int>(type: "int", nullable: false),
                    RecurringBillId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecurringBillChanges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecurringBillChanges_RecurringBills_RecurringBillId",
                        column: x => x.RecurringBillId,
                        principalTable: "RecurringBills",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillChanges_RecurringBillId",
                table: "RecurringBillChanges",
                column: "RecurringBillId");

            migrationBuilder.Sql("ALTER TABLE dbo.RecurringBillChanges ADD CONSTRAINT FK_RecurringBillChanges_Categories_CategoryId FOREIGN KEY (CategoryId) REFERENCES dbo.Categories (Id)");

            // Links expenses logged by "Mark paid" before the link existed: typed in, with one line named like the recurring bill.
            migrationBuilder.Sql("""
                UPDATE b SET RecurringBillId = (SELECT MIN(r.Id) FROM dbo.RecurringBills r WHERE r.Name = COALESCE(b.OriginalMerchant, b.Merchant))
                FROM dbo.Bills b
                WHERE b.Scanned = 0
                    AND (SELECT COUNT(*) FROM dbo.BillItems i WHERE i.BillId = b.Id) = 1
                    AND EXISTS (SELECT 1 FROM dbo.BillItems i WHERE i.BillId = b.Id AND i.Qty = 1 AND i.Name = COALESCE(b.OriginalMerchant, b.Merchant))
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RecurringBillChanges");

            migrationBuilder.DropColumn(
                name: "RecurringBillId",
                table: "Bills");
        }
    }
}
