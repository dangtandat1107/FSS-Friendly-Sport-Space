# Giao diện mới cho trang Đăng nhập / Đăng ký (FSS)

Chỉ đổi view và CSS, không đụng file .cs. Được tạo trên commit 44e25c7.
Lưu ý: chưa chạy dotnet build / docker compose / test thật, bạn cần tự kiểm tra.

Giải nén ZIP ra một thư mục riêng, rồi chọn MỘT trong hai cách.

## Cách 1: git apply (nhanh nhất)
Chép `fss-auth-ui.patch` vào thư mục gốc repo, rồi chạy:

    git apply fss-auth-ui.patch

Xong có thể xóa file patch.

## Cách 2: chép từng file (ghi đè)
Chép vào đúng đường dẫn tính từ thư mục gốc repo:

- src/SportBooking.Web/Views/Account/Login.cshtml
- src/SportBooking.Web/Views/Account/Register.cshtml
- src/SportBooking.Web/wwwroot/css/site.css

Cách này ghi đè cả file. Nếu bạn đã sửa các file trên sau commit 44e25c7, hãy dùng cách 1.

## Sau đó
Ở thư mục chứa file compose:

    docker compose up -d --build

## Test
- Đăng nhập customer@demo.com / Customer@123: vào được trang chủ.
- Đăng nhập owner@demo.com / Owner@123: vào được dashboard chủ sân.
- Đăng ký một tài khoản mới.
- Bấm nút con mắt để hiện/ẩn mật khẩu.
- Thu màn hình còn 375px: layout không vỡ.

Nếu vẫn thấy giao diện cũ, nhấn Ctrl+F5.
