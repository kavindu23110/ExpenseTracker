using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExpenseTracker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ItemsFollowBill : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Items saved with their bill's own category now follow the bill instead.
            migrationBuilder.Sql("UPDATE i SET i.Category = NULL FROM BillItems i JOIN Bills b ON b.Id = i.BillId WHERE i.Category = b.Category;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
