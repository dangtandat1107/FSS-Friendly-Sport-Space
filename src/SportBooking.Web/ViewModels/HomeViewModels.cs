using SportBooking.Web.Models;
namespace SportBooking.Web.ViewModels;

public class HomeVm
{
    public List<Court> Featured { get; set; } = new();
    public Dictionary<SportType, int> CountBySport { get; set; } = new();
    public int ActiveCourts { get; set; }                                          // tổng số sân Active, hiện ở thẻ kính của hero
    public Dictionary<SportType, decimal> MinPriceBySport { get; set; } = new();   // giá/giờ thấp nhất của từng môn, hiện "Từ ...đ/giờ" ở thẻ môn
    public int? Streak { get; set; }                                               // chuỗi hiện tại của khách đã đăng nhập; null thì ẩn dòng chuỗi
}
