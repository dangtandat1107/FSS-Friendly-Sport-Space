using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SportBooking.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddOwnerResponseToReviews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Cả ba cột đều cho phép null nên các đánh giá hiện có không cần dữ liệu mặc định
            migrationBuilder.AddColumn<string>(
                name: "OwnerResponse",
                table: "Reviews",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "OwnerResponseAt",
                table: "Reviews",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OwnerResponseRole",
                table: "Reviews",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "OwnerResponse", table: "Reviews");
            migrationBuilder.DropColumn(name: "OwnerResponseAt", table: "Reviews");
            migrationBuilder.DropColumn(name: "OwnerResponseRole", table: "Reviews");
        }
    }
}
