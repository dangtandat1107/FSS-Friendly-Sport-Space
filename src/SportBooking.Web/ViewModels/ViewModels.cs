using System.ComponentModel.DataAnnotations;
using SportBooking.Web.Models;
namespace SportBooking.Web.ViewModels;

public class LoginVm
{
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required, DataType(DataType.Password)] [Display(Name = "Mật khẩu")] public string Password { get; set; } = "";
}

public class RegisterVm
{
    [Required, Display(Name = "Họ tên")] public string FullName { get; set; } = "";
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required, DataType(DataType.Password), MinLength(6)] [Display(Name = "Mật khẩu")] public string Password { get; set; } = "";
    [Required, Display(Name = "Tôi là")] public string Role { get; set; } = "Customer";
}

public class CourtFormVm
{
    public int Id { get; set; }
    [Required, Display(Name = "Tên sân")] public string Name { get; set; } = "";
    [Display(Name = "Môn")] public SportType SportType { get; set; }
    [Display(Name = "Loại sân")] public CourtFormat CourtFormat { get; set; } = CourtFormat.None;
    [Display(Name = "Mặt sân")] public CourtSurface Surface { get; set; } = CourtSurface.Unspecified;
    [Display(Name = "Trong nhà (có mái che)")] public bool IsIndoor { get; set; }
    [Required, Display(Name = "Quận")] public string District { get; set; } = "";
    [Required, Display(Name = "Địa chỉ")] public string Address { get; set; } = "";
    [Range(1000, 10000000), Display(Name = "Giá / giờ (VNĐ)")] public decimal PricePerHour { get; set; } = 80000;
    [Range(0, 23, ErrorMessage = "Giờ mở cửa từ 0 đến 23."), Display(Name = "Giờ mở cửa")] public int OpenHour { get; set; } = 6;
    [Range(1, 24, ErrorMessage = "Giờ đóng cửa từ 1 đến 24."), Display(Name = "Giờ đóng cửa")] public int CloseHour { get; set; } = 22;

    [Display(Name = "Ảnh sân")] public IFormFile? Image { get; set; }
    public bool RemoveImage { get; set; }
    public string? ImageUrl { get; set; }   // chỉ để hiển thị ảnh hiện tại khi sửa
}

public class CourtDetailsVm
{
    public Court Court { get; set; } = null!;
    public DateTime Date { get; set; }
    public CalendarVm Calendar { get; set; } = new();
    public List<Review> Reviews { get; set; } = new();   // các đánh giá mới nhất, kèm thông tin người đánh giá
    public bool CanViewDashboard { get; set; }           // chủ sân của sân này, nhân viên được giao hoặc Admin: hiện nút Thống kê
}

// Dữ liệu cho lịch dạng lưới: hàng là sân, cột là khung giờ
public class CalendarVm
{
    public DateTime Date { get; set; }
    public SportType? Sport { get; set; }
    public List<Court> Courts { get; set; } = new();
    public Dictionary<int, Dictionary<int, SlotState>> Grid { get; set; } = new();

    // Giờ đầu tiên hiện trên lưới. Mặc định từ giờ mở cửa; controller đặt lại bằng FirstVisibleHour để bỏ các cột giờ đã qua khi xem hôm nay
    public int FirstHour { get; set; } = SportBooking.Web.Services.IBookingService.OpenHour;

    // Xem HÔM NAY: bắt đầu từ giờ hiện tại (không sớm hơn giờ mở cửa). Ví dụ 8:xx thì từ 8:00, 16:xx thì từ 16:00.
    // Xem ngày khác (mai, hoặc ngày đã qua): hiện đủ cả ngày từ giờ mở cửa. Sau giờ đóng cửa thì trả về đúng giờ đóng cửa, tức không còn cột nào.
    // Cột của giờ hiện tại có thể đã bắt đầu (ví dụ 16:20) nên hiện màu xám "đã qua" như logic đặt sân vốn có; không đổi quy tắc đặt sân.
    public static int FirstVisibleHour(DateTime date, DateTime now)
    {
        var open = SportBooking.Web.Services.IBookingService.OpenHour;
        var close = SportBooking.Web.Services.IBookingService.CloseHour;
        return date.Date == now.Date ? Math.Clamp(now.Hour, open, close) : open;
    }
}

