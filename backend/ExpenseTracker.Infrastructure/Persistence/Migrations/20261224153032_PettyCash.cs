using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExpenseTracker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PettyCash : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Note",
                table: "Bills",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Recipient",
                table: "Bills",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Refunded",
                table: "Bills",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "AdvanceId",
                table: "BillPayments",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CashBoxId",
                table: "BillPayments",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "VoucherNo",
                table: "BillPayments",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CashAdvances",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BoxId = table.Column<int>(type: "int", nullable: false),
                    MemberUserId = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Purpose = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ByUserId = table.Column<int>(type: "int", nullable: false),
                    SettledOn = table.Column<DateOnly>(type: "date", nullable: true),
                    IsCancelled = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashAdvances", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CashBoxes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    HolderUserId = table.Column<int>(type: "int", nullable: false),
                    FixedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ApprovalLimit = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    LowAt = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    IsClosed = table.Column<bool>(type: "bit", nullable: false),
                    NextVoucher = table.Column<int>(type: "int", nullable: false),
                    HandoverToUserId = table.Column<int>(type: "int", nullable: true),
                    HandoverCountId = table.Column<int>(type: "int", nullable: true),
                    Uses = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashBoxes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CashCounts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BoxId = table.Column<int>(type: "int", nullable: false),
                    Expected = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Counted = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    ByUserId = table.Column<int>(type: "int", nullable: false),
                    EnteredOn = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashCounts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CashCounts_CashBoxes_BoxId",
                        column: x => x.BoxId,
                        principalTable: "CashBoxes",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "CashMovements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BoxId = table.Column<int>(type: "int", nullable: true),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    ByUserId = table.Column<int>(type: "int", nullable: false),
                    EnteredOn = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    MemberUserId = table.Column<int>(type: "int", nullable: true),
                    AdvanceId = table.Column<int>(type: "int", nullable: true),
                    OtherBoxId = table.Column<int>(type: "int", nullable: true),
                    ReversesId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashMovements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CashMovements_CashAdvances_AdvanceId",
                        column: x => x.AdvanceId,
                        principalTable: "CashAdvances",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_CashMovements_CashBoxes_BoxId",
                        column: x => x.BoxId,
                        principalTable: "CashBoxes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_CashMovements_CashBoxes_OtherBoxId",
                        column: x => x.OtherBoxId,
                        principalTable: "CashBoxes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_CashMovements_CashMovements_ReversesId",
                        column: x => x.ReversesId,
                        principalTable: "CashMovements",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TopUpRequests",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BoxId = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ByUserId = table.Column<int>(type: "int", nullable: false),
                    AskedOn = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    DecidedByUserId = table.Column<int>(type: "int", nullable: true),
                    DecidedOn = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TopUpRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TopUpRequests_CashBoxes_BoxId",
                        column: x => x.BoxId,
                        principalTable: "CashBoxes",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_BillPayments_AdvanceId",
                table: "BillPayments",
                column: "AdvanceId");

            migrationBuilder.CreateIndex(
                name: "IX_BillPayments_CashBoxId",
                table: "BillPayments",
                column: "CashBoxId");

            migrationBuilder.CreateIndex(
                name: "IX_CashAdvances_BoxId",
                table: "CashAdvances",
                column: "BoxId");

            migrationBuilder.CreateIndex(
                name: "IX_CashBoxes_HandoverCountId",
                table: "CashBoxes",
                column: "HandoverCountId");

            migrationBuilder.CreateIndex(
                name: "IX_CashBoxes_Name",
                table: "CashBoxes",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CashCounts_BoxId",
                table: "CashCounts",
                column: "BoxId");

            migrationBuilder.CreateIndex(
                name: "IX_CashMovements_AdvanceId",
                table: "CashMovements",
                column: "AdvanceId");

            migrationBuilder.CreateIndex(
                name: "IX_CashMovements_BoxId",
                table: "CashMovements",
                column: "BoxId");

            migrationBuilder.CreateIndex(
                name: "IX_CashMovements_OtherBoxId",
                table: "CashMovements",
                column: "OtherBoxId");

            migrationBuilder.CreateIndex(
                name: "IX_CashMovements_ReversesId",
                table: "CashMovements",
                column: "ReversesId",
                unique: true,
                filter: "[ReversesId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TopUpRequests_BoxId",
                table: "TopUpRequests",
                column: "BoxId");

            migrationBuilder.AddForeignKey(
                name: "FK_BillPayments_CashAdvances_AdvanceId",
                table: "BillPayments",
                column: "AdvanceId",
                principalTable: "CashAdvances",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_BillPayments_CashBoxes_CashBoxId",
                table: "BillPayments",
                column: "CashBoxId",
                principalTable: "CashBoxes",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_CashAdvances_CashBoxes_BoxId",
                table: "CashAdvances",
                column: "BoxId",
                principalTable: "CashBoxes",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_CashBoxes_CashCounts_HandoverCountId",
                table: "CashBoxes",
                column: "HandoverCountId",
                principalTable: "CashCounts",
                principalColumn: "Id");

            // Names are written as links by a converter the model can't see, so these links are added by hand.
            foreach (var (table, column) in new[]
            {
                ("CashBoxes", "HolderUserId"), ("CashBoxes", "HandoverToUserId"), ("CashMovements", "ByUserId"), ("CashMovements", "MemberUserId"),
                ("CashAdvances", "MemberUserId"), ("CashAdvances", "ByUserId"), ("CashCounts", "ByUserId"), ("TopUpRequests", "ByUserId"), ("TopUpRequests", "DecidedByUserId"),
            })
                migrationBuilder.AddForeignKey(name: $"FK_{table}_Users_{column}", table: table, column: column, principalTable: "Users", principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BillPayments_CashAdvances_AdvanceId",
                table: "BillPayments");

            migrationBuilder.DropForeignKey(
                name: "FK_BillPayments_CashBoxes_CashBoxId",
                table: "BillPayments");

            migrationBuilder.DropForeignKey(
                name: "FK_CashCounts_CashBoxes_BoxId",
                table: "CashCounts");

            migrationBuilder.DropTable(
                name: "CashMovements");

            migrationBuilder.DropTable(
                name: "TopUpRequests");

            migrationBuilder.DropTable(
                name: "CashAdvances");

            migrationBuilder.DropTable(
                name: "CashBoxes");

            migrationBuilder.DropTable(
                name: "CashCounts");

            migrationBuilder.DropIndex(
                name: "IX_BillPayments_AdvanceId",
                table: "BillPayments");

            migrationBuilder.DropIndex(
                name: "IX_BillPayments_CashBoxId",
                table: "BillPayments");

            migrationBuilder.DropColumn(
                name: "Note",
                table: "Bills");

            migrationBuilder.DropColumn(
                name: "Recipient",
                table: "Bills");

            migrationBuilder.DropColumn(
                name: "Refunded",
                table: "Bills");

            migrationBuilder.DropColumn(
                name: "AdvanceId",
                table: "BillPayments");

            migrationBuilder.DropColumn(
                name: "CashBoxId",
                table: "BillPayments");

            migrationBuilder.DropColumn(
                name: "VoucherNo",
                table: "BillPayments");
        }
    }
}
