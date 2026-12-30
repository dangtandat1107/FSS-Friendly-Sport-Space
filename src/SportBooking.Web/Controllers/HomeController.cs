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
    private readonly IBookingService _bookings;
    private readonly ILogger<HomeController> _log;
    public HomeController(AppDbContext db, IStreakService streaks, IBookingService bookings, ILogger<HomeController> log)
    { _db = db; _streaks = streaks; _bookings = bookings; _log = log; }

    // Trang câu hỏi thường gặp: nội dung tĩnh, không đọc database
    [HttpGet]
    public IActionResult Faq() => View();

    // Trang lỗi chung cho UseExceptionHandler trong Program.cs (không gắn [HttpGet] vì lỗi có thể xảy ra ở yêu cầu POST)
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Error() => View();

    // Trang 404 và các mã lỗi khác (UseStatusCodePagesWithReExecute trong Program.cs), thay cho trang trắng của trình duyệt
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Status(int id) => View(id);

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
        var vm = new HomeVm
        {
            Featured = featured,
            CountBySport = courts.GroupBy(c => c.SportType).ToDictionary(g => g.Key, g => g.Count()),
            ActiveCourts = courts.Count,
            MinPriceBySport = courts.GroupBy(c => c.SportType).ToDictionary(g => g.Key, g => g.Min(c => c.PricePerHour)),
            Streak = streak
        };
        await LoadExtrasAsync(vm, courts);
        return View(vm);
    }

    // Khung giờ trống, sự kiện và đánh giá ở trang chủ. Chỉ đọc; lỗi thì ẩn các khối này, trang chủ vẫn mở bình thường
    private async Task LoadExtrasAsync(HomeVm vm, List<Court> courts)
    {
        try
        {
            // Hôm nay hết giờ trống thì chuyển sang ngày mai
            for (var day = DateTime.Today; day <= DateTime.Today.AddDays(1) && vm.FreeSlots == 0; day = day.AddDays(1))
            {
                var grid = await _bookings.GetDayGridAsync(courts, day);
                vm.SlotDay = day;
                vm.FreeSlots = grid.Values.Sum(row => row.Values.Count(s => s == SlotState.Free));
                vm.NextSlots = courts
                    .Select(c => (Court: c, Free: grid[c.Id].Where(s => s.Value == SlotState.Free).Select(s => (int?)s.Key).Min()))
                    .Where(x => x.Free != null).OrderBy(x => x.Free).ThenBy(x => x.Court.PricePerHour).Take(10)
                    .Select(x => new FreeSlotVm(x.Court, day.AddMinutes(x.Free!.Value), day.AddMinutes(x.Free.Value + SlotSchedule.Duration(x.Court)))).ToList();
            }

            var now = DateTime.Now;
            vm.Events = (await _db.Events.AsNoTracking().Include(e => e.Court)
                    .Where(e => e.Status == EventStatus.Published && e.RegistrationDeadline > now).OrderBy(e => e.StartTime).Take(3)
                    .Select(e => new { Event = e, e.Court, N = e.Registrations.Count(r => r.Status == RegistrationStatus.Registered) }).ToListAsync())
                .Select(x => { x.Event.Court = x.Court; return new EventCardVm(x.Event, x.N); }).ToList();

            vm.Reviews = await _db.Reviews.AsNoTracking().Include(r => r.Court).Include(r => r.Customer)
                .Where(r => r.Rating >= 4 && r.Comment != null && r.Comment != "" && r.Court!.Status == CourtStatus.Active)
                .OrderByDescending(r => r.CreatedAt).Take(3).ToListAsync();
        }
        catch (Exception ex) { _log.LogWarning(ex, "Không tải được khối phụ ở trang chủ"); }
    }
}
