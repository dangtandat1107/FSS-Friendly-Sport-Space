```markdown
# ⚽ FSS — Friendly Sport Space

**Hệ thống đặt lịch sân thể thao trực tuyến** — chống trùng giờ bằng giao dịch Serializable, thanh toán VietQR tự sinh, quản lý sự cố theo SLA, gamification chuỗi ngày tập.

![ASP.NET Core 8](https://img.shields.io/badge/ASP.NET_Core-8.0-512BD4?logo=dotnet&logoColor=white)
![SQL Server](https://img.shields.io/badge/SQL_Server-2022-CC2927?logo=microsoftsqlserver&logoColor=white)
![EF Core](https://img.shields.io/badge/EF_Core-Code_First-6a3da5)
![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white)
![Bootstrap](https://img.shields.io/badge/Bootstrap-5-7952B3?logo=bootstrap&logoColor=white)

> Đồ án chuyên ngành — Khoa Công nghệ Thông tin, Đại học Công nghệ TP.HCM (HUTECH), 2026.
> Sinh viên: **Đặng Tấn Đạt** (2380600411) · GVHD: **ThS. Nguyễn Huy Cường**

---

## 📖 Giới thiệu

FSS là ứng dụng web đặt lịch sân thể thao phong trào (cầu lông, bóng đá, tennis, pickleball, bóng rổ), xây dựng trên **ASP.NET Core 8 MVC** và **SQL Server**.

Điểm khác biệt của FSS so với các trang đặt sân thông thường nằm ở **xử lý tình huống thật của một cụm sân**:

- **Hai người bấm cùng một khung giờ** → giao dịch mức `Serializable` + `ExpiresAt` giữ chỗ 15 phút, chống trùng và chống khóa DB chờ tiền.
- **Chuyển khoản dễ sai** → tự dựng chuỗi **VietQR** đúng chuẩn EMVCo/NAPAS (TLV + CRC-16) ngay trên server, không gọi API bên thứ ba.
- **Chấn thương giữa trận** → luồng SOS có SLA (5 phút với y tế), nhật ký trạng thái, tự leo thang khi quá hạn.
- **Làm sao để người chơi quay lại** → chuỗi ngày tập (nghỉ 2 ngày vẫn giữ streak), huy hiệu.

## ✨ Tính năng chính

| Tính năng | Mô tả |
|---|---|
| 🗓️ **Lưới lịch** | Mỗi sân một hàng, ô xanh trống / đỏ đã đặt / vàng chờ thanh toán — cùng điều kiện giữ chỗ với hàm đặt sân |
| ⚡ **Đặt nhiều khung giờ** | Đặt 1–4 slot liền nhau, đơn nước + tồn kho ghi trong cùng một giao dịch |
| 💳 **VietQR tự sinh** | QR điền sẵn ngân hàng, số tiền, nội dung `FSS<mã lịch>` — tự dựng chuỗi TLV + CRC-16, không phụ thuộc dịch vụ ngoài |
| ✅ **Thanh toán tự xác nhận** | Khách chuyển khoản rồi nhập mã giao dịch từ app ngân hàng, hệ thống kiểm tra mã và xác nhận ngay, chủ sân không phải làm gì. Đồng hồ đếm ngược 15 phút, quá giờ lịch tự hết hạn và trả khung giờ |
| 🚨 **Sự cố hai luồng** | SOS trong giờ chơi (SLA 5–15 phút) và phản hồi sau buổi chơi (24–72 giờ), có nhật ký và leo thang |
| 🔥 **Streak & huy hiệu** | Chuỗi ngày tập giữ khi nghỉ ≤ 2 ngày, ngày chấn thương được tha; 4 mốc huy hiệu, chuỗi ≥ 7 ngày tặng nước |
| 🧠 **Chatbot luật** | Chấm điểm 5 môn theo mục đích, số người, ngân sách, cường độ, chấn thương, giờ rảnh rồi nêu lý do. Luật viết tay, không gọi LLM |
| 🔔 **Chuông thông báo** | Số tin chưa đọc trên thanh menu, tự cập nhật mỗi 5 giây: lịch mới, thanh toán, hủy lịch, sự cố, sự kiện |
| 📅 **Sự kiện** | Chủ sân tạo sự kiện kèm ảnh riêng; khách đăng ký, phí tham gia chuyển qua VietQR rồi nhập mã giao dịch, hoặc trả trực tiếp |
| 🔐 **4 vai trò** | Guest · Customer · Owner · Staff · Admin — phân quyền theo RBAC + quyền sở hữu sân |

## 🏗️ Kiến trúc

```text
Trình duyệt
│ HTTP/HTTPS
▼
┌────────────────────────────────────────────┐
│ Middleware (Serilog → tĩnh → định tuyến    │
│ → xác thực → phân quyền)                   │
├────────────────────────────────────────────┤
│ Controllers (4 vùng vai trò)               │
├────────────────────────────────────────────┤
│ Services                                   │
│ ├─ BookingService (Serializable + SLA)     │
│ ├─ PaymentService (VietQR + CRC-16)        │
│ ├─ IncidentService (nhật ký + leo thang)   │
│ └─ StreakService (tính lại từ Bookings)    │
├────────────────────────────────────────────┤
│ AppDbContext (EF Core, Code-First)         │
└────────────────────────────────────────────┘
│ TCP 1433
▼
SQL Server 2022 (trong container Docker)
```

Luồng tổng quát:

1. Trình duyệt → **Middleware** (Serilog → tĩnh → định tuyến → xác thực → phân quyền)
2. **Controller** đọc tham số, kiểm tra quyền sở hữu (khách chỉ thấy lịch của mình, chủ sân chỉ thấy sân mình)
3. **Service** chứa luật nghiệp vụ (`BookingService`, `PaymentService`, `IncidentService`, `StreakService`)
4. **AppDbContext** (EF Core) → **SQL Server** trong container `db`

## 🗄️ Cơ sở dữ liệu

**23 bảng, 34 quan hệ, 17 migration** (không tính 4 bảng phụ Identity tự tạo và bảng lịch sử migration của EF). Chia 8 nhóm:

| Nhóm | Bảng |
|---|---|
| Phân quyền | `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles` |
| Sân | `Courts`, `Staffs`, `Products`, `Promotions` |
| Đặt sân | `Bookings`, `BookingItems`, `Payments` |
| Đánh giá – Sự cố | `Reviews`, `Incidents`, `IncidentLogs` |
| Gamification | `UserStats`, `Badges`, `UserBadges` |
| Chatbot & gợi ý | `ChatMessages`, `UserPreferences`, `WorkoutFeedback` |
| Sự kiện & yêu thích | `Events`, `EventRegistrations`, `UserFavorites` |
| Thông báo | `Notifications` |

Năm quan hệ then chốt:

- **Incidents → IncidentLogs** (1-n): mỗi lần đổi trạng thái ghi một dòng nhật ký gồm người làm, vai trò, hành động.
- **Incidents tự tham chiếu** qua `DuplicateOfId`: báo cáo cơ sở vật chất bị trùng được gắn vào báo cáo gốc.
- **Bookings → Reviews** (1-1): `BookingId` trong Reviews có chỉ mục duy nhất, mỗi lịch chỉ đánh giá một lần.
- **AspNetUsers → UserStats** (1-1): `UserId` vừa là khóa chính vừa là khóa ngoại.
- **Bookings → BookingItems** (1-n): mỗi dòng chép lại tên, đơn giá và thành tiền lúc đặt.

> Sơ đồ ERD (mức logic) và RD (mức vật lý) có trong báo cáo đồ án. Bản vẽ và nguồn nằm trong `docs/diagrams/`: `erd.svg`, `erd.png`, `fss.dbml`, `usecase.svg`, `usecase.png`, `usecase.puml`.


### "Cấu trúc thư mục":

```markdown
## 📁 Cấu trúc thư mục

