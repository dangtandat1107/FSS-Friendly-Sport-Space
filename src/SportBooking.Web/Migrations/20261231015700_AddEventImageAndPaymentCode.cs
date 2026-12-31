using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SportBooking.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddEventImageAndPaymentCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Năm câu trả lời mới của trợ lý FSS. null = hồ sơ cũ chưa trả lời, cột cũ giữ nguyên
            migrationBuilder.AddColumn<int>(
                name: "Budget",
                table: "UserPreferences",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FreeTime",
                table: "UserPreferences",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Injury",
                table: "UserPreferences",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Intensity",
                table: "UserPreferences",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PartySize",
                table: "UserPreferences",
                type: "int",
                nullable: true);

            // Ảnh sự kiện do chủ sân tải lên
            migrationBuilder.AddColumn<string>(
                name: "ImageUrl",
                table: "Events",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            // Mã chuyển khoản phí sự kiện
            migrationBuilder.AddColumn<string>(
                name: "PaymentCode",
                table: "EventRegistrations",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            // Ảnh mẫu cho 2 sự kiện demo đã có sẵn trong database (cài mới thì DbSeeder tự gán). Chạy một lần, chỉ khi chưa có ảnh.
            // EXEC để SQL Server chưa kiểm tra cột mới khi biên dịch cả lô
            migrationBuilder.Sql("""
                EXEC(N'UPDATE Events SET ImageUrl = N''/images/events/giao-luu-cau-long.svg'' WHERE ImageUrl IS NULL AND Title = N''Giao lưu cầu lông cuối tuần''');
                EXEC(N'UPDATE Events SET ImageUrl = N''/images/events/ngay-hoi-bong-da.svg'' WHERE ImageUrl IS NULL AND Title = N''Ngày hội bóng đá sân 5''');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Budget",
                table: "UserPreferences");

            migrationBuilder.DropColumn(
                name: "FreeTime",
                table: "UserPreferences");

            migrationBuilder.DropColumn(
                name: "Injury",
                table: "UserPreferences");

            migrationBuilder.DropColumn(
                name: "Intensity",
                table: "UserPreferences");

            migrationBuilder.DropColumn(
                name: "PartySize",
                table: "UserPreferences");

            migrationBuilder.DropColumn(
                name: "ImageUrl",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "PaymentCode",
                table: "EventRegistrations");
        }
    }
}
