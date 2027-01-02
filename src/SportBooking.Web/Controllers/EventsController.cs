using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportBooking.Web.Data;
using SportBooking.Web.Extensions;
using SportBooking.Web.Models;
using SportBooking.Web.Services;
using SportBooking.Web.ViewModels;
namespace SportBooking.Web.Controllers;

public class EventsController : Controller
{
    private const string ImageFolder = "events";
    private const long ImageMaxBytes = 4 * 1024 * 1024;

    private readonly AppDbContext _db;
    private readonly IEventService _events;
    private readonly INotificationService _notifications;
    private readonly IImageStore _images;
    private readonly IGatewayVmFactory _gateway;
    public EventsController(AppDbContext db, IEventService events, INotificationService notifications, IImageStore images, IGatewayVmFactory gateway)
    { _db = db; _events = events; _notifications = notifications; _images = images; _gateway = gateway; }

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
        var reg = uid == null ? null : await _db.EventRegistrations.AsNoTracking().FirstOrDefaultAsync(r =>
            r.EventId == id && r.UserId == uid && r.Status != RegistrationStatus.Cancelled);
        var mine = reg != null;
        // Bản nháp: chỉ chủ sự kiện. Đã hủy: chủ sự kiện và người đã đăng ký (để biết là đã hủy)
        if (!isOwner && ev.Status != EventStatus.Published && !(ev.Status == EventStatus.Cancelled && mine))
            return NotFound();

