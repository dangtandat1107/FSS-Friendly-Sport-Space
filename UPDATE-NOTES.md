# Ghi chú cập nhật B2, B3, B4

Giải nén đè vào gốc repo. 28 file thay đổi/mới (file này không thuộc mã nguồn, không cần commit).

## File
- `src/SportBooking.Web/Views/Shared/_Layout.cshtml` [B2]: Nút quiz chỉ hiện cho Customer đã đăng nhập
- `src/SportBooking.Web/wwwroot/js/quiz.js` [B2]: Thêm câu chữ, câu hỏi ảnh, fallback khi ảnh thiếu/lỗi, ô credit
- `src/SportBooking.Web/wwwroot/css/site.css` [B2]: Kiểu ảnh quiz vuông 200px
- `src/SportBooking.Web/wwwroot/images/quiz/.gitkeep` (mới) [B2]: Giữ thư mục ảnh quiz
- `src/SportBooking.Web/Data/DbSeeder.cs` [B3]: Giá mới; chỉ đổi khi giá DB còn đúng giá seed cũ
- `src/SportBooking.Web/Controllers/CourtsController.cs` [B3+B4]: Lọc theo giá; lọc quận khớp đúng
- `src/SportBooking.Web/ViewModels/CourtViewModels.cs` [B3]: Thêm thuộc tính Price cho bộ lọc
- `src/SportBooking.Web/Views/Courts/Index.cshtml` [B3]: Hàng nút lọc "Giá / giờ"
- `src/SportBooking.Web/Views/Courts/Details.cshtml` [B3+B4]: Bảng giá theo số slot; format tiền
- `src/SportBooking.Web/Controllers/HomeController.cs` [B4]: Thêm action Error
- `src/SportBooking.Web/Views/Home/Error.cshtml` (mới) [B4]: Trang lỗi
- `src/SportBooking.Web/Controllers/BookingsController.cs` [B4]: Chặn xác nhận lại lịch đã hủy
- `src/SportBooking.Web/Extensions/DistrictFilter.cs` (mới) [B4]: So khớp quận (Quận 1 không ra Quận 10)
- `src/SportBooking.Web/Extensions/MoneyExtensions.cs` (mới) [B4]: ToVnd(): hiển thị 80.000
- `src/SportBooking.Web/Controllers/ProfileController.cs` [B4]: Format tiền
- `src/SportBooking.Web/Services/ChatbotService.cs` [B4]: Format tiền (chỉ phần hiển thị)
- `src/SportBooking.Web/Views/Admin/Index.cshtml` [B4]: Format tiền
- `src/SportBooking.Web/Views/Bookings/Manage.cshtml` [B4]: Format tiền
- `src/SportBooking.Web/Views/Bookings/My.cshtml` [B4]: Format tiền
- `src/SportBooking.Web/Views/Courts/Manage.cshtml` [B4]: Format tiền
- `src/SportBooking.Web/Views/Home/Index.cshtml` [B4]: Format tiền
- `src/SportBooking.Web/Views/Payments/Gateway.cshtml` [B4]: Format tiền
- `src/SportBooking.Web/Views/Products/Index.cshtml` [B4]: Format tiền
- `src/SportBooking.Web/Views/Products/Report.cshtml` [B4]: Format tiền
- `src/SportBooking.Web/Views/Profile/Index.cshtml` [B4]: Format tiền
- `src/SportBooking.Web/Views/Shared/_CalendarGrid.cshtml` [B4]: Format tiền
- `src/SportBooking.Web/Views/Shared/_CourtCard.cshtml` [B4]: Format tiền
- `src/SportBooking.Web/Views/Shared/_OrderBreakdown.cshtml` [B4]: Format tiền

## Biến .env cần có
SA_PASSWORD, SMTP_USER, SMTP_PASSWORD, BANK_NAME, BANK_BIN, BANK_ACCOUNT_NUMBER, BANK_ACCOUNT_NAME

## Chạy
    docker compose up -d --build

## Cảnh báo
1. Giá trong CSDL cũ sẽ đổi khi khởi động. Lịch đã đặt giữ tổng tiền cũ; lịch mới và mã QR dùng giá mới.
   Nếu chủ sân demo cố ý đặt lại đúng giá seed cũ, lần khởi động sau seeder sẽ đổi lại sang giá mới.
2. Sân slot 90/120 phút chỉ hiện 2 dòng giá (mỗi lần đặt tối đa 4 giờ).
3. Lịch chờ thanh toán đã hết hạn vẫn có thể bị xác nhận bằng request tự tạo, không qua kiểm tra trùng giờ
   (chỉ lịch đã hủy bị chặn).

## Ảnh quiz
Tải 9 file jpg vào `src/SportBooking.Web/wwwroot/images/quiz/` rồi build lại. Chưa có ảnh thì quiz tự hiện câu chữ thay thế.

| File | Vận động viên |
|---|---|
| caulong-1.jpg | Viktor Axelsen |
| caulong-2.jpg | Lin Dan |
| caulong-3.jpg | Nguyễn Tiến Minh |
| bongda-1.jpg | Cristiano Ronaldo |
| bongda-2.jpg | Lionel Messi |
| tennis-1.jpg | Novak Djokovic |
| tennis-2.jpg | Serena Williams |
| bongro-1.jpg | LeBron James |
| bongro-2.jpg | Stephen Curry |

Chỉ dùng ảnh giấy phép mở; ghi tác giả + giấy phép vào ô `credit` trong `wwwroot/js/quiz.js`.

## Kiểm tra
View đã compile (dùng service giả lập); controller và seeder chưa compile; app chưa chạy, 4 luồng lõi chưa test.