public class ReviewFormVm
{
    public int BookingId { get; set; }

    [Range(1, 5, ErrorMessage = "Vui lòng chọn từ 1 đến 5 sao.")]
    [Display(Name = "Số sao")] public int Rating { get; set; }

    [StringLength(1000, ErrorMessage = "Bình luận tối đa 1000 ký tự.")]
    [Display(Name = "Bình luận")] public string? Comment { get; set; }

    // Chỉ để hiển thị trên form, không nhận từ người dùng. Để kiểu nullable để MVC không coi là bắt buộc khi gửi form
    public string? CourtName { get; set; }
    public string? PlayedAt { get; set; }
}

public class AdminDashboardVm
{
    public int Users { get; set; }
    public int Courts { get; set; }
    public int Bookings { get; set; }
    public decimal Revenue { get; set; }
    public List<(string Email, string FullName, string Roles)> UserList { get; set; } = new();
}

public class ForgotPasswordVm
{
    [Required(ErrorMessage = "Vui lòng nhập email"), EmailAddress(ErrorMessage = "Email không hợp lệ"), StringLength(256, ErrorMessage = "Email quá dài")]
    public string Email { get; set; } = "";
}

public class ResetPasswordVm
{
    [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập mã"), StringLength(6, MinimumLength = 6, ErrorMessage = "Mã gồm 6 chữ số")]
    [Display(Name = "Mã xác nhận")] public string Code { get; set; } = "";

    [Required, DataType(DataType.Password), MinLength(6)]
    [Display(Name = "Mật khẩu mới")] public string NewPassword { get; set; } = "";

    [Required, DataType(DataType.Password), Compare(nameof(NewPassword), ErrorMessage = "Mật khẩu nhập lại không khớp")]
    [Display(Name = "Nhập lại mật khẩu mới")] public string ConfirmPassword { get; set; } = "";
}

public class UpdateProfileVm
{
    [Required(ErrorMessage = "Vui lòng nhập họ tên"), StringLength(100)]
    [Display(Name = "Họ tên")] public string FullName { get; set; } = "";

    [Phone(ErrorMessage = "Số điện thoại không hợp lệ")]
    [Display(Name = "Số điện thoại")] public string? PhoneNumber { get; set; }
}

public class ChangePasswordVm
{
    [Required(ErrorMessage = "Nhập mật khẩu hiện tại"), DataType(DataType.Password)]
    [Display(Name = "Mật khẩu hiện tại")] public string CurrentPassword { get; set; } = "";

    [Required, DataType(DataType.Password), MinLength(6)]
    [Display(Name = "Mật khẩu mới")] public string NewPassword { get; set; } = "";

    [Required, DataType(DataType.Password), Compare(nameof(NewPassword), ErrorMessage = "Mật khẩu nhập lại không khớp")]
    [Display(Name = "Nhập lại mật khẩu mới")] public string ConfirmPassword { get; set; } = "";
}

public record StatItem(string Label, string Value);

// Một sân mà nhân viên được giao phụ trách
public record AssignedCourtVm(int CourtId, string CourtName, string District, SportType SportType);

public class ProfilePageVm
{
    public string Email { get; set; } = "";
    public string Role { get; set; } = "Customer";
    public string FullName { get; set; } = "";
    public string ActiveTab { get; set; } = "info";
    public UpdateProfileVm Edit { get; set; } = new();
    public ChangePasswordVm ChangePassword { get; set; } = new();
    public List<StatItem> Stats { get; set; } = new();
    public List<Booking> Upcoming { get; set; } = new();
    public List<Court> MyCourts { get; set; } = new();
    public List<AssignedCourtVm> AssignedCourts { get; set; } = new();   // chỉ có với nhân viên: các sân được giao
    public string? AvatarUrl { get; set; }
    public StreakSummary? Streak { get; set; }   // chỉ có với khách hàng

