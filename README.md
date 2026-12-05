# FSS - Friendly Sport Space

Hệ thống đặt lịch sân thể thao (cầu lông, bóng đá, tennis, pickleball, bóng rổ) - Đồ án chuyên ngành Công nghệ phần mềm, HUTECH.

> Trạng thái: **đang phát triển (tuần 8)**. Đã xong toàn bộ nghiệp vụ lõi, thanh toán tự động qua mã QR VCB, tài liệu thiết kế (ERD, Use Case, Class, Activity) và báo cáo ĐACN. Chưa có unit test, chưa triển khai public HTTPS, phần AI còn ở giai đoạn ý tưởng.

## Tiến độ theo tuần

### Tuần 1 - Đăng ký và tìm hiểu
- Đăng ký đề tài: hệ thống đặt lịch sân thể thao
- Tìm hiểu yêu cầu đề cương, chốt bộ công nghệ (ASP.NET Core MVC, EF Core, SQL Server, Docker)
- Xác định 4 actor (Khách hàng, Chủ sân, Nhân viên sân, Admin) và hướng tích hợp AI (chatbot đặt sân, dự báo giờ cao điểm)

### Tuần 2 - Tạo repository và xây dựng cơ sở dữ liệu
- Tạo repository GitHub, cấu hình `.gitignore`, quy ước Conventional Commits
- Dựng khung dự án ASP.NET Core 8 MVC, thiết kế CSDL Code-First và migration đầu tiên
- Xác thực và phân quyền 4 vai trò bằng ASP.NET Core Identity, có dữ liệu mẫu và tài khoản demo
- Nghiệp vụ đặt sân: tìm sân, xem lịch trống, đặt sân, hủy lịch, chủ sân duyệt lịch, Admin xem thống kê
- Chống đặt trùng giờ bằng transaction mức Serializable
- Trang hồ sơ cá nhân, đổi mật khẩu, quên mật khẩu bằng mã xác nhận gửi qua Gmail
- Đổi tên thương hiệu thành FSS (Friendly Sport Space)

### Tuần 3 - Đóng gói, khảo sát và thiết kế
- Đóng gói bằng Docker Compose (web + SQL Server), chạy thành công, có health check `/health` và Serilog
- Khảo sát các ứng dụng đặt sân tương tự (Playo, Play Space, Hi5Sport, Skedda, Playtomic) để bổ sung tính năng
- Chốt lộ trình 15 hạng mục từ dễ đến khó, mở rộng phạm vi: order nước kèm, khuyến mãi, nhân viên sân, ghi nhận sự cố, chuỗi tập luyện, 2 chức năng AI

### Tuần 4 - Thanh toán và nâng cấp giao diện
- Thanh toán giả lập bằng chuyển khoản, giữ chỗ 15 phút (lịch chờ thanh toán quá hạn thì giờ được trả về trống); thêm bảng `Payments`, cột `ExpiresAt` và migration
- Cấu hình tài khoản nhận tiền (User Secrets hoặc `.env`), tạo mã QR VCB (Vietcombank) tự điền số tiền và nội dung chuyển khoản
- Hủy lịch đã thanh toán thì giao dịch chuyển sang "Đã hoàn tiền" (chỉ ghi nhận trạng thái, không hoàn tiền thật)
- Nâng cấp giao diện, thêm môn pickleball và bóng rổ (nay có 5 môn), ảnh sân theo môn

