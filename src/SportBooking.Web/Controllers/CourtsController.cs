using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SportBooking.Web.Data;
using SportBooking.Web.Extensions;
using SportBooking.Web.Models;
using SportBooking.Web.Services;
using SportBooking.Web.ViewModels;
namespace SportBooking.Web.Controllers;

public class CourtsController : Controller
{
    private const string ImageFolder = "courts";
    private const long ImageMaxBytes = 4 * 1024 * 1024;

    private readonly AppDbContext _db;
    private readonly IBookingService _bookings;
    private readonly IImageStore _images;
    private readonly ILogger<CourtsController> _log;
    public CourtsController(AppDbContext db, IBookingService bookings, IImageStore images, ILogger<CourtsController> log)
    { _db = db; _bookings = bookings; _images = images; _log = log; }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // ---------- Công khai ----------
    public async Task<IActionResult> Index(SportType? sport, CourtFormat? format, CourtSurface? surface, bool? indoor, string? district, string? price)
    {
        // Bóng đá không có lọc trong nhà/ngoài trời: bỏ giá trị cũ còn sót trên URL (ví dụ đang lọc "Trong nhà" ở "Tất cả môn" rồi bấm Bóng đá)
        if (sport != null && !CourtOptions.HasIndoorOption(sport.Value)) indoor = null;

        var q = _db.Courts.AsNoTracking().Where(c => c.Status != CourtStatus.Closed);
        if (sport != null) q = q.Where(c => c.SportType == sport);
        if (format is { } f && f != CourtFormat.None) q = q.Where(c => c.CourtFormat == f);
        if (surface is { } sf && sf != CourtSurface.Unspecified) q = q.Where(c => c.Surface == sf);
        if (indoor != null) q = q.Where(c => c.IsIndoor == indoor);
        // Khoảng giá mỗi giờ: dưới 200k, 200k đến 350k (gồm hai đầu), trên 350k. Giá trị lạ trên URL thì bỏ qua
        switch (price)
        {
            case "low": q = q.Where(c => c.PricePerHour < 200000); break;
            case "mid": q = q.Where(c => c.PricePerHour >= 200000 && c.PricePerHour <= 350000); break;
            case "high": q = q.Where(c => c.PricePerHour > 350000); break;
            default: price = null; break;
        }

        var courts = await q.OrderBy(c => c.Name).ToListAsync();
        // Lọc quận sau khi truy vấn: khớp từ đầu chuỗi và không cắt ngang một con số (xem DistrictFilter)
        if (!string.IsNullOrWhiteSpace(district)) courts = courts.Where(c => DistrictFilter.Matches(c.District, district)).ToList();

        var vm = new CourtListVm
        {
            Courts = courts,
            Sport = sport, Format = format, Surface = surface, Indoor = indoor, District = district, Price = price
        };
        await _db.LoadRatingsAsync(vm.Courts);
        await _db.LoadFavoritesAsync(User, vm.Courts);

        // Số sân đang mở theo từng loại, để hiện cạnh nút lọc "Sân 5 người (2)"
        if (sport != null)
        {
            var counts = await _db.Courts.AsNoTracking()
                .Where(c => c.SportType == sport && c.Status == CourtStatus.Active)
                .GroupBy(c => c.CourtFormat).Select(g => new { g.Key, N = g.Count() }).ToListAsync();
            vm.FormatCounts = counts.ToDictionary(x => x.Key, x => x.N);
        }
        return View(vm);
    }

