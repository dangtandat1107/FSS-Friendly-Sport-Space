using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportBooking.Web.Data;
using SportBooking.Web.Models;
using SportBooking.Web.Services;
using SportBooking.Web.ViewModels;
namespace SportBooking.Web.Controllers;

public class EventsController : Controller
{
    private readonly AppDbContext _db;
    private readonly IEventService _events;
    private readonly INotificationService _notifications;
    public EventsController(AppDbContext db, IEventService events, INotificationService notifications)
    { _db = db; _events = events; _notifications = notifications; }

    private string? UserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

    // ---------- Công khai: chỉ sự kiện đã công bố và chưa kết thúc ----------
    public async Task<IActionResult> Index(SportType? sport, int? courtId, DateTime? date)
    {
        var now = DateTime.Now;
        var open = _db.Events.AsNoTracking().Where(e => e.Status == EventStatus.Published && e.EndTime >= now);
        var courts = await _db.Courts.AsNoTracking()
            .Where(c => c.Status != CourtStatus.Closed && open.Any(e => e.CourtId == c.Id)).OrderBy(c => c.Name).ToListAsync();

        var q = open;
        if (sport != null) q = q.Where(e => e.SportType == sport);
        if (courtId != null) q = q.Where(e => e.CourtId == courtId);
        if (date is { } d)
        {
            var d0 = d.Date; var d1 = d0.AddDays(1);
            q = q.Where(e => e.StartTime >= d0 && e.StartTime < d1);
        }
        var list = await q.Include(e => e.Court).OrderBy(e => e.StartTime).ToListAsync();
        return View(new EventListVm
        {
            Events = list, Courts = courts, Sport = sport, CourtId = courtId, Date = date,
            Registered = await CountAsync(list)
        });
    }

    public async Task<IActionResult> Details(int id)
    {
        var ev = await _db.Events.AsNoTracking().Include(e => e.Court).FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return NotFound();

        var uid = UserId;
        var isOwner = User.IsInRole("Owner") && ev.OwnerId == uid;
        var mine = uid != null && await _db.EventRegistrations.AnyAsync(r =>
            r.EventId == id && r.UserId == uid && r.Status == RegistrationStatus.Registered);
        // Bản nháp: chỉ chủ sự kiện. Đã hủy: chủ sự kiện và người đã đăng ký (để biết là đã hủy)
        if (!isOwner && ev.Status != EventStatus.Published && !(ev.Status == EventStatus.Cancelled && mine))
            return NotFound();

        var counts = await CountAsync(new List<Event> { ev });
        return View(new EventDetailsVm { Event = ev, IsRegistered = mine, Registered = counts.GetValueOrDefault(ev.Id) });
    }