    public string RoleLabel => Role switch { "Admin" => "Quản trị viên", "Owner" => "Chủ sân", "Staff" => "Nhân viên", _ => "Khách hàng" };
    public string Initial => string.IsNullOrWhiteSpace(FullName) ? "?"
        : FullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).Last()[..1].ToUpper();
}

// ---------- Ghi nhận sự cố ----------
public enum ReportMode { NotYet, Sos, Feedback, TooLate }   // trạng thái của lịch đặt so với giờ hiện tại

public class IncidentReportVm
{
    public int BookingId { get; set; }

    public IncidentCategory? Category { get; set; }        // luồng SOS: khách chọn loại sự cố
    public ComplaintReason? Reason { get; set; }           // luồng phản hồi: khách chọn lý do khiếu nại

    [Display(Name = "Mô tả")] public string? Description { get; set; }
    public IFormFile? Photo { get; set; }                  // ảnh minh họa, không bắt buộc

    // Chỉ để hiển thị, server tự tính lại ở mỗi lần gửi
    public string? CourtName { get; set; }
    public string? TimeLabel { get; set; }
    public ReportMode Mode { get; set; }
    public bool HasSos { get; set; }
    public bool HasFeedback { get; set; }
}

public class IncidentManageVm
{
    public string Tab { get; set; } = "sos";               // sos, feedback hoặc escalated
    public bool ShowAll { get; set; }
    public List<Incident> Items { get; set; } = new();
    public int OpenSos { get; set; }
    public int OpenFeedback { get; set; }
    public int EscalatedCount { get; set; }
}

public class StaffFormVm
{
    [Required(ErrorMessage = "Vui lòng nhập họ tên.")]
    [StringLength(100)]
    [Display(Name = "Họ và tên")] public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập email."), EmailAddress(ErrorMessage = "Email không hợp lệ.")]
    [Display(Name = "Email đăng nhập")] public string Email { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu."), StringLength(100, MinimumLength = 6, ErrorMessage = "Mật khẩu từ 6 ký tự.")]
    [DataType(DataType.Password)]
    [Display(Name = "Mật khẩu tạm")] public string Password { get; set; } = "";

    public List<int> CourtIds { get; set; } = new();        // các sân được giao phụ trách
}

// ---------- Chuỗi tập luyện ----------
public record BadgeStatus(Badge Badge, DateTime? EarnedAt) { public bool Earned => EarnedAt != null; }
public record DayDot(DateTime Day, bool Played, bool Rest);   // Rest: ngày nghỉ hợp lý, không làm mất chuỗi

public class StreakSummary
{
    public UserStats Stats { get; set; } = new();
    public string Message { get; set; } = "";
    public List<BadgeStatus> Badges { get; set; } = new();       // tất cả huy hiệu, kèm đã đạt hay chưa
    public Badge? NextBadge { get; set; }                         // huy hiệu kế tiếp chưa đạt (null nếu đã đạt hết)
    public int DaysToNext { get; set; }
    public bool InGrace { get; set; }                             // đang nghỉ nhưng chưa mất chuỗi
    public int GraceDaysLeft { get; set; }                        // số ngày sau hôm nay mà đặt sân vẫn giữ được chuỗi
    public string? GraceText { get; set; }                        // thông báo hạn giữ chuỗi (null nếu không đang nghỉ)
    public string GraceLevel { get; set; } = "info";            // info, warning hoặc danger, dùng làm màu cảnh báo
    public int ProgressPercent { get; set; }
    public List<DayDot> Last14 { get; set; } = new();
    public List<Badge> NewlyEarned { get; set; } = new();        // huy hiệu vừa đạt, dùng để hiện toast
}

