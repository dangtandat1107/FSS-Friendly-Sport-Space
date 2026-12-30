using System.ComponentModel.DataAnnotations.Schema;
namespace SportBooking.Web.Models;

public class Court
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public SportType SportType { get; set; }
    public string District { get; set; } = "";
    public string Address { get; set; } = "";
    public decimal PricePerHour { get; set; }
    public int OpenHour { get; set; } = 6;     // giờ mở cửa (0-23), mặc định 6:00 như cấu hình cũ
    public int CloseHour { get; set; } = 22;   // giờ đóng cửa (1-24), slot cuối phải kết thúc trước giờ này
    public int SlotDurationMinutes { get; set; } = 60;   // độ dài mỗi slot đặt sân (phút), theo thời gian thi đấu của môn / loại sân
    public CourtStatus Status { get; set; } = CourtStatus.Active;

    public CourtFormat CourtFormat { get; set; } = CourtFormat.None;       // loại sân theo quy mô
    public CourtSurface Surface { get; set; } = CourtSurface.Unspecified;  // mặt sân
    public bool IsIndoor { get; set; }                                      // trong nhà (có mái che)

    public string OwnerId { get; set; } = "";
    public ApplicationUser? Owner { get; set; }
    public List<Booking> Bookings { get; set; } = new();

    // Điểm trung bình và số lượt đánh giá. Không lưu trong bảng Courts, được tính từ bảng Reviews
    // bởi ReviewExtensions.LoadRatingsAsync trước khi hiển thị.
    [NotMapped] public double? AvgRating { get; set; }
    [NotMapped] public int ReviewCount { get; set; }

    // Người đang đăng nhập đã thích sân này chưa, do FavoriteExtensions.LoadFavoritesAsync điền (không lưu trong bảng Courts)
    [NotMapped] public bool IsFavorite { get; set; }
}