    // ---------- Khách ----------
    [Authorize(Roles = "Customer"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(int id)
    {
        var r = await _events.RegisterAsync(id, UserId!);
        if (r.Ok) await _notifications.CreateManyAsync(_db.Events.Where(e => e.Id == id).Select(e => new NotificationTarget { UserId = e.OwnerId, Name = e.Title }), NotificationType.EventRegistration, "Đăng ký sự kiện mới", title => $"{User.FindFirst("FullName")?.Value ?? "Một khách"} vừa đăng ký \"{title}\".", $"/Events/Registrations/{id}");
        return Back(id, r);
    }

    [Authorize(Roles = "Customer"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Unregister(int id) => Back(id, await _events.CancelRegistrationAsync(id, UserId!));

    private IActionResult Back(int id, (bool Ok, string Message) r)
    {
        TempData[r.Ok ? "Msg" : "Err"] = r.Message;
        return RedirectToAction(nameof(Details), new { id });
    }

    // ---------- Chủ sân ----------
    [Authorize(Roles = "Owner")]
    public async Task<IActionResult> Mine()
    {
        var list = await _db.Events.AsNoTracking().Include(e => e.Court)
            .Where(e => e.OwnerId == UserId).OrderByDescending(e => e.StartTime).ToListAsync();
        return View(new EventListVm { Events = list, Registered = await CountAsync(list) });
    }

    [Authorize(Roles = "Owner")]
    public async Task<IActionResult> Registrations(int id)
    {
        var ev = await _db.Events.AsNoTracking()
            .Include(e => e.Registrations).ThenInclude(r => r.User)
            .FirstOrDefaultAsync(e => e.Id == id && e.OwnerId == UserId);
        return ev == null ? NotFound() : View(ev);
    }

    [Authorize(Roles = "Owner"), HttpGet]
    public async Task<IActionResult> Create() => View("Form", await FillAsync(new EventFormVm()));

    [Authorize(Roles = "Owner"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(EventFormVm vm)
    {
        vm.Id = 0;
        await ValidateAsync(vm, 0, null);
        if (!ModelState.IsValid) return View("Form", await FillAsync(vm));

        var ev = new Event { OwnerId = UserId! };
        Apply(vm, ev);
        _db.Events.Add(ev);
        await _db.SaveChangesAsync();
        if (ev.Status == EventStatus.Published && ev.CourtId != null) await _notifications.CreateManyAsync(FavoriteTargets(ev), NotificationType.EventRegistration, "Sự kiện mới tại sân bạn thích", court => $"\"{ev.Title}\" tại {court}, {ev.StartTime:HH:mm} ngày {ev.StartTime:dd/MM/yyyy}.", $"/Events/Details/{ev.Id}");
        TempData["Msg"] = "Đã tạo sự kiện.";
        return RedirectToAction(nameof(Mine));
    }

    [Authorize(Roles = "Owner"), HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var ev = await FindOwnedAsync(id);
        if (ev == null || ev.Status == EventStatus.Cancelled) return NotFound();
        return View("Form", await FillAsync(new EventFormVm
        {
            Id = ev.Id, Title = ev.Title, Description = ev.Description, CourtId = ev.CourtId, SportType = ev.SportType,
            StartTime = ev.StartTime, EndTime = ev.EndTime, RegistrationDeadline = ev.RegistrationDeadline,
            MaxParticipants = ev.MaxParticipants, EntryFee = ev.EntryFee, Publish = ev.Status == EventStatus.Published
        }));
    }

    [Authorize(Roles = "Owner"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, EventFormVm vm)
    {
        var ev = await FindOwnedAsync(id);
        if (ev == null || ev.Status == EventStatus.Cancelled) return NotFound();
        vm.Id = id;

        var taken = await _db.EventRegistrations.CountAsync(r => r.EventId == id && r.Status == RegistrationStatus.Registered);
        await ValidateAsync(vm, taken, ev?.CourtId);
        if (!ModelState.IsValid) return View("Form", await FillAsync(vm));

        var wasPublished = ev.Status == EventStatus.Published;   // chỉ báo "sự kiện mới" khi vừa chuyển từ nháp sang công khai
        Apply(vm, ev);
        await _db.SaveChangesAsync();
        if (!wasPublished && ev.Status == EventStatus.Published && ev.CourtId != null) await _notifications.CreateManyAsync(FavoriteTargets(ev), NotificationType.EventRegistration, "Sự kiện mới tại sân bạn thích", court => $"\"{ev.Title}\" tại {court}, {ev.StartTime:HH:mm} ngày {ev.StartTime:dd/MM/yyyy}.", $"/Events/Details/{ev.Id}");
        if (ev.Status == EventStatus.Published) await _notifications.CreateManyAsync(RegisteredTargets(id), NotificationType.EventRegistration, "Sự kiện bạn đăng ký có cập nhật", title => $"\"{title}\" bắt đầu lúc {ev.StartTime:HH:mm dd/MM/yyyy}. Bấm để xem thông tin mới.", $"/Events/Details/{id}");
        TempData["Msg"] = "Đã cập nhật sự kiện.";
        return RedirectToAction(nameof(Mine));
    }

    // Hủy = đổi trạng thái, giữ lại dòng và danh sách đăng ký
    [Authorize(Roles = "Owner"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var ev = await FindOwnedAsync(id);
        if (ev == null) return NotFound();
        ev.Status = EventStatus.Cancelled;
        await _db.SaveChangesAsync();
        await _notifications.CreateManyAsync(RegisteredTargets(id), NotificationType.EventRegistration, "Sự kiện bị hủy", title => $"Chủ sân đã hủy \"{title}\", dự kiến lúc {ev.StartTime:HH:mm dd/MM/yyyy}.", $"/Events/Details/{id}");
        TempData["Msg"] = "Đã hủy sự kiện.";
        return RedirectToAction(nameof(Mine));
    }

    // ---------- Dùng chung ----------
    // Khách đang đăng ký sự kiện, để gửi thông báo
    private IQueryable<NotificationTarget> RegisteredTargets(int id) =>
        _db.EventRegistrations.Where(r => r.EventId == id && r.Status == RegistrationStatus.Registered)
            .Select(r => new NotificationTarget { UserId = r.UserId, Name = r.Event!.Title });

    // Chỉ những khách đã thích đúng sân của sự kiện. Ai đã nhận tin về sự kiện này rồi thì bỏ qua, để ẩn rồi mở lại không báo lặp
    private IQueryable<NotificationTarget> FavoriteTargets(Event ev)
    {
        var (link, title) = ($"/Events/Details/{ev.Id}", "Sự kiện mới tại sân bạn thích");
        return _db.UserFavorites
            .Where(f => f.CourtId == ev.CourtId && f.UserId != ev.OwnerId
                && !_db.Notifications.Any(n => n.UserId == f.UserId && n.LinkUrl == link && n.Title == title))
            .Select(f => new NotificationTarget { UserId = f.UserId, Name = f.Court!.Name });
    }

    private Task<Event?> FindOwnedAsync(int id) =>
        _db.Events.FirstOrDefaultAsync(e => e.Id == id && e.OwnerId == UserId);

    private async Task<EventFormVm> FillAsync(EventFormVm vm)
    {
        // Ẩn sân đã ngừng hoạt động, trừ sân đang gắn với sự kiện này
        vm.MyCourts = await _db.Courts.AsNoTracking()
            .Where(c => c.OwnerId == UserId && (c.Status != CourtStatus.Closed || c.Id == vm.CourtId))
            .OrderBy(c => c.Name).ToListAsync();
        return vm;
    }

    private async Task ValidateAsync(EventFormVm vm, int taken, int? currentCourtId)
    {
        if (vm.CourtId != null)
        {
            // Chỉ được chọn sân của chính mình; môn lấy theo sân để không lệch dữ liệu
            var court = await _db.Courts.AsNoTracking().FirstOrDefaultAsync(c => c.Id == vm.CourtId && c.OwnerId == UserId);
            if (court == null || (court.Status == CourtStatus.Closed && court.Id != currentCourtId))
                ModelState.AddModelError(nameof(vm.CourtId), "Sân không hợp lệ hoặc đã ngừng hoạt động.");
            else vm.SportType = court.SportType;
        }
        if (vm.StartTime <= DateTime.Now) ModelState.AddModelError(nameof(vm.StartTime), "Giờ bắt đầu phải ở tương lai.");
        if (vm.EndTime <= vm.StartTime) ModelState.AddModelError(nameof(vm.EndTime), "Giờ kết thúc phải sau giờ bắt đầu.");
        if (vm.RegistrationDeadline > vm.StartTime) ModelState.AddModelError(nameof(vm.RegistrationDeadline), "Hạn đăng ký không được sau giờ bắt đầu.");
        if (vm.MaxParticipants < taken) ModelState.AddModelError(nameof(vm.MaxParticipants), $"Đã có {taken} người đăng ký, không thể giảm thấp hơn.");
        if (!vm.Publish && taken > 0) ModelState.AddModelError(nameof(vm.Publish), "Sự kiện đã có người đăng ký, không thể chuyển về bản nháp.");
    }

    private static void Apply(EventFormVm vm, Event ev)
    {
        ev.Title = vm.Title.Trim();
        ev.Description = string.IsNullOrWhiteSpace(vm.Description) ? null : vm.Description.Trim();
        ev.CourtId = vm.CourtId;
        ev.SportType = vm.SportType;
        ev.StartTime = vm.StartTime!.Value;
        ev.EndTime = vm.EndTime!.Value;
        ev.RegistrationDeadline = vm.RegistrationDeadline!.Value;
        ev.MaxParticipants = vm.MaxParticipants;
        ev.EntryFee = Math.Round(vm.EntryFee, 0);
        ev.Status = vm.Publish ? EventStatus.Published : EventStatus.Draft;
    }

    private async Task<Dictionary<int, int>> CountAsync(List<Event> list)
    {
        var ids = list.Select(e => e.Id).ToList();
        var rows = await _db.EventRegistrations.AsNoTracking()
            .Where(r => ids.Contains(r.EventId) && r.Status == RegistrationStatus.Registered)
            .GroupBy(r => r.EventId).Select(g => new { g.Key, N = g.Count() }).ToListAsync();
        return rows.ToDictionary(x => x.Key, x => x.N);
    }
}
