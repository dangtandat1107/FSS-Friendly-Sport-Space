# FSS: xóa mềm sân (CourtStatus.Closed)

Không tạo migration mới, không đổi schema.
Không sửa BookingService, PaymentService, IncidentService, StreakService, VietQrService.

## 1. Cách áp dụng
Trước khi chép, chạy `git status` và `git pull` để chắc bản ở máy trùng với GitHub (Replace sẽ ghi đè cả file).

Giải nén, kéo thư mục `src` vào gốc repo `D:\sport-booking-phase1\sport-booking`, chọn **Replace**.

## 2. Build
    docker compose up -d --build

## 3. Kiểm thử
1. Owner xóa sân trống: sân biến khỏi trang chủ và lưới lịch; trong Manage hiện "Đã ngừng hoạt động" và nút "Mở lại".
2. Owner xóa sân còn lịch tương lai (Pending/Confirmed): bị chặn "Sân còn lịch đặt sắp tới, hãy hủy hoặc chờ qua lịch."
3. Admin bấm "Mở lại": sân quay lại Active.

Nên thử thêm: Staff không thấy sân Closed trong Manage; khách mở trực tiếp /Courts/Details/{id} bị đưa về danh sách.

## 4. Commit
    git add src && git commit -m "feat: xóa mềm sân (CourtStatus.Closed)" && git push origin main
