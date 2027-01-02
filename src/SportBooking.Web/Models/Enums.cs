using System.ComponentModel.DataAnnotations;
namespace SportBooking.Web.Models;

public enum SportType
{
    [Display(Name = "Cầu lông")] Badminton,
    [Display(Name = "Bóng đá")] Football,
    [Display(Name = "Tennis")] Tennis,
    [Display(Name = "Pickleball")] Pickleball,
    [Display(Name = "Bóng rổ")] Basketball
}

public enum CourtStatus
{
    [Display(Name = "Hoạt động")] Active,
    [Display(Name = "Bảo trì")] Maintenance,
    [Display(Name = "Đã ngừng hoạt động")]
    Closed = 2
}

public enum BookingStatus
{
    [Display(Name = "Chờ thanh toán")] Pending,
    [Display(Name = "Đã xác nhận")] Confirmed,
    [Display(Name = "Đã hủy")] Cancelled,
    [Display(Name = "Hết hạn thanh toán")] Expired   // quá 15 phút giữ chỗ mà chưa thanh toán, hệ thống tự chuyển. Thêm ở cuối nên số của 3 giá trị cũ không đổi
}

public enum PaymentMethod
{
    [Display(Name = "Chuyển khoản ngân hàng")] BankTransfer,
    [Display(Name = "Ví MoMo")] Momo
}

public enum PaymentStatus
{
    [Display(Name = "Chờ thanh toán")] Pending,
    [Display(Name = "Đã thanh toán")] Paid,
    [Display(Name = "Thất bại")] Failed,
    [Display(Name = "Đã hủy")] Cancelled,
    [Display(Name = "Đã hoàn tiền")] Refunded,
    [Display(Name = "Chờ nhập mã giao dịch")] AwaitingConfirmation   // chỉ còn ở dữ liệu cũ: khách báo chuyển khoản từ thời chủ sân còn xác nhận tay
}

// Loại sân theo quy mô (chỉ áp dụng cho bóng đá và bóng rổ)
public enum CourtFormat
{
    [Display(Name = "Chưa phân loại")] None = 0,
    [Display(Name = "Sân 5 người")] Five = 1,
    [Display(Name = "Sân 7 người")] Seven = 2,
    [Display(Name = "Sân 11 người")] Eleven = 3,
    [Display(Name = "Nửa sân (3x3)")] HalfCourt = 4,
    [Display(Name = "Cả sân (5x5)")] FullCourt = 5
}

// Mặt sân
public enum CourtSurface
{
    [Display(Name = "Chưa xác định")] Unspecified = 0,
    [Display(Name = "Sân cứng")] Hard = 1,
    [Display(Name = "Đất nện")] Clay = 2,
    [Display(Name = "Cỏ nhân tạo")] ArtificialGrass = 3,
    [Display(Name = "Cỏ tự nhiên")] NaturalGrass = 4,
    [Display(Name = "Sàn gỗ")] Wood = 5,
    [Display(Name = "Thảm nhựa PVC")] PvcMat = 6
}

// Trạng thái một ô (sân x khung giờ) trên lịch dạng lưới
public enum SlotState
{
    Free,     // còn trống (xanh lá)
    Booked,   // đã đặt, lịch đã xác nhận (đỏ)
    Held,     // đang có người giữ chỗ, chờ thanh toán (vàng)
    Past,     // giờ đã qua
    Closed    // sân đang bảo trì
}

// ---------- Ghi nhận sự cố ----------
// Không đổi thứ tự hoặc xóa giá trị đã có, vì database lưu số nguyên của enum

public enum IncidentCategory
{
    [Display(Name = "Y tế, chấn thương")] Medical,
    [Display(Name = "Cơ sở vật chất")] Facility,
    [Display(Name = "Vận hành")] Operational,
    [Display(Name = "An ninh, mất đồ")] Security
}

public enum IncidentSeverity
{
    [Display(Name = "Thấp")] Low,
    [Display(Name = "Trung bình")] Medium,
    [Display(Name = "Cao")] High,
    [Display(Name = "Khẩn cấp (SOS)")] Critical
}