### Tuần 5 - Hoàn thiện trải nghiệm và tính năng mới
- Ảnh minh họa cho từng môn; đổi ảnh đại diện ở trang hồ sơ (JPG, PNG, WEBP, tối đa 2 MB)
- Loại sân và mặt sân theo từng môn, bộ lọc tìm sân nhiều bước, chủ sân tải ảnh riêng cho từng sân
- Môn Bóng đá: bỏ bộ lọc và lựa chọn trong nhà/ngoài trời (luôn là sân ngoài trời)
- Đánh giá sân từ 1 đến 5 sao sau giờ chơi, điểm trung bình trên thẻ sân (bảng `Reviews`, migration `AddReviews`)
- Lịch đặt sân dạng lưới (hàng là sân, cột là khung giờ; xanh còn trống, đỏ đã đặt, vàng đang thanh toán)
- Toast khi đặt sân thành công kèm mã đơn FSS-XXXXX
- Giao diện tối, lưu lựa chọn trong `localStorage`
- Chuỗi tập luyện (Streak) cho phép nghỉ xen kẽ (hạn giữ chuỗi 3 ngày), thống kê cá nhân và huy hiệu (bảng `UserStats`, `Badges`, `UserBadges`)
- Đặt nước uống kèm khi đặt sân (hộp thoại chọn đồ uống trên lịch lưới, khuyến mãi tự động, đơn nước trong thanh toán, Lịch của tôi, trang quản lý đồ uống của chủ sân và danh sách đơn nước cho nhân viên) (bảng `Products`, `BookingItems`, `Promotions`, migration `AddDrinkOrders`)
- Ghi nhận sự cố trên sân và vai trò Nhân viên sân (Staff): luồng SOS trong giờ chơi và luồng phản hồi sau giờ chơi, SLA, tự động leo thang lên Admin (bảng `Staffs`, `Incidents`, `IncidentLogs`, migration `AddIncidents`)

### Tuần 6 - Tài liệu thiết kế (ERD, UML, báo cáo)
- Hoàn thiện ERD trên Case Studio: 16 bảng, 23 quan hệ, có self-referencing `Incidents.DuplicateOfId`, PK=FK ở `UserStats`, PK kép ở `AspNetUserRoles` và `UserBadges`
- Vẽ Use Case Diagram tổng quát và phân rã nhóm Đặt sân (PlantUML, đen trắng, có include/extend/generalization)
- Vẽ Class Diagram: 16 entity + 6 service (BookingService, PaymentService, VietQrService, PromotionService, IncidentService, StreakService)
- Vẽ 3 Activity Diagram có swimlane (User / Frontend / Backend & Database): Đặt sân multi-slot, Báo sự cố SOS, Cập nhật Streak
- Biên soạn báo cáo ĐACN hoàn chỉnh (5 chương, tài liệu tham khảo, phụ lục) bằng python-docx, định dạng chuẩn HUTECH

