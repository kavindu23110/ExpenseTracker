using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExpenseTracker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AccessThemesAndBranding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Members keep the full access they had (2 is AccessLevel.Edit).
            migrationBuilder.AddColumn<int>(
                name: "BudgetsAccess",
                table: "Users",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<int>(
                name: "ExpensesAccess",
                table: "Users",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<string>(
                name: "HighlightColour",
                table: "Users",
                type: "nvarchar(7)",
                maxLength: 7,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MainColour",
                table: "Users",
                type: "nvarchar(7)",
                maxLength: 7,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ShoppingAccess",
                table: "Users",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.CreateTable(
                name: "Branding",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    MainColour = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: true),
                    HighlightColour = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: true),
                    Logo = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    LogoType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    LogoVersion = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Branding", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Branding");

            migrationBuilder.DropColumn(
                name: "BudgetsAccess",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "ExpensesAccess",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "HighlightColour",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "MainColour",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "ShoppingAccess",
                table: "Users");
        }
    }
}
