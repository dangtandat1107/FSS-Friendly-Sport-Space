Dưới đây là README.md mới, cập nhật đến tuần 8, thay VietQR/MoMo thành QR VCB (Vietcombank), ghi nhận đầy đủ những gì anh em mình đã làm qua các prompt. Bạn copy nguyên khối này đè lên README cũ trên GitHub là xong.

```markdown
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
   ```
   Server=localhost;Database=SportBooking;Trusted_Connection=True;TrustServerCertificate=True
   ```
3. Nhấn F5. Ứng dụng tự áp dụng migration và tạo dữ liệu mẫu ở lần chạy đầu.

Nếu sửa Model, tạo migration mới trong Package Manager Console: `Add-Migration TenMigration` rồi `Update-Database`.

## Chạy bằng Docker (một lệnh)
```bash
cp .env.example .env     # điền SA_PASSWORD (và SMTP nếu cần gửi mail)
docker compose up --build
```
Mở http://localhost:8080. Health check: http://localhost:8080/health

## Tài khoản demo
| Vai trò | Email | Mật khẩu |
|---|---|---|
| Admin | admin@demo.com | Admin@123 |
| Chủ sân | owner@demo.com | Owner@123 |
| Khách hàng | customer@demo.com | Customer@123 |
| Nhân viên sân | staff@demo.com | Staff@123 |

Bạn cũng có thể tự đăng ký tài khoản Khách hàng hoặc Chủ sân ở trang Đăng ký. Tài khoản khách demo có sẵn 3 lịch đã qua (2 lịch đã đánh giá, 1 lịch chưa) để thử luồng đánh giá.

## Cấu hình gửi email (quên mật khẩu)
Dùng Gmail SMTP với **App Password** của Google (không dùng mật khẩu Gmail thật).

- Chạy local: dùng User Secrets (chuột phải project, *Manage User Secrets*):
  ```json
  { "Email": { "User": "your@gmail.com", "Password": "app-password-16-ky-tu" } }
  ```
- Chạy Docker: đặt `SMTP_USER` và `SMTP_PASSWORD` trong file `.env`.

Không commit mật khẩu hay file `.env` lên GitHub. Nếu chưa cấu hình, ở môi trường Development nội dung email (có mã xác nhận) sẽ được ghi ra log.

## Loại sân, mặt sân và slot duration theo từng môn
Mỗi sân có loại sân, mặt sân, vị trí (trong nhà hoặc ngoài trời; riêng Bóng đá luôn là ngoài trời) và **slot duration** (thời lượng một lần đặt, theo thời gian thi đấu chuẩn của môn). Các lựa chọn phụ thuộc vào môn:

| Môn | Loại sân | Mặt sân | Slot duration |
|---|---|---|---|
| Bóng đá | Sân 5, sân 7, sân 11 người | Cỏ nhân tạo, cỏ tự nhiên | 60 / 90 / 120 phút |
| Bóng rổ | Nửa sân (3x3), cả sân (5x5) | Sàn gỗ, sân cứng | 60 / 90 phút |
| Tennis | Không chia | Sân cứng, đất nện | 90 phút |
| Cầu lông | Không chia | Thảm nhựa PVC, sàn gỗ | 60 phút |
| Pickleball | Không chia (đánh đơn hay đôi đều dùng chung một loại sân) | Sân cứng, sàn gỗ | 60 phút |

Khách tìm sân theo từng bước: chọn môn, rồi chọn loại sân, mặt sân, trong nhà hoặc ngoài trời (trừ bóng đá). Chủ sân chọn các thuộc tính này và tải ảnh riêng cho từng sân khi thêm hoặc sửa sân (ảnh lưu tại `wwwroot/uploads/courts`, không có ảnh riêng thì dùng ảnh chung của môn).

Lịch dạng lưới hiển thị cột theo slot duration của sân. Ví dụ sân bóng đá 7 người (90 phút/slot): 17:00, 18:30, 20:00, 21:30. Sân cầu lông (60 phút/slot): 17:00, 18:00, 19:00, 20:00, 21:00.

## Ảnh môn thể thao và ảnh đại diện
- Mỗi môn có ảnh minh họa mặc định trong `wwwroot/images/sports`. Muốn dùng ảnh thật, đặt ảnh vào cùng thư mục với tên `photo-badminton.jpg`, `photo-football.jpg`, `photo-tennis.jpg`, `photo-pickleball.jpg`, `photo-basketball.jpg` (cũng nhận `.png`, `.webp`). Hệ thống tự ưu tiên ảnh thật. Chỉ dùng ảnh có bản quyền cho phép (ví dụ Unsplash, Pexels, Pixabay).
- Người dùng đổi ảnh đại diện ở trang hồ sơ (JPG, PNG, WEBP, tối đa 2 MB). Ảnh lưu tại `wwwroot/uploads/avatars` (đã nằm trong `.gitignore`), chạy Docker thì được giữ trong volume `avatars`.

## Cấu hình tài khoản nhận tiền (thanh toán)
Mặc định trang thanh toán hiển thị dữ liệu minh họa. Muốn thử với tài khoản thật, đặt trong User Secrets (chạy local) hoặc file `.env` (Docker), không ghi vào code:

```json
{ "Payment": { "Bank": { "BankName": "Vietcombank", "BankBin": "970436", "AccountNumber": "...", "AccountName": "..." } } }
```

`BankBin` 970436 là mã BIN của Vietcombank, dùng để tạo mã QR VCB tự điền số tiền và nội dung chuyển khoản. Tên service trong code vẫn là `VietQrService` (chưa đổi tên cho khớp thực tế, sẽ refactor ở phiên bản sau).

**Luồng thanh toán tự động** (từ tuần 8): khách quét QR → chuyển khoản → bấm "Đã chuyển khoản" → hệ thống tự động xác nhận `Payment.Status = Paid`, `Booking.Status = Confirmed`, gọi `PromotionService.QuoteAsync` để áp khuyến mãi và `StreakService.UpdateStreakAsync` để cộng chuỗi. Chủ sân không cần đối soát thủ công, chỉ nhận thông báo "Có sân mới được đặt".

## Đánh giá sân và lịch dạng lưới
- **Đánh giá:** sau khi khung giờ của một lịch đã xác nhận kết thúc, khách vào "Lịch của tôi" bấm "Đánh giá" để chấm 1 đến 5 sao và để lại bình luận (không bắt buộc). Mỗi lịch chỉ đánh giá một lần. Dữ liệu lưu ở bảng `Reviews` (`Id, CustomerId, CourtId, BookingId, Rating, Comment, CreatedAt`), điểm trung bình hiện trên thẻ sân (ví dụ `4.8⭐`) và danh sách đánh giá hiện ở trang chi tiết sân.
- **Lịch dạng lưới:** trang chi tiết sân hiển thị bảng sân × khung giờ. Ô xanh là còn trống, đỏ là đã đặt, vàng là đang có người thanh toán (giữ chỗ tối đa 15 phút). Bấm ô xanh để mở hộp thoại đặt sân. Khi xem hôm nay, các cột giờ đã qua được ẩn (lưới bắt đầu từ giờ hiện tại đến giờ đóng cửa 22:00); xem ngày khác thì hiện đủ từ 6:00 (`CalendarVm.FirstVisibleHour`).
- Dữ liệu mẫu có sẵn 3 lịch đã qua của `customer@demo.com` (2 lịch đã có đánh giá, 1 lịch chưa) để thử ngay luồng đánh giá.

## Thông báo, giao diện tối và hover ảnh
- **Toast:** đặt sân thành công thì góc phải trên hiện "✅ Đặt sân thành công! Mã đơn: FSS-00042", tự ẩn sau 4 giây (bấm để đóng sớm). Mã đơn là `FSS-` cộng Id lịch đặt 5 chữ số (thuộc tính `Booking.Code`, không thêm cột). Server đặt `TempData["Toast"]`, `wwwroot/js/site.js` hiển thị; trong JS gọi `showToast("nội dung")` để dùng cho chỗ khác.
- **Giao diện tối:** nút mặt trăng/mặt trời ở thanh trên cùng (kích thước đã tăng ở tuần 7), lưu lựa chọn trong `localStorage` (khóa `fss-theme`), áp dụng cho cả khách hàng, chủ sân và admin. Màu nằm ở `wwwroot/css/dark.css`.
- **Hover ảnh trang chủ:** card môn thể thao phóng to nhẹ (scale 1.05) khi di chuột, transition 0.3s, có shadow. Toàn bộ card sân click được → vào thẳng trang đặt sân (bỏ nút "Xem lịch trống" nhỏ bất tiện).
- **Bóng đá:** môn Bóng đá không có bộ lọc và lựa chọn trong nhà/ngoài trời (luôn là ngoài trời). Quy tắc nằm ở `CourtOptions.HasIndoorOption`.

## Ghi nhận sự cố
Một bảng `Incidents` cho cả hai luồng, phân biệt bằng `IsRealTime`. Server tự xác định luồng bằng cách so giờ hiện tại với khung giờ của lịch đã xác nhận (`IncidentService.CreateIncidentAsync`), không tin dữ liệu client.

| | Luồng 1: SOS | Luồng 2: Phản hồi, khiếu nại |
|---|---|---|
| Khi nào | Đang trong giờ chơi | Trong 48 giờ sau khi hết giờ chơi |
| Khách nhập | Loại sự cố, mô tả, ảnh | Lý do (danh sách chọn), mô tả, ảnh |
| Mức độ và hạn tiếp nhận | Y tế, an ninh: Critical 5 phút. Còn lại: High 15 phút | Medium 24 hoặc 48 giờ, Low 72 giờ |
| Thông báo | Toast trên màn hình nhân viên và chủ sân (cập nhật mỗi 15 giây), nút gọi 115 | Email cho chủ sân; chủ sân phản hồi và đề xuất bồi thường, khách nhận email |

- **Trạng thái:** Mới báo, Đã tiếp nhận, Đang xử lý, Đã xử lý xong, Đã đóng. Thêm Đã leo thang (hệ thống tự đặt) và Bị từ chối. Tiến trình nền quét mỗi 30 giây: báo cáo còn "Mới báo" quá hạn tiếp nhận thì tự chuyển "Đã leo thang" và gửi email Admin. Mọi thay đổi ghi vào `IncidentLogs` (ai, làm gì, lúc nào).
- **Phân quyền:** nhân viên chỉ thấy sân được giao; chỉ chủ sân và Admin được từ chối, đóng và phản hồi bồi thường.
- **Chống lạm dụng:** mỗi lịch tối đa 1 SOS và 1 phản hồi (chỉ mục duy nhất trong database), tối đa 3 báo cáo mỗi khách trong 24 giờ, quá 48 giờ sau giờ chơi thì không nhận. Điểm uy tín `TrustScore` của khách (mặc định 100): báo cáo bị từ chối trừ 10, được xử lý xong cộng 2, dưới 50 thì không gửi được (trừ SOS y tế).
- **Báo trùng:** chỉ gộp sự cố cơ sở vật chất của cùng một sân trong cùng khoảng thời gian (60 phút với SOS, 24 giờ với phản hồi); báo cáo gốc được xử lý, các báo cáo trùng đi theo (`DuplicateOfId` self-referencing). Sự cố y tế, an ninh, mất đồ, thanh toán là việc riêng của từng người nên không bao giờ gộp.
- **Liên kết với tính năng khác:** trang Quản lý sân hiện cảnh báo sự cố cơ sở vật chất chưa xử lý của từng sân.

## Chuỗi tập luyện (Streak) và huy hiệu
- **Hạn giữ chuỗi:** người tập cần ngày nghỉ để phục hồi nên không bắt buộc đặt sân mỗi ngày. Chuỗi chỉ bị mất khi khoảng cách giữa 2 ngày đặt sân lớn hơn 3 ngày (tức nghỉ liền từ 3 ngày). Nghỉ 1 hoặc 2 ngày thì chuỗi giữ nguyên, không tăng, không giảm; ngày đặt kế tiếp lại tăng thêm 1. Mốc 3 ngày là `StreakPolicy.MaxGapDays`.
- **Ví dụ:** đặt T2, T3, T4 thì chuỗi là 3. Nghỉ T5, T6 thì chuỗi vẫn là 3 (còn 1 ngày để giữ chuỗi). Đặt T7 thì chuỗi là 4. Nghỉ liền 4 ngày thì chuỗi về 0 (chuỗi dài nhất vẫn giữ); đặt lại thì chuỗi bắt đầu từ 1.
- **Thông báo khi đang nghỉ:** trang Hồ sơ báo còn bao nhiêu ngày để giữ chuỗi. Còn 1 ngày thì cảnh báo "⚠️ Bạn còn 1 ngày để giữ chuỗi. Hãy đặt sân ngày mai nhé!"; ngày cuối thì báo đỏ.
- **Cách tính:** chuỗi tính lại từ bảng `Bookings` (nguồn thật) mỗi khi lịch được xác nhận hoặc hủy và mỗi khi khách mở Hồ sơ hoặc Lịch của tôi, nên đúng cả khi các lịch được xác nhận không theo thứ tự ngày hay có lịch bị hủy (`StreakService`, hàm thuần `StreakCalculator.Compute` để dễ viết unit test). Nhiều lượt trong cùng một ngày chỉ tính là 1 ngày.
- **Lịch đặt trước:** chỉ tính các ngày đã tới (từ hôm nay trở về trước), để không thể đặt trước nhiều ngày rồi lấy huy hiệu.
- **Hủy lịch:** lịch đã hủy không được tính, ngày đó trở thành ngày nghỉ và vẫn nằm trong hạn giữ chuỗi, hệ thống không phạt thêm.
- **Sự cố y tế:** khách báo sự cố y tế (SOS hoặc đau nhức sau buổi chơi, trừ báo cáo bị từ chối) không bị tính là bỏ tập: ngày báo làm mới hạn giữ chuỗi, không làm chuỗi tăng thêm.
- **Huy hiệu:** 🌱 Người mới bắt đầu (chuỗi 3 ngày), ⚔️ Chiến binh (7 ngày), 🛡️ Kỷ luật thép (chuỗi dài nhất từ 14 ngày), 👑 Huyền thoại (30 ngày). Danh mục lưu trong bảng `Badges`; đạt rồi thì giữ mãi, huy hiệu mới được báo bằng toast.
- **Liên kết với tính năng khác:** `IStreakService.GetStatsAsync(userId)` trả về thống kê đã làm mới, là nơi các tính năng sau (ưu đãi nước uống khi chuỗi từ 7 ngày) đọc `CurrentStreak`, không đọc thẳng bảng `UserStats` vì giá trị lưu sẵn có thể cũ nếu chuỗi vừa đứt.

## Đặt nước uống kèm khi đặt sân (Upselling)
- **Luồng khách hàng:** bấm ô xanh trên lịch lưới thì mở hộp thoại hai phần. Phần trên là thông tin sân (tên, môn, giờ, tiền sân, chọn thời lượng theo slot duration). Phần dưới là "Bạn có muốn đặt nước uống kèm?" với thẻ sản phẩm (hình, tên, giá, tồn kho, nút + và -). Tổng tiền cập nhật ngay khi đổi số lượng. "Bỏ qua, chỉ đặt sân" đi thẳng tới thanh toán; "Thêm vào đơn và thanh toán" đi tới thanh toán với tổng = tiền sân + tiền nước. Mã QR VCB tự dựng theo tổng mới.
- **Khuyến mãi tự động** (bảng `Promotions`, đổi ngưỡng trực tiếp trong bảng): đặt từ 6 chai trở lên thì tặng 1 chai (loại rẻ nhất trong đơn); chuỗi tập luyện từ 7 ngày thì free 1 nước suối mỗi lần đặt sân. Giá, quà tặng và tồn kho do server tính lại ở lúc tạo đơn (`PromotionService.QuoteAsync`), không tin dữ liệu từ trình duyệt.
- **Tồn kho:** hết hàng thì hiện "Hết hàng" và khóa nút. Hàng được giữ trong lúc khách thanh toán (đơn quá hạn tự hết giữ), kho thật bị trừ khi lịch được xác nhận thanh toán, hủy lịch thì hoàn kho nếu chưa chuẩn bị. Giới hạn mỗi sản phẩm tối đa 10 trong một đơn.
- **Trạng thái đơn nước:** Chờ thanh toán, Chờ chuẩn bị, Đã chuẩn bị, Đã giao do nhân viên hoặc chủ sân cập nhật ở trang "Đơn nước". Quá 2 giờ sau giờ chơi mà chưa giao thì tự chuyển "Không nhận hàng" (tiến trình nền). Khách xem đơn trong "Lịch của tôi, Chi tiết" và có nút "Tôi chưa nhận được nước đã đặt", tự tạo báo cáo sự cố gửi chủ sân.
- **Hủy lịch đã thanh toán:** đơn nước chuyển "Đã hủy", tiền nước được ghi nhận hoàn tiền cùng đơn (hệ thống chỉ ghi nhận trạng thái, không hoàn tiền thật).
- **Chủ sân:** menu "Đồ uống" để thêm, sửa, xóa sản phẩm của từng sân (kèm ảnh) và xem báo cáo doanh thu bán nước theo ngày, tuần, tháng. Sản phẩm đã có trong đơn thì chỉ ẩn, không xóa.
- **Số tiền:** `Booking.TotalPrice` vẫn là tiền sân; tiền nước nằm ở `Booking.DrinksTotal`; số phải thanh toán là `Booking.GrandTotal`.

## Dashboard số liệu cho Staff/Owner/Admin (tuần 8)
- Route `/Courts/Dashboard/{id}`, `[Authorize(Roles = "CourtOwner,Staff,Admin")]`. Customer vẫn xem lịch trống như cũ.
- Khi Staff/Owner/Admin bấm vào sân → hiện dashboard thay vì lịch trống (vì họ không đặt sân).
- Số liệu: tổng doanh thu, tổng giờ đã đặt, số lượt booking, giờ cao điểm nhất (ví dụ 18:00-20:00), bar chart số booking theo 7 ngày trong tuần (Chart.js).
- Toggle "Tuần này" / "Tháng này" (AJAX reload).
- Query từ `Bookings` (Status = Confirmed) + `Payments` (Status = Paid) + `BookingItems`. Không tạo bảng mới.

## Tài liệu thiết kế
Thư mục `docs/` chứa toàn bộ hồ sơ phân tích thiết kế:
- `erd.png` - Sơ đồ thực thể kết hợp 16 bảng, 23 quan hệ (vẽ trên Case Studio)
- `usecase.png` - Use Case Diagram tổng quát (PlantUML)
- `usecase_datsan.png` - Use Case phân rã nhóm Đặt sân (PlantUML)
- `class.png` - Class Diagram 16 entity + 6 service (PlantUML)
- `activity_booking.png` - Activity Diagram luồng đặt sân multi-slot (PlantUML, 3 swimlane)
- `activity_sos.png` - Activity Diagram luồng báo cáo sự cố SOS (PlantUML, 4 swimlane)
- `activity_streak.png` - Activity Diagram thuật toán cập nhật Streak (PlantUML, 3 swimlane)
- `BaoCao_DoAnChuyenNganh_FSS.docx` - Báo cáo ĐACN hoàn chỉnh 5 chương

## Cấu trúc thư mục
```
src/SportBooking.Web
├── Controllers/   Account, Profile, Home, Courts, Bookings, Payments, Reviews, Incidents, Staff, Products, DrinkOrders, Admin
├── Models/        Court, Booking, Payment, Review, Staff, Incident, UserStats (Badge, UserBadge), Product (BookingItem, Promotion), ApplicationUser, Enums
├── Data/          AppDbContext, DbSeeder
├── Services/      BookingService, PaymentService, IncidentService, IncidentEscalationWorker, StreakService, ProductService, PromotionService, DrinkOrderService, VietQrService (thực tế là QR VCB), EmailService, AvatarService, ImageStore, AppClaimsFactory
├── Extensions/    CourtOptions, ReviewExtensions, SportInfo, EnumExtensions
├── ViewModels/    Các model cho form và trang (CourtDashboardViewModel, BookingMultiSlotViewModel, ...)
├── Views/         Razor Views (Shared/_CalendarGrid là lịch dạng lưới, Courts/Dashboard cho dashboard số liệu)
├── wwwroot/       css (site, courts, dark), js (site.js, order-drinks.js), images, uploads
└── Migrations/    EF Core migrations (AddSlotDurationToCourts mới nhất)
```

## Quy ước commit
Conventional Commits: `feat:`, `fix:`, `docs:`, `test:`, `chore:`

Ví dụ commit gần đây:
- `feat: slot đặt sân theo thời gian thi đấu từng môn (SlotDurationMinutes)`
- `feat: dashboard số liệu cho staff/owner/admin`
- `feat: thanh toán tự động qua QR VCB`
- `docs: thêm sơ đồ ERD và UML vào docs/`

## Thành viên
- Đặng Tấn Đạt - MSSV 2380600411 - Lớp 23DTHA6
```
