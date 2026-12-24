using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ExpenseTracker.Infrastructure.Persistence.DirectoryMigrations
{
    /// <inheritdoc />
    public partial class PlansAndPayments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BillingSettings",
                schema: "directory",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    BankDetails = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Plans",
                schema: "directory",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    MonthlyPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    YearlyPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    MaxMembers = table.Column<int>(type: "int", nullable: true),
                    DailyScans = table.Column<int>(type: "int", nullable: false),
                    Parts = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Plans", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OrganizationPlans",
                schema: "directory",
                columns: table => new
                {
                    OrganizationId = table.Column<int>(type: "int", nullable: false),
                    PlanId = table.Column<int>(type: "int", nullable: false),
                    PaidUntil = table.Column<DateOnly>(type: "date", nullable: false),
                    IsTrial = table.Column<bool>(type: "bit", nullable: false),
                    NextPlanId = table.Column<int>(type: "int", nullable: true),
                    PerDay = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    RemindedFor = table.Column<DateOnly>(type: "date", nullable: true),
                    RemindedDays = table.Column<int>(type: "int", nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationPlans", x => x.OrganizationId);
                    table.ForeignKey(
                        name: "FK_OrganizationPlans_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalSchema: "directory",
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrganizationPlans_Plans_NextPlanId",
                        column: x => x.NextPlanId,
                        principalSchema: "directory",
                        principalTable: "Plans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrganizationPlans_Plans_PlanId",
                        column: x => x.PlanId,
                        principalSchema: "directory",
                        principalTable: "Plans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PlanPayments",
                schema: "directory",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrganizationId = table.Column<int>(type: "int", nullable: false),
                    PlanId = table.Column<int>(type: "int", nullable: false),
                    PlanName = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    IsYearly = table.Column<bool>(type: "bit", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Method = table.Column<int>(type: "int", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    By = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedOn = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    DecidedOn = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    CompanyPaymentId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    From = table.Column<DateOnly>(type: "date", nullable: true),
                    Until = table.Column<DateOnly>(type: "date", nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlanPayments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlanPayments_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalSchema: "directory",
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlanPayments_Plans_PlanId",
                        column: x => x.PlanId,
                        principalSchema: "directory",
                        principalTable: "Plans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PlanSlips",
                schema: "directory",
                columns: table => new
                {
                    PaymentId = table.Column<int>(type: "int", nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Data = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlanSlips", x => x.PaymentId);
                    table.ForeignKey(
                        name: "FK_PlanSlips_PlanPayments_PaymentId",
                        column: x => x.PaymentId,
                        principalSchema: "directory",
                        principalTable: "PlanPayments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "directory",
                table: "BillingSettings",
                columns: new[] { "Id", "BankDetails" },
                values: new object[] { 1, null });

            migrationBuilder.InsertData(
                schema: "directory",
                table: "Plans",
                columns: new[] { "Id", "DailyScans", "MaxMembers", "MonthlyPrice", "Name", "Parts", "YearlyPrice" },
                values: new object[,]
                {
                    { 1, 5, 3, null, "Free", 0, null },
                    { 2, 30, 15, null, "Business", 55, null },
                    { 3, 100, null, null, "Professional", 1023, null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationPlans_NextPlanId",
                schema: "directory",
                table: "OrganizationPlans",
                column: "NextPlanId");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationPlans_PlanId",
                schema: "directory",
                table: "OrganizationPlans",
                column: "PlanId");

            migrationBuilder.CreateIndex(
                name: "IX_PlanPayments_OrganizationId",
                schema: "directory",
                table: "PlanPayments",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_PlanPayments_PlanId",
                schema: "directory",
                table: "PlanPayments",
                column: "PlanId");

            migrationBuilder.CreateIndex(
                name: "IX_PlanPayments_Reference",
                schema: "directory",
                table: "PlanPayments",
                column: "Reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Plans_Name",
                schema: "directory",
                table: "Plans",
                column: "Name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BillingSettings",
                schema: "directory");

            migrationBuilder.DropTable(
                name: "OrganizationPlans",
                schema: "directory");

            migrationBuilder.DropTable(
                name: "PlanSlips",
                schema: "directory");

            migrationBuilder.DropTable(
                name: "PlanPayments",
                schema: "directory");

            migrationBuilder.DropTable(
                name: "Plans",
                schema: "directory");
        }
    }
}
