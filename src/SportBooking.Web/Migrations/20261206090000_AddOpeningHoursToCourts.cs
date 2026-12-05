using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SportBooking.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddOpeningHoursToCourts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Sân hiện có giữ giờ hoạt động cũ 6:00 - 22:00 (trước đây là hằng số dùng chung)
            migrationBuilder.AddColumn<int>(
                name: "CloseHour",
                table: "Courts",
                type: "int",
                nullable: false,
                defaultValue: 22);

            migrationBuilder.AddColumn<int>(
                name: "OpenHour",
                table: "Courts",
                type: "int",
                nullable: false,
                defaultValue: 6);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "CloseHour", table: "Courts");
            migrationBuilder.DropColumn(name: "OpenHour", table: "Courts");
        }
    }
}
