```markdown
# ⚽ FSS — Friendly Sport Space

**Hệ thống đặt lịch sân thể thao trực tuyến** — chống trùng giờ bằng giao dịch Serializable, thanh toán VietQR tự sinh, quản lý sự cố theo SLA, gamification chuỗi ngày tập.

![.NET 8](https://img.shields.io/badge/ASP.NET_Core-8.0-512BD4?logo=dotnet&logoColor=white)
![SQL Server](https://img.shields.io/badge/SQL_Server-2022-CC2927?logo=microsoftsqlserver&logoColor=white)
![EF Core](https://img.shields.io/badge/EF_Core-Code_First-6a3da5)
![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white)
![Bootstrap](https://img.shields.io/badge/Bootstrap-5-7952B3?logo=bootstrap&logoColor=white)
![License](https://img.shields.io/badge/License-MIT-yellow)

![FSS Banner](<img width="1740" height="544" alt="Gemini_Generated_Image_e02aababcbf8e0c6" src="https://github.com/user-attachments/assets/be876262-97ed-43d1-8c98-bb96fac0fd04" />
)

---

## 📖 Giới thiệu

FSS là ứng dụng web đặt lịch sân thể thao phong trào (cầu lông, bóng đá, tennis, pickleball, bóng rổ), xây dựng làm **Đồ án chuyên ngành** trên ASP.NET Core 8 MVC + SQL Server.

Điểm khác biệt của FSS so với các trang đặt sân thông thường nằm ở **xử lý tình huống thật của một cụm sân**:

- **Hai người bấm cùng một khung giờ** → giao dịch mức `Serializable` + `ExpiresAt` giữ chỗ 15 phút, chống trùng và chống khóa DB chờ tiền.
- **Chuyển khoản dễ sai** → tự dựng chuỗi **VietQR** đúng chuẩn EMVCo/NAPAS (TLV + CRC-16) ngay trên server, không gọi API bên thứ ba.
- **Chấn thương giữa trận** → luồng SOS có SLA (5 phút với y tế), nhật ký trạng thái, tự leo thang khi quá hạn.
- **Làm sao để người chơi quay lại** → chuỗi ngày tập (nghỉ 2 ngày vẫn giữ streak), huy hiệu, quiz "Thử tài".

## ✨ Tính năng chính

| Tính năng | Mô tả |
|---|---|
| 🗓️ Lưới lịch | Mỗi sân một hàng, ô xanh trống / đỏ đã đặt / vàng chờ thanh toán — cùng điều kiện giữ chỗ với hàm đặt sân |
| ⚡ Đặt nhiều khung giờ | Đặt 1–4 slot liền nhau, đơn nước + tồn kho ghi trong cùng một giao dịch |
| 💳 VietQR tự sinh | QR điền sẵn ngân hàng, số tiền, nội dung `FSS<mã lịch>` — tự dựng chuỗi TLV + CRC-16, không phụ thuộc dịch vụ ngoài |
| 🚨 Sự cố hai luồng | SOS trong giờ chơi (SLA 5–15 phút) và phản hồi sau buổi chơi (24–72 giờ), có nhật ký và leo thang |
| 🔥 Streak & huy hiệu | Chuỗi ngày tập giữ khi nghỉ ≤ 2 ngày, ngày chấn thương được tha; 4 mốc huy hiệu, chuỗi ≥ 7 ngày tặng nước |
| 🧠 Chatbot luật | Hỏi đáp luật chơi + gợi ý môn theo hồ sơ thể trạng, chạy bằng luật viết tay, không gọi LLM |
| 🎯 Thử tài | Quiz kiến thức thể thao theo môn, chỉ hiển thị với tài khoản Khách hàng |

## 🏗️ Kiến trúc

![Kiến trúc triển khai](docs/images/architecture.png)

Luồng tổng quát:

1. Trình duyệt → **Middleware** (Serilog → tĩnh → định tuyến → xác thực → phân quyền)
2. **Controller** đọc tham số, kiểm tra quyền sở hữu (khách chỉ thấy lịch của mình, chủ sân chỉ thấy sân mình)
3. **Service** chứa luật nghiệp vụ (`BookingService`, `PaymentService`, `IncidentService`, `StreakService`)
4. **AppDbContext** (EF Core) → **SQL Server** trong container `db`

### Cơ sở dữ liệu

**19 bảng nghiệp vụ, 27 quan hệ** (không tính 4 bảng phụ Identity tự tạo). Chia 6 nhóm: phân quyền, sân, đặt sân, đánh giá–sự cố, gamification, chatbot.

![ERD mức logic](docs/images/erd.png)
![RD mức vật lý](docs/images/rd.png)

Điểm đáng chú ý: `Bookings(CourtId, StartTime, EndTime)` có chỉ mục ghép để thu hẹp phạm vi range lock; `Reviews.BookingId` unique (mỗi lịch một đánh giá); `Incidents` tự tham chiếu `DuplicateOfId` để gộp báo cáo trùng.

## 📁 Cấu trúc thư mục

```
sport-booking/
├── src/SportBooking.Web/
│   ├── Controllers/        # MVC controllers (4 vùng vai trò)
│   ├── Services/           # BookingService, VietQrService, IncidentService...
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

