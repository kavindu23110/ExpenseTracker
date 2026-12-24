using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExpenseTracker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BankAndMonths : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BankLines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Upload = table.Column<int>(type: "int", nullable: false),
                    AddedByUserId = table.Column<int>(type: "int", nullable: false),
                    AddedOn = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PaymentId = table.Column<int>(type: "int", nullable: true),
                    MovementId = table.Column<int>(type: "int", nullable: true),
                    IgnoredReason = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DecidedByUserId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BankLines_CashMovements_MovementId",
                        column: x => x.MovementId,
                        principalTable: "CashMovements",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "MonthClosings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Month = table.Column<DateOnly>(type: "date", nullable: false),
                    ClosedByUserId = table.Column<int>(type: "int", nullable: false),
                    ClosedOn = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReopenedByUserId = table.Column<int>(type: "int", nullable: true),
                    ReopenedOn = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MonthClosings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BankLines_Date",
                table: "BankLines",
                column: "Date");

            migrationBuilder.CreateIndex(
                name: "IX_BankLines_MovementId",
                table: "BankLines",
                column: "MovementId",
                unique: true,
                filter: "[MovementId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BankLines_PaymentId",
                table: "BankLines",
                column: "PaymentId",
                unique: true,
                filter: "[PaymentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MonthClosings_Month",
                table: "MonthClosings",
                column: "Month",
                unique: true,
                filter: "[ReopenedOn] IS NULL");

            // Names are written as links by a converter the model can't see, so these links are added by hand.
            foreach (var (table, column) in new[] { ("BankLines", "AddedByUserId"), ("BankLines", "DecidedByUserId"), ("MonthClosings", "ClosedByUserId"), ("MonthClosings", "ReopenedByUserId") })
                migrationBuilder.AddForeignKey(name: $"FK_{table}_Users_{column}", table: table, column: column, principalTable: "Users", principalColumn: "Id");
            // Payments belong to their bill, so the model can't link to them. A payment that is removed leaves its line open.
            migrationBuilder.AddForeignKey(name: "FK_BankLines_BillPayments_PaymentId", table: "BankLines", column: "PaymentId", principalTable: "BillPayments", principalColumn: "Id", onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BankLines");

            migrationBuilder.DropTable(
                name: "MonthClosings");
        }
    }
}
