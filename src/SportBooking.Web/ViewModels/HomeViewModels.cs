using SportBooking.Web.Models;
namespace SportBooking.Web.ViewModels;

public class HomeVm
{
    public List<Court> Featured { get; set; } = new();
    public Dictionary<SportType, int> CountBySport { get; set; } = new();
    public int ActiveCourts { get; set; }                                          // tổng số sân Active, hiện ở thẻ kính của hero
    public Dictionary<SportType, decimal> MinPriceBySport { get; set; } = new();   // giá/giờ thấp nhất của từng môn, hiện "Từ ...đ/giờ" ở thẻ môn
    public int? Streak { get; set; }                                               // chuỗi hiện tại của khách đã đăng nhập; null thì ẩn dòng chuỗi

    // Phần "Còn trống": giờ trống gần nhất của từng sân, tính từ lịch thật (IBookingService.GetDayGridAsync)
    public DateTime SlotDay { get; set; }                                          // hôm nay; đã hết giờ thì là ngày mai
    public int FreeSlots { get; set; }                                             // tổng số khung giờ còn trống trong SlotDay
    public List<FreeSlotVm> NextSlots { get; set; } = new();
    public List<EventCardVm> Events { get; set; } = new();                         // sự kiện đang nhận đăng ký
    public List<Review> Reviews { get; set; } = new();                             // đánh giá thật, từ 4 sao trở lên và có nội dung
}

public record FreeSlotVm(Court Court, DateTime Start, DateTime End);
