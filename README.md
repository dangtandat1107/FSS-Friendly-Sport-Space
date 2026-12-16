# Update 25: email quên mật khẩu, hero background, nền hệ thống, footer

Giả định đã áp update 24 (trang chủ v9). Giải nén, ghi đè lên project (giữ đường dẫn src/...), build và chạy lại.

File đổi (5):
- src/SportBooking.Web/Controllers/AccountController.cs (chỉ HTML body email quên mật khẩu)
- src/SportBooking.Web/Views/Shared/_Layout.cshtml (chỉ dòng chữ cuối footer)
- src/SportBooking.Web/Views/Home/Index.cshtml (bọc 3 khối trang chủ bằng section.fss-band)
- src/SportBooking.Web/wwwroot/css/site.css (cuối file: /* FSS BG v9 */)
- src/SportBooking.Web/wwwroot/css/dark.css (cuối file: /* FSS BG v9 */)

Ảnh cần tự thêm (không nằm trong zip): wwwroot/images/logo.png, logo-full.png, favicon.png, hero-bg.jpg
Không đổi schema, không migration, không đổi luồng sinh mã/hết hạn/giới hạn lần của quên mật khẩu.