public enum IncidentStatus
{
    [Display(Name = "Mới báo")] Reported,
    [Display(Name = "Đã tiếp nhận")] Acknowledged,
    [Display(Name = "Đang xử lý")] InProgress,
    [Display(Name = "Đã xử lý xong")] Resolved,
    [Display(Name = "Đã leo thang lên Admin")] Escalated,
    [Display(Name = "Đã đóng")] Closed,
    [Display(Name = "Bị từ chối")] Rejected
}

// Ai tạo ra sự cố. Hiện chỉ khách hàng báo; các giá trị còn lại để mở rộng (nhân viên hoặc chủ sân báo hộ)
public enum IncidentSource
{
    [Display(Name = "Khách hàng")] Customer,
    [Display(Name = "Nhân viên")] Staff,
    [Display(Name = "Chủ sân")] Owner,
    [Display(Name = "Hệ thống")] SystemAuto
}

// Lý do khiếu nại ở luồng phản hồi sau giờ chơi (khách chọn từ danh sách)
public enum ComplaintReason
{
    [Display(Name = "Đau nhức, chấn thương sau buổi chơi")] LateSymptoms,
    [Display(Name = "Sân không đúng mô tả")] NotAsDescribed,
    [Display(Name = "Để quên hoặc mất đồ")] LostItem,
    [Display(Name = "Khiếu nại thanh toán")] PaymentDispute,
    [Display(Name = "Lý do khác")] Other
}

// Chủ sân đề xuất bồi thường cho luồng phản hồi. Hệ thống chỉ ghi nhận, không tự chuyển tiền
public enum CompensationType
{
    [Display(Name = "Chưa đề xuất")] None,
    [Display(Name = "Lời xin lỗi")] Apology,
    [Display(Name = "Voucher giảm giá")] Voucher,
    [Display(Name = "Hoàn tiền")] Refund
}

// ---------- Đồ uống và phụ kiện kèm đơn đặt sân ----------
// Không đổi thứ tự hoặc xóa giá trị đã có, vì database lưu số nguyên của enum

public enum ProductCategory
{
    [Display(Name = "Nước suối")] Water,
    [Display(Name = "Nước điện giải")] Electrolyte,
    [Display(Name = "Nước ngọt")] SoftDrink,
    [Display(Name = "Khăn lạnh")] Towel,
    [Display(Name = "Phụ kiện")] Accessory,
    [Display(Name = "Tăng lực & trà")] EnergyTea,   // thêm sau cùng để không đổi số nguyên của giá trị cũ
    [Display(Name = "Ăn nhẹ")] Snack
}

// Trạng thái đơn nước đi kèm một lịch đặt (mỗi lịch có tối đa một đơn nước)
public enum DrinkOrderStatus
{
    [Display(Name = "Không có đơn nước")] None,
    [Display(Name = "Chờ thanh toán")] Awaiting,        // đã giữ hàng trong lúc khách thanh toán
    [Display(Name = "Chờ chuẩn bị")] ToPrepare,         // lịch đã xác nhận, nhân viên cần chuẩn bị
    [Display(Name = "Đã chuẩn bị")] Prepared,
    [Display(Name = "Đã giao")] Delivered,
    [Display(Name = "Không nhận hàng")] NoShow,         // quá giờ chơi mà khách không nhận
    [Display(Name = "Đã hủy")] Cancelled
}

public enum PromotionType
{
    [Display(Name = "Mua nhiều tặng thêm")] BulkQuantityGift,   // Condition = số chai tối thiểu, Reward = số chai tặng
    [Display(Name = "Chuỗi tập luyện tặng nước suối")] StreakFreeWater   // Condition = số ngày trong chuỗi, Reward = số chai tặng
}

// ---------- Sự kiện của chủ sân ----------
public enum EventStatus
{
    [Display(Name = "Bản nháp")] Draft = 0,
    [Display(Name = "Đang công bố")] Published = 1,
    [Display(Name = "Đã hủy")] Cancelled = 2
}

public enum RegistrationStatus
{
    [Display(Name = "Đã đăng ký")] Registered = 0,   // đã giữ chỗ; sự kiện có phí thì chưa xác nhận chuyển khoản
    [Display(Name = "Đã hủy")] Cancelled = 1,
    [Display(Name = "Đã xác nhận")] Confirmed = 2    // sự kiện miễn phí, hoặc khách đã xác nhận chuyển khoản
}
