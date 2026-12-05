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
    public Dictionary<CourtFormat, int> FormatCounts { get; set; } = new();   // số sân đang mở theo từng loại, trong môn đang chọn
}

// Số liệu thống kê của một sân cho Chủ sân / Nhân viên / Admin. Tuần = thứ Hai đến Chủ nhật; tháng = từ ngày 1 đến cuối tháng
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
