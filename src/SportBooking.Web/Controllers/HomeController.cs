using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportBooking.Web.Data;
using SportBooking.Web.Extensions;
using SportBooking.Web.Models;
using SportBooking.Web.Services;
using SportBooking.Web.ViewModels;
namespace SportBooking.Web.Controllers;

public class HomeController : Controller
{
    private readonly AppDbContext _db;
    private readonly IStreakService _streaks;
    public HomeController(AppDbContext db, IStreakService streaks) { _db = db; _streaks = streaks; }

    // Trang câu hỏi thường gặp: nội dung tĩnh, không đọc database
    [HttpGet]
    public IActionResult Faq() => View();

    // Trang lỗi chung cho UseExceptionHandler trong Program.cs (không gắn [HttpGet] vì lỗi có thể xảy ra ở yêu cầu POST)
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Error() => View();

    public async Task<IActionResult> Index()
    {
        var courts = await _db.Courts.AsNoTracking()
            .Where(c => c.Status == CourtStatus.Active).OrderBy(c => c.Id).ToListAsync();

        // Gợi ý: lấy sân đầu tiên của mỗi môn trước, rồi mới tới các sân còn lại
        var featured = courts.GroupBy(c => c.SportType)
            .SelectMany(g => g.Select((c, rank) => new { c, rank }))
            .OrderBy(x => x.rank).ThenBy(x => x.c.Id)
            .Select(x => x.c).Take(6).ToList();

        await _db.LoadRatingsAsync(featured);
        await _db.LoadFavoritesAsync(User, featured);

        // Chuỗi tập luyện chỉ hiện cho khách (Customer) đã đăng nhập. Lỗi thì ẩn dòng này, không làm hỏng trang chủ
        int? streak = null;
        if (User.IsInRole("Customer"))
        {
            try { streak = (await _streaks.GetStatsAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!)).CurrentStreak; }
            catch { /* bỏ qua */ }
        }

        // courts đã là danh sách sân Active nên đếm và lấy giá thấp nhất ngay trên bộ nhớ, không thêm truy vấn
        return View(new HomeVm
        {
            Featured = featured,
            CountBySport = courts.GroupBy(c => c.SportType).ToDictionary(g => g.Key, g => g.Count()),
            ActiveCourts = courts.Count,
            MinPriceBySport = courts.GroupBy(c => c.SportType).ToDictionary(g => g.Key, g => g.Min(c => c.PricePerHour)),
            Streak = streak
        });
    }
}
