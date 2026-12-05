using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SportBooking.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddSlotDurationToCourts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Sân hiện có mặc định 60 phút (giữ nguyên hành vi cũ), sau đó cập nhật theo môn và loại sân.
            // Giá trị enum: SportType Football=1, Tennis=2, Basketball=4; CourtFormat Seven=2, Eleven=3, FullCourt=5
            migrationBuilder.AddColumn<int>(
                name: "SlotDurationMinutes",
                table: "Courts",
                type: "int",
                nullable: false,
                defaultValue: 60);

            migrationBuilder.Sql("UPDATE Courts SET SlotDurationMinutes = 90  WHERE SportType = 1 AND CourtFormat = 2;");  // bóng đá 7 người
            migrationBuilder.Sql("UPDATE Courts SET SlotDurationMinutes = 120 WHERE SportType = 1 AND CourtFormat = 3;");  // bóng đá 11 người
            migrationBuilder.Sql("UPDATE Courts SET SlotDurationMinutes = 90  WHERE SportType = 2;");                      // tennis
            migrationBuilder.Sql("UPDATE Courts SET SlotDurationMinutes = 90  WHERE SportType = 4 AND CourtFormat = 5;");  // bóng rổ cả sân
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SlotDurationMinutes",
                table: "Courts");
        }
    }
}