```text
sport-booking/
├── src/SportBooking.Web/
│   ├── Controllers/        # MVC controllers (4 vùng vai trò)
│   ├── Services/           # BookingService, VietQrService, IncidentService...
│   ├── ViewModels/         # DTO riêng cho từng màn hình
│   ├── Models/             # Entities + enums
│   ├── Data/               # AppDbContext, DbSeeder, Migrations
│   ├── Views/              # Razor views
│   └── wwwroot/            # CSS/JS/ảnh tĩnh
├── docker-compose.yml      # 2 dịch vụ: web (8080) + db (1433)
├── .env.example            # Mẫu biến môi trường
└── README.md
```

## 🚀 Bắt đầu nhanh

### Yêu cầu

- [Docker Desktop](https://www.docker.com/products/docker-desktop/)
- (Không bắt buộc) .NET SDK 8 nếu muốn chạy trực tiếp

### Chạy bằng Docker (khuyên dùng)

```bash
# 1. Clone repo
git clone https://github.com/dangtandat1107/FSS-Friendly-Sport-Space.git
cd FSS-Friendly-Sport-Space

# 2. Tạo file cấu hình
cp .env.example .env
# Mở .env, đổi SA_PASSWORD thành mật khẩu mạnh (bắt buộc)

# 3. Khởi động
docker compose up -d --build

# 4. Mở web
# http://localhost:8080
```

Lần chạy đầu, `DbSeeder` tự chạy migration (thử lại tối đa 10 lần chờ SQL Server sẵn sàng), tạo vai trò, tài khoản mẫu và dữ liệu 14 sân.

### Tài khoản demo

| Vai trò | Email | Mật khẩu |
|---|---|---|
| Admin | `admin@demo.com` | `Admin@123` |
| Chủ sân | `owner@demo.com` | `Owner@123` |
| Nhân viên | `staff@demo.com` | `Staff@123` |
| Khách hàng | `customer@demo.com` | `Customer@123` |

### Biến môi trường (`.env`)

| Biến | Ý nghĩa |
|---|---|
| `SA_PASSWORD` | Mật khẩu SQL Server (**bắt buộc đổi**) |
| `SMTP_USER` / `SMTP_PASSWORD` | Gmail App Password cho email quên mật khẩu và email xác nhận thanh toán (để trống thì không gửi) |
| `BANK_NAME` / `BANK_BIN` / `BANK_ACCOUNT_NUMBER` / `BANK_ACCOUNT_NAME` | Thông tin nhận tiền cho VietQR — **không commit giá trị thật** |

## 🎬 Luồng demo gợi ý

1. **Đặt sân**: đăng nhập khách → Lưới lịch → chọn ô xanh → đặt 1–2 slot → thêm nước.
2. **Chống trùng**: mở tab ẩn danh, đăng nhập khách khác, đặt đúng khung giờ vừa rồi → nhận thông báo từ chối.
3. **Thanh toán tự xác nhận**: vào trang thanh toán → quét QR bằng app ngân hàng, chuyển khoản → chép mã giao dịch từ app ngân hàng vào ô "Mã giao dịch" → bấm "Xác nhận thanh toán" → hệ thống tự xác nhận, hiện pháo giấy, khách và chủ sân cùng nhận thông báo. Để đồng hồ 15 phút chạy hết thì lịch tự chuyển "Hết hạn thanh toán" và khung giờ trống lại.
4. **SOS**: trong giờ chơi → báo sự cố y tế → đăng nhập owner/staff → tiếp nhận → xem nhật ký trạng thái.
5. **Chuông thông báo**: mở 2 trình duyệt, một bên là khách, một bên là chủ sân. Khách đặt sân, trong 5 giây chuông của chủ sân rung và tăng 1. Hai tab dùng chung một database (volume `sqldata`) nên hỏi lại mỗi 5 giây là đủ, không cần SignalR.
6. **Streak**: trang Hồ sơ xem chuỗi + huy hiệu.
7. **Sự kiện có phí**: chủ sân tạo sự kiện 100.000 đ → khách bấm Đăng ký → quét QR → nhập mã giao dịch → hệ thống tự xác nhận → chủ sân thấy mã giao dịch trong danh sách đăng ký.

## ⚠️ Hạn chế

- **Xác nhận thanh toán**: hệ thống tự động xác nhận bằng cách kiểm tra mã giao dịch khách nhập. Trong bản demo, hệ thống chấp nhận mọi mã đúng định dạng (6 đến 50 ký tự chữ và số, có ít nhất một chữ số) và chưa từng được dùng cho lần thanh toán nào khác. Bản chạy thật cần tích hợp API ngân hàng (Vietcombank, MoMo...) để đối chiếu mã giao dịch và số tiền với ngân hàng. Đây là giới hạn có chủ đích của đồ án, không phải lỗi: hệ thống chưa kiểm tra được tiền đã về tài khoản hay chưa.
- Chưa có unit test — kiểm thử hộp đen bằng 10 kịch bản.
- Mới chạy cục bộ, chưa HTTPS, chưa deploy công khai.
- Chatbot theo luật viết tay, không gọi LLM.

## 🔭 Hướng phát triển

- **Ngắn hạn**: unit test (xUnit) cho `StreakCalculator`, chuỗi VietQR, kiểm tra trùng; HTTPS.
- **Trung hạn**: chatbot LLM song song bộ luật; dự báo giờ cao điểm.
- **Dài hạn**: API hoặc webhook ngân hàng để đối chiếu mã giao dịch thật; multi-tenant SaaS; app di động.

## 📄 License & Ghi nhận

Đồ án chuyên ngành — HUTECH, 2026. Sinh viên: **Đặng Tấn Đạt** (2380600411).

Thư viện mã nguồn mở sử dụng: [QRCoder](https://github.com/codebude/QRCoder), [Serilog](https://serilog.net/), [Bootstrap 5](https://getbootstrap.com/).

---

*Báo cáo chi tiết: xem file `BaoCao_DoAnChuyenNganh_FSS.pdf` trong repo hoặc nhánh `main`.*
```
