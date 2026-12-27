using SportBooking.Web.Models;
namespace SportBooking.Web.ViewModels;

public class CourtListVm
{
    public List<Court> Courts { get; set; } = new();
    public SportType? Sport { get; set; }
    public CourtFormat? Format { get; set; }
    public CourtSurface? Surface { get; set; }
    public bool? Indoor { get; set; }
    public string? District { get; set; }
    public string? Price { get; set; }   // khoảng giá: low, mid, high
    public Dictionary<CourtFormat, int> FormatCounts { get; set; } = new();   // số sân đang mở theo từng loại, trong môn đang chọn
}

// Trang xem đánh giá của một sân cho Chủ sân / Nhân viên / Admin
public class CourtReviewsVm
{
    public int CourtId { get; set; }
    public string CourtName { get; set; } = "";
    public double AverageRating { get; set; }     // tính trên TẤT CẢ đánh giá của sân, không chỉ phần đang hiển thị
    public int TotalReviews { get; set; }
    public List<ReviewVm> Reviews { get; set; } = new();   // tối đa 20 đánh giá mới nhất
}

public class ReviewVm
{
    public int Id { get; set; }
    public string? OwnerResponse { get; set; }
    public DateTime? OwnerResponseAt { get; set; }
    public string? OwnerResponseRole { get; set; }
    public string CustomerName { get; set; } = "";
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; }
}

// Số liệu thống kê của một sân cho Chủ sân / Nhân viên / Admin. Tuần = thứ Hai đến Chủ nhật; tháng = từ ngày 1 đến cuối tháng
// Dữ liệu cho partial _ReviewResponse: khối phản hồi (nếu đã có) và form phản hồi (nếu người xem được phép)
public class ReviewResponseVm
{
    public int ReviewId { get; set; }
    public string? Text { get; set; }
    public DateTime? At { get; set; }
    public string? Role { get; set; }     // "Owner" hoặc "Staff"
    public bool CanRespond { get; set; }
    public string? ReturnTo { get; set; } // "manage" = sau khi gửi quay về tab Đánh giá của trang Quản lý sân; null = về trang Reviews của sân
}

// Trang Quản lý sân: danh sách sân + tab đánh giá gần đây của tất cả sân người dùng có quyền
public class CourtManageVm
{
    public List<Court> Courts { get; set; } = new();
    public List<ReviewSummaryVm> RecentReviews { get; set; } = new();   // tối đa 30 đánh giá mới nhất, đã áp bộ lọc
    public string Tab { get; set; } = "courts";                          // "courts" hoặc "reviews": tab đang mở
    public int? CourtId { get; set; }                                    // bộ lọc theo sân
    public bool OnlyUnanswered { get; set; }                             // bộ lọc "Chỉ chưa phản hồi"
    public int NewUnansweredCount { get; set; }                          // đánh giá mới <24 giờ chưa phản hồi (badge trên tab)
    public bool CanEditCourts { get; set; }                              // Owner/Admin: hiện nút Thêm/Sửa/Bảo trì; Staff thì ẩn
}

public class ReviewSummaryVm
{
    public int ReviewId { get; set; }
    public int CourtId { get; set; }
    public string CourtName { get; set; } = "";
    public SportType SportType { get; set; }                             // để hiện badge môn
    public string CustomerName { get; set; } = "";
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? OwnerResponse { get; set; }
    public DateTime? OwnerResponseAt { get; set; }
    public string? OwnerResponseRole { get; set; }
    public bool HasOwnerResponse => !string.IsNullOrWhiteSpace(OwnerResponse);
}

public class CourtDashboardViewModel
{
    public int CourtId { get; set; }
    public string CourtName { get; set; } = "";

    public decimal WeeklyRevenue { get; set; }
    public decimal MonthlyRevenue { get; set; }
    public double WeeklyHours { get; set; }
    public double MonthlyHours { get; set; }
    public int WeeklyBookings { get; set; }
    public int MonthlyBookings { get; set; }

    public string PeakHour { get; set; } = "—";            // giờ cao điểm của tuần này, ví dụ "18:00-20:00"
    public string MonthlyPeakHour { get; set; } = "—";     // giờ cao điểm của tháng này
    public List<int> DailyBookings { get; set; } = new();          // 7 số: T2..CN của tuần này
    public List<int> MonthlyDailyBookings { get; set; } = new();   // 7 số: T2..CN cộng dồn trong tháng này

    public DateTime WeekStart { get; set; }
    public DateTime MonthStart { get; set; }
}