    // view=calendar: Chủ sân / Nhân viên / Admin chủ động xem lịch đặt sân (nút "Xem lịch đặt sân" ở Dashboard). Không có thì họ được chuyển thẳng sang Dashboard
    public async Task<IActionResult> Details(int id, DateTime? date, string? view)
    {
        var court = await _db.Courts.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
        if (court == null) return NotFound();

        // Khách và Guest không có quyền nên canDashboard = false, giữ nguyên luồng xem lịch và đặt sân
        var canDashboard = await CanViewDashboardAsync(court);
        if (canDashboard && view != "calendar")
            return RedirectToAction(nameof(Dashboard), new { id });
        if (court.Status == CourtStatus.Closed && !canDashboard)
        {
            TempData["Err"] = "Sân đã ngừng hoạt động.";
            return RedirectToAction(nameof(Index));
        }
        await _db.LoadRatingsAsync(new[] { court });

        var d = date?.Date ?? DefaultDate();
        var reviews = await _db.Reviews.AsNoTracking().Include(r => r.Customer)
            .Where(r => r.CourtId == id).OrderByDescending(r => r.CreatedAt).Take(20).ToListAsync();

        return View(new CourtDetailsVm
        {
            Court = court, Date = d, Reviews = reviews, CanViewDashboard = canDashboard,
            Calendar = new CalendarVm
            {
                Date = d, Courts = new List<Court> { court },
                FirstHour = CalendarVm.FirstVisibleHour(d, DateTime.Now),   // xem hôm nay thì bỏ các cột giờ đã qua
                Grid = await _bookings.GetDayGridAsync(new[] { court }, d)
            }
        });
    }