        var counts = await CountAsync(new List<Event> { ev });
        return View(new EventDetailsVm { Event = ev, Mine = reg, Registered = counts.GetValueOrDefault(ev.Id) });
    }

    // ---------- Khách ----------
    [Authorize(Roles = "Customer"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(int id)
    {
        var r = await _events.RegisterAsync(id, UserId!);
        if (r.Ok) await _notifications.CreateManyAsync(_db.Events.Where(e => e.Id == id).Select(e => new NotificationTarget { UserId = e.OwnerId, Name = e.Title }), NotificationType.EventRegistration, "Đăng ký sự kiện mới", title => $"{User.FindFirst("FullName")?.Value ?? "Một khách"} vừa đăng ký \"{title}\".", $"/Events/Registrations/{id}");
        // Có phí thì sang thẳng trang QR, miễn phí thì xong luôn
        if (r.Ok && await _db.Events.AnyAsync(e => e.Id == id && e.EntryFee > 0))
        {
            TempData["Msg"] = r.Message;
            return RedirectToAction(nameof(Pay), new { id });
        }
        return Back(id, r);
    }

    // Trang QR phí sự kiện. Chỉ dành cho người đã giữ chỗ và chưa xác nhận chuyển khoản
    [Authorize(Roles = "Customer"), HttpGet]
    public async Task<IActionResult> Pay(int id)
    {
        var uid = UserId!;
        var ev = await _db.Events.AsNoTracking().Include(e => e.Court).FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null || ev.Status == EventStatus.Draft) return NotFound();
        var waiting = await _db.EventRegistrations.AnyAsync(r => r.EventId == id && r.UserId == uid && r.Status == RegistrationStatus.Registered);
        if (!waiting || ev.EntryFee <= 0 || ev.Status != EventStatus.Published || ev.EndTime <= DateTime.Now)
            return RedirectToAction(nameof(Details), new { id });

        var code = EventService.PaymentCode(id, uid);
        var qr = _gateway.Build(PaymentMethod.BankTransfer, ev.EntryFee, code);
        qr.EnteredCode = TempData["TxnCode"] as string;   // giữ lại mã khách vừa nhập khi báo lỗi
        qr.CodeError = TempData["TxnErr"] as string;
        return View(new EventPayVm { Event = ev, PaymentCode = code, Qr = qr });
    }

    [Authorize(Roles = "Customer"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmPayment(int id, decimal fee, string? transactionCode)
    {
        var (code, _) = TransactionCodes.Check(transactionCode);
        var r = await _events.ConfirmPaymentAsync(id, UserId!, fee, transactionCode);
        if (!r.Ok && (r.Message == TransactionCodes.FormatError || r.Message == TransactionCodes.UsedError || r.Message.StartsWith("Hệ thống đang bận")))
        {
            // Sai mã thì ở lại trang QR để khách sửa
            TempData["TxnErr"] = r.Message;
            TempData["TxnCode"] = transactionCode?.Trim() is { Length: > 0 and <= 60 } typed ? typed : null;
            return RedirectToAction(nameof(Pay), new { id });
        }
        if (r.Ok)
        {
            await _notifications.CreateManyAsync(_db.Events.Where(e => e.Id == id).Select(e => new NotificationTarget { UserId = e.OwnerId, Name = e.Title }), NotificationType.PaymentConfirmed, "Khách đã thanh toán phí sự kiện", title => $"{User.FindFirst("FullName")?.Value ?? "Một khách"} đã thanh toán {fee.ToVnd()} đ cho \"{title}\". Mã giao dịch {code}. Hệ thống đã tự xác nhận, bạn không cần thao tác.", $"/Events/Registrations/{id}");
            await _notifications.CreateManyAsync(_db.Events.Where(e => e.Id == id).Select(e => new NotificationTarget { UserId = UserId!, Name = e.Title }), NotificationType.PaymentConfirmed, "Thanh toán thành công!", title => $"Đăng ký \"{title}\" đã được xác nhận. Số tiền {fee.ToVnd()} đ, mã giao dịch {code}.", $"/Events/Details/{id}");
            TempData["Confetti"] = true;   // trang chi tiết bắn pháo giấy một lần
        }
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

    [Authorize(Roles = "Owner"), HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(8 * 1024 * 1024)]
    public async Task<IActionResult> Create(EventFormVm vm)
    {
        vm.Id = 0;
        await ValidateAsync(vm, 0, null);
        if (!ModelState.IsValid) return View("Form", await FillAsync(vm));

        var ev = new Event { OwnerId = UserId! };
        Apply(vm, ev);
        _db.Events.Add(ev);
        await _db.SaveChangesAsync();
        await SaveImageAsync(vm, ev);   // cần Id nên lưu ảnh sau khi đã có sự kiện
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
            MaxParticipants = ev.MaxParticipants, EntryFee = ev.EntryFee, Publish = ev.Status == EventStatus.Published, ImageUrl = ev.ImageUrl
        }));
    }

    [Authorize(Roles = "Owner"), HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(8 * 1024 * 1024)]
    public async Task<IActionResult> Edit(int id, EventFormVm vm)
    {
        var ev = await FindOwnedAsync(id);
        if (ev == null || ev.Status == EventStatus.Cancelled) return NotFound();
        vm.Id = id;
        vm.ImageUrl = ev.ImageUrl;

        var taken = await _db.EventRegistrations.CountAsync(r => r.EventId == id && r.Status != RegistrationStatus.Cancelled);
        await ValidateAsync(vm, taken, ev?.CourtId);
        if (!ModelState.IsValid) return View("Form", await FillAsync(vm));

        var wasPublished = ev.Status == EventStatus.Published;   // chỉ báo "sự kiện mới" khi vừa chuyển từ nháp sang công khai
        Apply(vm, ev);
        await _db.SaveChangesAsync();
        await SaveImageAsync(vm, ev);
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
        _db.EventRegistrations.Where(r => r.EventId == id && r.Status != RegistrationStatus.Cancelled)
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
        if (vm.Image is { Length: > 0 })
        {
            var (ok, error) = await _images.ValidateAsync(vm.Image, ImageMaxBytes);
            if (!ok) ModelState.AddModelError(nameof(vm.Image), error!);
        }
        if (vm.MaxParticipants < taken) ModelState.AddModelError(nameof(vm.MaxParticipants), $"Đã có {taken} người đăng ký, không thể giảm thấp hơn.");
        if (!vm.Publish && taken > 0) ModelState.AddModelError(nameof(vm.Publish), "Sự kiện đã có người đăng ký, không thể chuyển về bản nháp.");
    }

    // Ảnh nằm trong uploads/events/<mã sự kiện>, đường dẫn lưu vào Events.ImageUrl. Ảnh mới thay ảnh cũ
    private async Task SaveImageAsync(EventFormVm vm, Event ev)
    {
        var key = ev.Id.ToString();
        if (vm.Image is { Length: > 0 })
        {
            var (ok, error) = await _images.SaveAsync(ImageFolder, key, vm.Image, ImageMaxBytes);
            if (!ok) { TempData["Err"] = error; return; }
            ev.ImageUrl = _images.GetUrl(ImageFolder, key);
        }
        else if (vm.RemoveImage && ev.ImageUrl != null)
        {
            _images.Delete(ImageFolder, key);
            ev.ImageUrl = null;
        }
        else return;
        await _db.SaveChangesAsync();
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
            .Where(r => ids.Contains(r.EventId) && r.Status != RegistrationStatus.Cancelled)
            .GroupBy(r => r.EventId).Select(g => new { g.Key, N = g.Count() }).ToListAsync();
        return rows.ToDictionary(x => x.Key, x => x.N);
    }
}
