using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SportBooking.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddBodyMetricsToUserPreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Chiều cao, cân nặng do khách tự chọn trong trắc nghiệm; null nghĩa là bỏ qua (hồ sơ cũ giữ null)
            migrationBuilder.AddColumn<int>(
                name: "HeightCm",
                table: "UserPreferences",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "WeightKg",
                table: "UserPreferences",
                type: "decimal(5,1)",
                precision: 5,
                scale: 1,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "HeightCm", table: "UserPreferences");
            migrationBuilder.DropColumn(name: "WeightKg", table: "UserPreferences");
        }
    }
}