    // ---------- Dashboard số liệu (Chủ sân / Nhân viên / Admin) ----------
    // Admin xem mọi sân; Chủ sân chỉ sân của mình; Nhân viên chỉ sân được giao (đang làm việc). Không đủ quyền thì trả 404 như FindManageable
    [Authorize(Roles = "Owner,Staff,Admin")]
    public async Task<IActionResult> Dashboard(int id)
    {
        var court = await _db.Courts.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
        if (court == null) return NotFound();

        if (!await CanViewDashboardAsync(court)) return NotFound();

        var today = DateTime.Today;
        var weekStart = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));   // thứ Hai của tuần này
        var weekEnd = weekStart.AddDays(7);
        var monthStart = new DateTime(today.Year, today.Month, 1);
        var monthEnd = monthStart.AddMonths(1);
        // Tuần có thể nằm vắt qua hai tháng, nên lấy khoảng bao cả hai rồi chia trong bộ nhớ
        var from = weekStart < monthStart ? weekStart : monthStart;
        var to = weekEnd > monthEnd ? weekEnd : monthEnd;

        // Chỉ tính lịch đã xác nhận; doanh thu là tổng các giao dịch Paid của lịch đó (gồm tiền sân + tiền nước, vì Payment.Amount = GrandTotal)
        var raw = await _db.Bookings.AsNoTracking()
            .Where(b => b.CourtId == id && b.Status == BookingStatus.Confirmed && b.StartTime >= from && b.StartTime < to)
            .Select(b => new
            {
                b.StartTime, b.EndTime,
                Revenue = b.Payments.Where(p => p.Status == PaymentStatus.Paid).Sum(p => p.Amount)
            }).ToListAsync();
        var rows = raw.Select(x => (Start: x.StartTime, End: x.EndTime, Revenue: x.Revenue)).ToList();

        var week = rows.Where(r => r.Start >= weekStart && r.Start < weekEnd).ToList();
        var month = rows.Where(r => r.Start >= monthStart && r.Start < monthEnd).ToList();

        return View(new CourtDashboardViewModel
        {
            CourtId = court.Id, CourtName = court.Name,
            WeekStart = weekStart, MonthStart = monthStart,
            WeeklyRevenue = week.Sum(r => r.Revenue), MonthlyRevenue = month.Sum(r => r.Revenue),
            WeeklyHours = week.Sum(r => (r.End - r.Start).TotalHours), MonthlyHours = month.Sum(r => (r.End - r.Start).TotalHours),
            WeeklyBookings = week.Count, MonthlyBookings = month.Count,
            PeakHour = PeakWindow(week), MonthlyPeakHour = PeakWindow(month),
            DailyBookings = CountByWeekday(week), MonthlyDailyBookings = CountByWeekday(month)
        });
    }

    // ---------- Xem đánh giá sân (Chủ sân / Nhân viên / Admin) ----------
    // Cùng quy tắc quyền với Dashboard (CanViewDashboardAsync); không đủ quyền thì trả 404 để không lộ sân có tồn tại hay không
    [Authorize(Roles = "Owner,Staff,Admin")]
    public async Task<IActionResult> Reviews(int id)
    {
        var court = await _db.Courts.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
        if (court == null || !await CanViewDashboardAsync(court)) return NotFound();

        // Điểm trung bình và tổng số tính trên toàn bộ đánh giá bằng 1 câu truy vấn (GroupBy tránh lỗi Average trên tập rỗng)
        var stats = await _db.Reviews.AsNoTracking().Where(r => r.CourtId == id)
            .GroupBy(r => 1)
            .Select(g => new { Avg = g.Average(r => (double)r.Rating), Count = g.Count() })
            .FirstOrDefaultAsync();

        var list = await _db.Reviews.AsNoTracking().Include(r => r.Customer)
            .Where(r => r.CourtId == id).OrderByDescending(r => r.CreatedAt).Take(20).ToListAsync();

        return View(new CourtReviewsVm
        {
            CourtId = court.Id, CourtName = court.Name,
            AverageRating = stats?.Avg ?? 0, TotalReviews = stats?.Count ?? 0,
            Reviews = list.Select(r => new ReviewVm
            {
                Id = r.Id, CustomerName = r.Customer?.FullName ?? "Khách", Rating = r.Rating, Comment = r.Comment, CreatedAt = r.CreatedAt,
                OwnerResponse = r.OwnerResponse, OwnerResponseAt = r.OwnerResponseAt, OwnerResponseRole = r.OwnerResponseRole
            }).ToList()
        });
    }

    // Chủ sân / Nhân viên / Admin phản hồi một đánh giá. Đặt ở CourtsController (không phải ReviewsController) vì ReviewsController
    // có [Authorize(Roles = "Customer")] trên cả lớp, nếu thêm [Authorize] ở action thì hai điều kiện cùng áp dụng và không ai vào được.
    // Quyền dùng chung CanViewDashboardAsync: Admin, Chủ sân của sân này, hoặc Nhân viên đang được giao sân này. Không đủ quyền thì 404 như Reviews
    [Authorize(Roles = "Owner,Staff,Admin"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Respond(int reviewId, string? response, string? returnTo)
    {
        var review = await _db.Reviews.Include(r => r.Court).FirstOrDefaultAsync(r => r.Id == reviewId);
        if (review == null || !await CanViewDashboardAsync(review.Court!)) return NotFound();

        var text = response?.Trim();
        if (string.IsNullOrEmpty(text)) TempData["Err"] = "Vui lòng nhập nội dung phản hồi.";
        else if (text.Length > 500) TempData["Err"] = "Phản hồi tối đa 500 ký tự.";
        else
        {
            review.OwnerResponse = text;
            review.OwnerResponseAt = DateTime.Now;
            review.OwnerResponseRole = User.IsInRole("Staff") ? "Staff" : "Owner";   // Admin phản hồi thay chủ sân nên hiện là "Chủ sân"
            await _db.SaveChangesAsync();
            TempData["Toast"] = "Đã gửi phản hồi";
        }
        // Gửi từ tab "Đánh giá gần đây" của trang Quản lý sân thì quay về đúng tab đó. Chỉ nhận giá trị cố định "manage", không nhận URL tùy ý (tránh open redirect)
        if (returnTo == "manage") return RedirectToAction(nameof(Manage), new { tab = "reviews" });
        return RedirectToAction(nameof(Reviews), new { id = review.CourtId });
    }

    // Thông báo đánh giá mới cho Chủ sân / Nhân viên: trình duyệt gọi mỗi 15 giây (js/site.js), giống Incidents/Poll.
    // Trả các đánh giá tạo trong 30 phút gần đây của sân mình quản lý; trình duyệt tự bỏ qua đánh giá đã báo trong phiên
    [Authorize(Roles = "Owner,Staff")]
    public async Task<IActionResult> ReviewPoll()
    {
        Response.Headers.CacheControl = "no-store";
        var since = DateTime.Now.AddMinutes(-30);
        var mine = _db.Courts.Where(c => c.OwnerId == UserId).Select(c => c.Id)
            .Union(_db.Staffs.Where(s => s.UserId == UserId && s.IsActive).Select(s => s.CourtId));

        var items = await _db.Reviews.AsNoTracking()
            .Where(r => r.CreatedAt >= since && mine.Contains(r.CourtId))
            .OrderByDescending(r => r.CreatedAt).Take(5)
            .Select(r => new { r.Id, r.CourtId, CourtName = r.Court!.Name, r.Rating })
            .ToListAsync();

        return Json(items.Select(i => new
        {
            id = i.Id,
            text = $"⭐ Sân {i.CourtName} vừa được đánh giá {i.Rating} sao",
            url = Url.Action(nameof(Reviews), new { id = i.CourtId })
        }));
    }

    // Thông báo lịch mới được đặt và thanh toán cho Chủ sân: trình duyệt gọi mỗi 15 giây (js/site.js), giống ReviewPoll.
    // Không dùng TempData vì TempData chỉ gửi tới người vừa thao tác (khách), không tới Chủ sân. Chỉ lấy sân của chính Chủ sân này
    [Authorize(Roles = "Owner")]
    public async Task<IActionResult> BookingPoll()
    {
        Response.Headers.CacheControl = "no-store";
        var since = DateTime.Now.AddMinutes(-30);
        var items = await _db.Payments.AsNoTracking()
            .Where(p => p.Status == PaymentStatus.Paid && p.PaidAt >= since && p.Booking!.Court!.OwnerId == UserId)
            .OrderByDescending(p => p.PaidAt).Take(5)
            .Select(p => new { p.Id, CourtName = p.Booking!.Court!.Name, Start = p.Booking!.StartTime })
            .ToListAsync();

        return Json(items.Select(i => new
        {
            id = i.Id,   // mỗi giao dịch chỉ báo một lần trong một phiên
            text = $"📢 Sân {i.CourtName} ngày {i.Start:dd/MM/yyyy HH:mm} đã được đặt và thanh toán",
            url = Url.Action("Manage", "Bookings")
        }));
    }

    // Đếm số lịch theo thứ: chỉ số 0 = Thứ Hai ... 6 = Chủ nhật
    private static List<int> CountByWeekday(List<(DateTime Start, DateTime End, decimal Revenue)> list)
    {
        var counts = new int[7];
        foreach (var b in list) counts[((int)b.Start.DayOfWeek + 6) % 7]++;
        return counts.ToList();
    }

    // Giờ cao điểm = khung 2 giờ liên tiếp có tổng số phút được đặt nhiều nhất (hòa thì lấy khung sớm hơn). Không có lịch thì trả "—"
    private static string PeakWindow(List<(DateTime Start, DateTime End, decimal Revenue)> list)
    {
        if (list.Count == 0) return "—";
        var minutes = new double[24];   // số phút được đặt trong từng giờ 0..23
        foreach (var b in list)
            for (var h = b.Start.Date.AddHours(b.Start.Hour); h < b.End; h = h.AddHours(1))
            {
                var hEnd = h.AddHours(1);
                var overlap = ((b.End < hEnd ? b.End : hEnd) - (b.Start > h ? b.Start : h)).TotalMinutes;
                if (overlap > 0) minutes[h.Hour] += overlap;
            }
        var best = 0;
        for (var h = 1; h <= 22; h++)
            if (minutes[h] + minutes[h + 1] > minutes[best] + minutes[best + 1]) best = h;
        return $"{best:00}:00-{best + 2:00}:00";
    }

    // Lịch dạng lưới: hàng là sân, cột là khung giờ, xem được nhiều sân của một môn trong cùng một ngày
    public async Task<IActionResult> Calendar(SportType? sport, DateTime? date)
    {
        var q = _db.Courts.AsNoTracking().Where(c => c.Status != CourtStatus.Closed);
        if (sport != null) q = q.Where(c => c.SportType == sport);
        var courts = await q.OrderBy(c => c.SportType).ThenBy(c => c.Name).ToListAsync();
        await _db.LoadRatingsAsync(courts);

        var d = date?.Date ?? DefaultDate();
        if (d < DateTime.Today) d = DateTime.Today;
        return View(new CalendarVm
        {
            Date = d, Sport = sport, Courts = courts,
            FirstHour = CalendarVm.FirstVisibleHour(d, DateTime.Now),       // xem hôm nay thì bỏ các cột giờ đã qua
            Grid = await _bookings.GetDayGridAsync(courts, d)
        });
    }

    // Không chọn ngày: mặc định là hôm nay, trừ khi hôm nay đã hết khung giờ cuối thì hiện ngày mai
    private static DateTime DefaultDate()
    {
        var lastSlotStart = DateTime.Today.AddHours(IBookingService.CloseHour - 1);
        return DateTime.Now > lastSlotStart ? DateTime.Today.AddDays(1) : DateTime.Today;
    }

    // ---------- Chủ sân / Nhân viên / Admin ----------
    // Trang Quản lý sân có 2 tab: "Sân của tôi" và "Đánh giá gần đây" (gom đánh giá của mọi sân mình có quyền).
    // Staff chỉ xem sân được giao; các nút Thêm/Sửa/Bảo trì bị ẩn ở View và các action đó vẫn chỉ cho Owner,Admin
    [Authorize(Roles = "Owner,Staff,Admin")]
    public async Task<IActionResult> Manage(string? tab, int? courtId, bool unanswered = false)
    {
        var courts = await ManageableCourts().AsNoTracking().OrderBy(c => c.Name).ToListAsync();

        // Số sự cố cơ sở vật chất chưa xử lý của từng sân, để chủ sân thấy cảnh báo và cân nhắc chuyển sân sang bảo trì
        var ids = courts.Select(c => c.Id).ToList();
        ViewData["OpenFacility"] = await _db.Incidents
            .Where(i => ids.Contains(i.CourtId) && i.Category == IncidentCategory.Facility && i.DuplicateOfId == null
                     && (i.Status == IncidentStatus.Reported || i.Status == IncidentStatus.Acknowledged
                      || i.Status == IncidentStatus.InProgress || i.Status == IncidentStatus.Escalated))
            .GroupBy(i => i.CourtId).Select(g => new { g.Key, N = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.N);

        // Đánh giá: chỉ lấy từ các sân trong "ids" (đã lọc theo quyền ở ManageableCourts) nên không thể lộ review sân khác.
        // courtId lạ trên URL (sân không thuộc quyền) bị bỏ, không lọc theo nó
        if (courtId != null && !ids.Contains(courtId.Value)) courtId = null;
        var reviewQ = _db.Reviews.AsNoTracking().Where(r => ids.Contains(r.CourtId));

        // Badge trên tab: đánh giá mới trong 24 giờ mà chưa ai phản hồi (tính trên mọi sân, không phụ thuộc bộ lọc)
        var since = DateTime.Now.AddHours(-24);
        var newUnanswered = await reviewQ.CountAsync(r => r.CreatedAt >= since && string.IsNullOrEmpty(r.OwnerResponse));

        if (courtId != null) reviewQ = reviewQ.Where(r => r.CourtId == courtId);
        if (unanswered) reviewQ = reviewQ.Where(r => string.IsNullOrEmpty(r.OwnerResponse));

        var recent = await reviewQ.OrderByDescending(r => r.CreatedAt).Take(30)
            .Select(r => new ReviewSummaryVm
            {
                ReviewId = r.Id, CourtId = r.CourtId, CourtName = r.Court!.Name, SportType = r.Court!.SportType,
                CustomerName = r.Customer != null ? r.Customer.FullName : "Khách",
                Rating = r.Rating, Comment = r.Comment, CreatedAt = r.CreatedAt,
                OwnerResponse = r.OwnerResponse, OwnerResponseAt = r.OwnerResponseAt, OwnerResponseRole = r.OwnerResponseRole
            }).ToListAsync();

        return View(new CourtManageVm
        {
            Courts = courts, RecentReviews = recent,
            Tab = tab == "reviews" ? "reviews" : "courts",
            CourtId = courtId, OnlyUnanswered = unanswered, NewUnansweredCount = newUnanswered,
            CanEditCourts = User.IsInRole("Owner") || User.IsInRole("Admin")
        });
    }

    [Authorize(Roles = "Owner,Admin")]
    public IActionResult Create() => View("Form", new CourtFormVm());

    [Authorize(Roles = "Owner,Admin"), HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(8 * 1024 * 1024)]
    public async Task<IActionResult> Create(CourtFormVm vm)
    {
        await ValidateFormAsync(vm);
        if (!ModelState.IsValid) return View("Form", vm);

        var court = new Court
        {
            Name = vm.Name.Trim(), SportType = vm.SportType, CourtFormat = vm.CourtFormat, Surface = vm.Surface,
            IsIndoor = vm.IsIndoor, District = vm.District.Trim(), Address = vm.Address.Trim(),
            PricePerHour = vm.PricePerHour, OwnerId = UserId,
            OpenHour = vm.OpenHour, CloseHour = vm.CloseHour,
            SlotDurationMinutes = CourtOptions.DefaultSlotMinutes(vm.SportType, vm.CourtFormat)
        };
        _db.Courts.Add(court);
        await _db.SaveChangesAsync();

        if (vm.Image is { Length: > 0 })
            await _images.SaveAsync(ImageFolder, court.Id.ToString(), vm.Image, ImageMaxBytes);   // ảnh đã được kiểm tra ở bước trên

        TempData["Msg"] = "Đã thêm sân.";
        return RedirectToAction(nameof(Manage));
    }

    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> Edit(int id)
    {
        var c = await FindManageable(id);
        if (c == null) return NotFound();
        return View("Form", new CourtFormVm
        {
            Id = c.Id, Name = c.Name, SportType = c.SportType, CourtFormat = c.CourtFormat, Surface = c.Surface,
            IsIndoor = c.IsIndoor, District = c.District, Address = c.Address, PricePerHour = c.PricePerHour,
            OpenHour = c.OpenHour, CloseHour = c.CloseHour,
            ImageUrl = _images.GetUrl(ImageFolder, c.Id.ToString())
        });
    }

    [Authorize(Roles = "Owner,Admin"), HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(8 * 1024 * 1024)]
    public async Task<IActionResult> Edit(CourtFormVm vm)
    {
        var c = await FindManageable(vm.Id);
        if (c == null) return NotFound();

        await ValidateFormAsync(vm);
        if (!ModelState.IsValid)
        {
            vm.ImageUrl = _images.GetUrl(ImageFolder, c.Id.ToString());
            return View("Form", vm);
        }

        // Đổi môn hoặc loại sân thì độ dài slot theo luật của loại sân mới; không đổi thì giữ nguyên (booking cũ không bị ảnh hưởng)
        var formatChanged = c.SportType != vm.SportType || c.CourtFormat != vm.CourtFormat;
        c.Name = vm.Name.Trim(); c.SportType = vm.SportType; c.CourtFormat = vm.CourtFormat; c.Surface = vm.Surface;
        if (formatChanged) c.SlotDurationMinutes = CourtOptions.DefaultSlotMinutes(vm.SportType, vm.CourtFormat);
        c.IsIndoor = vm.IsIndoor; c.District = vm.District.Trim(); c.Address = vm.Address.Trim(); c.PricePerHour = vm.PricePerHour;
        c.OpenHour = vm.OpenHour; c.CloseHour = vm.CloseHour;   // đổi giờ hoạt động: booking cũ giữ nguyên, chỉ ảnh hưởng lịch và lượt đặt mới
        await _db.SaveChangesAsync();

        if (vm.RemoveImage) _images.Delete(ImageFolder, c.Id.ToString());
        if (vm.Image is { Length: > 0 })
            await _images.SaveAsync(ImageFolder, c.Id.ToString(), vm.Image, ImageMaxBytes);

        TempData["Msg"] = "Đã cập nhật sân.";
        return RedirectToAction(nameof(Manage));
    }

    [Authorize(Roles = "Owner,Admin"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(int id)
    {
        var c = await FindManageable(id);
        if (c == null) return NotFound();
        c.Status = c.Status == CourtStatus.Active ? CourtStatus.Maintenance : CourtStatus.Active;
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Manage));
    }

    // Xóa mềm: chỉ đổi trạng thái sang Closed, giữ nguyên lịch đặt, đánh giá và các dữ liệu liên quan
    [Authorize(Roles = "Owner,Admin"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var c = await FindManageable(id);
        if (c == null) return NotFound();

        try
        {
            // Kiểm tra lịch sắp tới nằm TRONG transaction Serializable để không có lịch mới chen vào giữa lúc kiểm tra và lúc đóng sân
            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            var now = DateTime.Now;
            var hasUpcoming = await _db.Bookings.AnyAsync(b => b.CourtId == id && b.StartTime >= now
                && (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Confirmed));
            if (hasUpcoming)
            {
                TempData["Err"] = "Sân còn lịch đặt sắp tới, hãy hủy hoặc chờ qua lịch.";
                return RedirectToAction(nameof(Manage));
            }

            c.Status = CourtStatus.Closed;
            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            _log.LogInformation("Court {id} closed by user {userId}", c.Id, UserId);
            TempData["Msg"] = "Đã xóa sân (ngừng hoạt động).";
        }
        catch (Exception ex) when (ex is DbUpdateException or SqlException or InvalidOperationException)
        {
            _log.LogWarning(ex, "Could not close court {id}", id);
            TempData["Err"] = "Hệ thống đang bận, vui lòng thử lại.";
        }
        return RedirectToAction(nameof(Manage));
    }

    // Chủ sân chỉ sửa được sân của mình; Admin sửa được tất cả
    // Quyền xem Dashboard của một sân, dùng chung cho Details (để chuyển hướng) và Dashboard (để chặn truy cập)
    private async Task<bool> CanViewDashboardAsync(Court court)
    {
        if (User.Identity?.IsAuthenticated != true) return false;
        return User.IsInRole("Admin")
            || (User.IsInRole("Owner") && court.OwnerId == UserId)
            || (User.IsInRole("Staff") && await _db.Staffs.AnyAsync(s => s.UserId == UserId && s.CourtId == court.Id && s.IsActive));
    }

    // Tập sân người dùng được xem/quản lý, cùng quy tắc với CanViewDashboardAsync nhưng dạng truy vấn cho cả danh sách:
    // Admin = tất cả; Owner = sân có OwnerId là mình; Staff = sân được giao và còn IsActive
    private IQueryable<Court> ManageableCourts()
    {
        if (User.IsInRole("Admin")) return _db.Courts;
        var isOwner = User.IsInRole("Owner");
        var isStaff = User.IsInRole("Staff");
        var uid = UserId;
        return _db.Courts.Where(c => (isOwner && c.OwnerId == uid)
            || (isStaff && c.Status != CourtStatus.Closed && _db.Staffs.Any(s => s.UserId == uid && s.CourtId == c.Id && s.IsActive)));
    }

    private Task<Court?> FindManageable(int id) =>
        _db.Courts.FirstOrDefaultAsync(c => c.Id == id && (User.IsInRole("Admin") || c.OwnerId == UserId));

    // Kiểm tra loại sân, mặt sân phù hợp với môn đã chọn và ảnh tải lên
    private async Task ValidateFormAsync(CourtFormVm vm)
    {
        var formats = CourtOptions.FormatsFor(vm.SportType);
        if (formats.Length > 0 && !formats.Contains(vm.CourtFormat))
            ModelState.AddModelError(nameof(vm.CourtFormat), "Vui lòng chọn loại sân.");
        if (formats.Length == 0) vm.CourtFormat = CourtFormat.None;

        // Bóng đá luôn ngoài trời: ép về false ở server, không chỉ ẩn bằng JavaScript
        if (!CourtOptions.HasIndoorOption(vm.SportType)) vm.IsIndoor = false;

        if (!CourtOptions.SurfacesFor(vm.SportType).Contains(vm.Surface)) vm.Surface = CourtSurface.Unspecified;

        // Giờ hoạt động: giờ đóng phải sau giờ mở, và đủ chứa ít nhất một slot của loại sân này (kiểm tra ở server, không chỉ ở form)
        if (vm.CloseHour <= vm.OpenHour)
            ModelState.AddModelError(nameof(vm.CloseHour), "Giờ đóng cửa phải sau giờ mở cửa.");
        else if ((vm.CloseHour - vm.OpenHour) * 60 < CourtOptions.DefaultSlotMinutes(vm.SportType, vm.CourtFormat))
            ModelState.AddModelError(nameof(vm.CloseHour), "Khoảng giờ hoạt động phải đủ chứa ít nhất một slot của loại sân này.");

        if (vm.Image is { Length: > 0 })
        {
            var (ok, error) = await _images.ValidateAsync(vm.Image, ImageMaxBytes);
            if (!ok) ModelState.AddModelError(nameof(vm.Image), error!);
        }
    }
}