- Docker Desktop
- (Không bắt buộc) .NET SDK 8 nếu muốn chạy trực tiếp

### Chạy bằng Docker (khuyên dùng)

```bash
# 1. Tạo file cấu hình
cp .env.example .env
# Mở .env, điền SA_PASSWORD mạnh (bắt buộc)

# 2. Khởi động
docker compose up -d --build

# 3. Mở web
# http://localhost:8080
```

Lần chạy đầu, `DbSeeder` tự chạy migration (thử lại tối đa 10 lần chờ SQL Server sẵn sàng), tạo vai trò, tài khoản mẫu và dữ liệu sân.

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
| `SA_PASSWORD` | Mật khẩu SQL Server (bắt buộc đổi) |
| `SMTP_USER` / `SMTP_PASSWORD` | Gmail App Password cho email sự cố (để trống thì chỉ ghi log) |
| `BANK_NAME` / `BANK_BIN` / `BANK_ACCOUNT_NUMBER` / `BANK_ACCOUNT_NAME` | Thông tin nhận tiền cho VietQR — **không commit giá trị thật** |

## 🎬 Luồng demo gợi ý

1. **Đặt sân**: đăng nhập khách → Lưới lịch → chọn ô xanh → đặt 1–2 slot → thêm nước.
2. **Chống trùng**: mở tab ẩn danh, đăng nhập khách khác, đặt đúng khung giờ vừa rồi → nhận thông báo từ chối.
3. **Thanh toán**: vào trang thanh toán → quét QR bằng app ngân hàng (chỉ xem, đừng chuyển tiền thật) → bấm "Tôi đã chuyển khoản".
4. **SOS**: trong giờ chơi → báo sự cố y tế → đăng nhập owner/staff → tiếp nhận → xem nhật ký trạng thái.
5. **Streak & quiz**: trang Hồ sơ xem chuỗi + huy hiệu; bấm "Thử tài" (chỉ khách hàng thấy nút).

## ⚠️ Hạn chế

- Chưa có webhook ngân hàng → xác nhận thanh toán theo lời khách (giả lập đồ án).
- Chưa có unit test — kiểm thử hộp đen bằng 10 kịch bản.
- Mới chạy cục bộ, chưa HTTPS, chưa deploy công khai.
- Chatbot theo luật viết tay, không gọi LLM.

## 🔭 Hướng phát triển

- **Ngắn hạn**: unit test (xUnit) cho `StreakCalculator`, chuỗi VietQR, kiểm tra trùng; HTTPS.
- **Trung hạn**: chatbot LLM song song bộ luật; dự báo giờ cao điểm.
- **Dài hạn**: webhook đối chiếu giao dịch; multi-tenant SaaS; app di động.

## 📄 License & Ghi nhận

Đồ án chuyên ngành — HUTECH, 2026. Sinh viên: **Đặng Tấn Đạt** (2380600411). GVHD: ThS. Nguyễn Huy Cường.

Thư viện mã nguồn mở sử dụng: QRCoder, Serilog, Bootstrap 5.

---
*Báo cáo chi tiết: xem file `BaoCao_DoAnChuyenNganh_FSS.pdf` / repo này là mã nguồn của đồ án.*
```