### Tuần 7 - Nâng cấp UI/UX và slot duration theo môn
- Hiệu ứng hover phóng to ảnh môn thể thao trên trang chủ (CSS transform + transition, không dùng JS)
- Nút chuyển đổi Dark/Light to hơn, phần "Còn trống / Đã đặt" trên lịch lưới tăng kích thước
- Bỏ nút "Xem lịch trống" nhỏ bất tiện; toàn bộ card sân (kể cả ảnh) click được → vào thẳng trang đặt sân
- Giờ hoạt động động: nếu hiện tại là 8:00 thì lưới bắt đầu từ 8:00 đến 22:00, nếu 16:00 thì từ 16:00 đến 22:00 (giữ CloseHour = 22:00)
- **Slot duration theo thời gian thi đấu chuẩn từng môn** (thêm cột `SlotDurationMinutes` vào bảng `Courts`, migration `AddSlotDurationToCourts`):
  - Bóng đá 5 người: 60 phút
  - Bóng đá 7 người: 90 phút (luật 2×30' + nghỉ)
  - Bóng đá 11 người: 120 phút (luật 2×45' + nghỉ)
  - Tennis: 90 phút
  - Bóng rổ 5×5: 90 phút
  - Bóng rổ 3×3, Cầu lông, Pickleball: 60 phút
- Validation "slot liên tiếp" thay cho "giờ liên tiếp" trong `BookingService.CreateMultiSlotBookingAsync`; tính giá `TotalPrice = (SlotDurationMinutes / 60) × PricePerHour × số slot`

### Tuần 8 - Thanh toán tự động và Dashboard số liệu (đang làm)
- **Thanh toán tự động**: khách quét mã QR VCB → bấm "Đã chuyển khoản" → hệ thống tự động `Payment.Status = Paid`, `Booking.Status = Confirmed`, gọi `PromotionService.QuoteAsync` để áp khuyến mãi, gọi `StreakService.UpdateStreakAsync` để cộng chuỗi. Owner không còn phải bấm xác nhận thủ công, chỉ nhận thông báo "Có sân mới được đặt"
- **Dashboard số liệu cho Staff/Owner/Admin**: route `/Courts/Dashboard/{id}`, `[Authorize(Roles = "CourtOwner,Staff,Admin")]`. Khi Staff/Admin/Owner bấm vào sân → hiện biểu đồ doanh thu, tổng giờ đã đặt, số lượt booking, giờ cao điểm, bar chart 7 ngày (Chart.js) thay vì lịch trống như Customer
- Bỏ trạng thái "Chờ xác nhận" trong dashboard Owner, thay bằng tab "Sân mới đặt"

## Công nghệ
- ASP.NET Core 8 MVC, Razor Views, Bootstrap 5
- Entity Framework Core (Code-First, Migrations) + SQL Server
- ASP.NET Core Identity (phân quyền theo vai trò)
- Serilog (log có cấu trúc), health check `/health`
- JavaScript thuần cho lịch lưới, toast, giao diện tối, Chart.js (CDN) cho dashboard
- Docker, Docker Compose
- PlantUML cho sơ đồ UML, Case Studio cho ERD, python-docx cho báo cáo

## Chức năng đã có

**Khách hàng**
- Đăng ký, đăng nhập, quên mật khẩu bằng mã xác nhận gửi qua email, đổi mật khẩu
- Trang hồ sơ cá nhân: sửa họ tên, số điện thoại, đổi ảnh đại diện, xem thống kê và lịch sắp tới
- Giao diện theo từng môn (màu và hình mặt sân riêng), tìm sân theo môn, loại sân, mặt sân, vị trí (trong nhà/ngoài trời, trừ bóng đá) và quận
- Xem lịch trống theo ngày (lưới bắt đầu từ giờ hiện tại đến 22:00), đặt sân theo slot duration của từng môn (bóng đá 7 người = 90 phút, 11 người = 120 phút, v.v.). Lịch đã thanh toán chỉ hủy được trước giờ chơi ít nhất 2 giờ; lịch chưa thanh toán hủy lúc nào cũng được
- Thanh toán chuyển khoản qua mã QR VCB (Vietcombank) tự điền số tiền và nội dung, giữ chỗ 15 phút. Khách báo đã chuyển khoản → hệ thống tự xác nhận, không cần owner duyệt
- Báo sự cố: bấm SOS khi đang trong giờ chơi, hoặc gửi phản hồi, khiếu nại trong 48 giờ sau khi hết giờ chơi
- Chuỗi tập luyện: icon 🔥, lời động viên theo số ngày, cảnh báo hạn giữ chuỗi khi đang nghỉ, thống kê (ngày tập tháng này và năm nay, chuỗi hiện tại và dài nhất, ngày nghỉ hợp lý đã dùng, tổng số lần đặt), huy hiệu 🌱 ⚔️ 🛡️ 👑 ở trang Hồ sơ

**Chủ sân**
- Thêm, sửa sân (kèm loại sân, mặt sân, slot duration, ảnh riêng), đổi trạng thái bảo trì
- Nhận thông báo sân mới đặt (thanh toán tự động, không cần duyệt thủ công)
- Dashboard số liệu: doanh thu, giờ đã đặt, lượt booking, giờ cao điểm, biểu đồ tuần/tháng
- Tạo tài khoản nhân viên và giao sân phụ trách; xem sự cố của sân mình (có đồng hồ đếm ngược SLA), phản hồi và đề xuất bồi thường; thấy cảnh báo sự cố cơ sở vật chất chưa xử lý ngay trong trang Quản lý sân
- Quản lý đồ uống: thêm/sửa/xóa sản phẩm, xem báo cáo doanh thu bán nước

**Nhân viên sân (Staff)**
- Chỉ thấy và xử lý sự cố của các sân được giao (tiếp nhận, đang xử lý, hoàn tất)
- Xem đơn nước cần chuẩn bị theo khung giờ, đánh dấu Đã chuẩn bị / Đã giao / Không nhận
- Xem dashboard số liệu sân được giao
- Không có quyền duyệt lịch, quản lý sân hay đóng và từ chối báo cáo

**Admin**
- Thống kê tổng quan (số người dùng, sân, lượt đặt, doanh thu đã xác nhận), danh sách người dùng
- Nhận các sự cố bị leo thang do quá hạn tiếp nhận (qua email và tab "Đã leo thang"), xem toàn bộ sự cố
- Xem dashboard số liệu toàn hệ thống

**Kỹ thuật**
- Chống đặt trùng giờ bằng transaction mức Serializable (`Services/BookingService.cs`)
- Quên mật khẩu: mã 6 chữ số, hết hạn sau vài phút, giới hạn số lần gửi và số lần nhập sai
- Mật khẩu được băm, mọi form POST có chống CSRF, kiểm tra quyền sở hữu dữ liệu

## Tiến độ so với yêu cầu đề cương

| Hạng mục | Trạng thái |
|---|---|
| Nghiệp vụ, 4 actor, xác thực và phân quyền | Đã có |
| CSDL quan hệ, quản trị (16 bảng, 23 quan hệ) | Đã có |
| Thống kê cơ bản (4 chỉ số tổng quan) | Đã có |
| Docker Compose một lệnh | Đã có (web + SQL Server) |
| Serilog, health check, README | Đã có |
| Thanh toán | Đã có: QR VCB (Vietcombank) tự điền số tiền và nội dung, hệ thống tự xác nhận khi khách báo đã chuyển. MoMo chưa tích hợp |
| Đánh giá sân, lịch dạng lưới, toast, giao diện tối | Đã có |
| Ghi nhận sự cố và nhân viên sân | Đã có (2 luồng SOS + Feedback, SLA, escalation, TrustScore, gộp trùng) |
| Chuỗi tập luyện (Gamification) và huy hiệu | Đã có (grace period 3 ngày, 4 badge) |
| Đặt nước kèm và khuyến mãi (Upselling) | Đã có (BulkQuantityGift, StreakFreeWater, snapshot giá) |
| Slot duration theo thời gian thi đấu chuẩn từng môn | Đã có (tuần 7) |
| Dashboard số liệu cho Staff/Owner/Admin | Đang làm (tuần 8) |
| Thanh toán tự động (bỏ owner duyệt thủ công) | Đang làm (tuần 8) |
| Tài liệu thiết kế (ERD, Use Case, Class, Activity) | Đã có trong `docs/` (tuần 6) |
| Báo cáo ĐACN | Đã có (tuần 6) |
| Unit test | Chưa (repo chưa có project test) |
| Thống kê nâng cao theo thời gian, theo sân | Đã có một phần (dashboard tuần/tháng) |
| Cache dữ liệu, hàng đợi, thời gian thực (SignalR), reverse proxy HTTPS | Chưa. `IMemoryCache` hiện chỉ dùng để giới hạn thử mã quên mật khẩu. Đã có 2 tiến trình nền (leo thang sự cố quá hạn 30 giây, đánh dấu đơn nước không nhận 5 phút); thông báo SOS dùng polling 15 giây |
| Phần AI (chatbot đặt sân, tư vấn môn thể thao, dự báo giờ cao điểm) | Chưa |
| Triển khai public có HTTPS | Chưa |

## Chạy local bằng Visual Studio
Yêu cầu: Visual Studio với workload *ASP.NET and web development*, SQL Server (hoặc LocalDB).

1. Mở `src/SportBooking.Web/SportBooking.Web.csproj`.
2. Sửa chuỗi kết nối `ConnectionStrings:Default` trong `appsettings.json` cho đúng máy của bạn, ví dụ:
Server=localhost;Database=SportBooking;Trusted_Connection=True;TrustServerCertificate=True
3. Nhấn F5. Ứng dụng tự áp dụng migration và tạo dữ liệu mẫu ở lần chạy đầu.

Nếu sửa Model, tạo migration mới trong Package Manager Console: `Add-Migration TenMigration` rồi `Update-Database`.

## Chạy bằng Docker (một lệnh)
```bash
cp .env.example .env     # điền SA_PASSWORD (và SMTP nếu cần gửi mail)
docker compose up --build

Mở http://localhost:8080. Health check: http://localhost:8080/health
