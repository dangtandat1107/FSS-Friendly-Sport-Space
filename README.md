```markdown
# FSS - Friendly Sport Space

> Hệ thống đặt lịch sân thể thao tích hợp AI — Đồ án chuyên ngành, Đại học Công nghệ TP.HCM (HUTECH).

**Trạng thái:** Hoàn thiện tính năng (tuần 10/12). Đang trong giai đoạn tài liệu & chuẩn bị bảo vệ.

FSS giúp người chơi tìm sân, xem giờ trống theo thời gian thực, đặt nhiều khung giờ liên tiếp, thanh toán nhanh bằng mã QR ngân hàng và nhận gợi ý môn thể thao phù hợp từ trợ lý AI. Hệ thống có giao diện và chức năng riêng cho người chơi, chủ sân, nhân viên trực sân và quản trị viên.

---

## ✨ Tính năng nổi bật

### Người chơi (Customer)
- Tìm & lọc sân theo môn, quận, khung giờ; xem lịch trống theo ngày.
- Đặt nhiều khung giờ liên tiếp; thời lượng mỗi slot tự động theo luật từng môn (cầu lông 60', bóng đá 11 người 90',...).
- Đặt nước uống & phụ kiện kèm sân, với khuyến mãi tự động (mua 6 chai tặng 1, chuỗi tập tặng nước).
- Thanh toán tự động qua mã QR ngân hàng — hệ thống xác nhận khi khách báo đã chuyển, không cần chủ sân duyệt.
- Gamification: chuỗi tập (Streak), huy hiệu (Badge), thống kê cá nhân.
- Báo sự cố khẩn cấp (SOS) với thời hạn tiếp nhận.
- Đánh giá sân; nhận phản hồi từ chủ sân/nhân viên.
- **Trợ lý AI**: tư vấn chọn môn theo thể trạng (chiều cao, cân nặng, BMI chuẩn châu Á), mục tiêu, tiền sử khớp; nhắc quay lại khi đứt chuỗi; hỏi phản hồi sau buổi tập để điều chỉnh gợi ý.

### Chủ sân (Owner) / Nhân viên (Staff)
- Quản lý sân, giá, giờ hoạt động, nhân viên trực.
- Quản lý đồ uống, đơn nước, sự cố.
- Dashboard số liệu: doanh thu, lượt đặt, giờ cao điểm, biểu đồ tuần/tháng.
- Gom đánh giá của mọi sân vào một trang, phản hồi từng đánh giá.

### Quản trị viên (Admin)
- Giám sát toàn hệ thống, thống kê tổng, quản lý người dùng/sân/sự cố.

### Chung
- Giao diện sáng/tối (dark mode), responsive mobile.
- Trang Câu hỏi thường gặp (FAQ), Giới thiệu (About).

---

## 🧱 Công nghệ

| Lớp | Công nghệ |
|-----|-----------|
| Backend | .NET 8, ASP.NET Core MVC |
| ORM | Entity Framework Core (Code-First) |
| CSDL | Microsoft SQL Server |
| Xác thực | ASP.NET Core Identity (4 vai trò) |
| Frontend | Bootstrap 5, JavaScript thuần, Chart.js |
| Tài liệu | Case Studio (lược đồ CSDL), PlantUML (Use Case / Activity) |

---

## 🚀 Cài đặt & chạy

Yêu cầu: .NET 8 SDK, SQL Server (hoặc LocalDB), Visual Studio 2022.

```bash
git clone https://github.com/dangtandat1107/FSS-Friendly-Sport-Space.git
cd FSS-Friendly-Sport-Space

# Cấu hình chuỗi kết nối (nếu khác mặc định)
# dotnet user-secrets set "ConnectionStrings:DefaultConnection" "..."

# Cấu hình email (bắt buộc cho tính năng quên mật khẩu)
dotnet user-secrets set "Email:User" "fss.hutech@gmail.com"
dotnet user-secrets set "Email:Password" "<app-password-16-ky-tu>"

# Chạy (migration + seed tự động khi khởi động)
dotnet run --project src/SportBooking.Web
```

Mở `https://localhost:49888`.

> 💡 **Ghi chú:** Mail xác nhận quên mật khẩu có thể rơi vào thư **Spam** ở lần gửi đầu (do tài khoản gửi mới). Người dùng nên kiểm tra cả mục Spam.

---

## 👤 Tài khoản demo

| Vai trò | Email | Ghi chú |
|---------|-------|---------|
| Quản trị | `admin@demo.com` | Toàn quyền |
| Chủ sân | `owner@demo.com` | Sở hữu bộ sân demo |
| Nhân viên | `staff@demo.com` | Được giao sân |
| Người chơi | `customer@demo.com` | Có lịch sử & chuỗi tập |

*(Mật khẩu xem trong `Data/DbSeeder.cs`.)*

---

## 📁 Cấu trúc thư mục

```
src/SportBooking.Web/
├── Controllers/      # MVC controllers
├── Models/           # Entities + Enums
├── Data/             # DbContext, DbSeeder, migrations
├── Services/         # Nghiệp vụ (Promotion, Streak, Chatbot, Email,...)
├── ViewModels/       # ViewModel theo trang
├── Views/            # Razor views
└── wwwroot/
    ├── css/          # site.css, dark.css, courts.css,...
    ├── js/           # order-drinks.js, chatbot.js,...
    └── images/       # logo, favicon, ảnh sân, ảnh sản phẩm
```

---

## 🗓️ Tiến độ theo tuần

- **Tuần 1-2:** Đăng ký/đăng nhập (Identity), phân quyền 4 vai trò, CRUD sân, trang chủ.
- **Tuần 3-4:** Đặt sân theo khung giờ, chống trùng slot, trang chi tiết sân.
- **Tuần 5-6:** Đồ uống kèm sân, khuyến mãi server-side, thanh toán QR.
- **Tuần 7:** Gamification (Streak, Badge), sự cố SOS, đánh giá.
- **Tuần 8:** Đánh giá công việc 60% — được tiếp tục.
- **Tuần 9:** Trợ lý AI tư vấn chọn môn (BMI + thể trạng), thanh toán tự động, gom đánh giá & phản hồi.
- **Tuần 10:** Hoàn thiện UI/UX (logo, hero, nền, FAQ, trang chủ), seed đồ uống theo môn.
- **Tuần 11-12:** Tài liệu thiết kế (lược đồ CSDL, Use Case, Activity), báo cáo, chuẩn bị bảo vệ.

---

## 📚 Tài liệu

- **Lược đồ quan hệ CSDL:** 19 bảng, 27 quan hệ (vẽ trong Case Studio).
- **Sơ đồ ERD mức logic:** PlantUML.
- **Use Case / Activity:** PlantUML.
- Báo cáo chi tiết xem trong file Word đính kèm.

---

## ⚠️ Hạn chế & hướng phát triển

- Trợ lý AI là hệ chuyên gia luật (rule-based), chưa dùng mô hình ngôn ngữ lớn.
- Thanh toán mô phỏng theo luồng báo-chuyển-khoản, chưa tích hợp cổng thanh toán thật.
- Template email dùng inline style, cần cập nhật thủ công khi đổi theme.
- Hướng phát triển: tích hợp API thanh toán thật, nâng cấp chatbot sang LLM, app di động.

---

© 2026 FSS - Friendly Sport Space.
```
