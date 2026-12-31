using Microsoft.EntityFrameworkCore;
using SportBooking.Web.Data;
using SportBooking.Web.Models;
using SportBooking.Web.ViewModels;
namespace SportBooking.Web.Services;

// Người nhận khi gửi cho nhiều người. Name là tên sân hoặc tên sự kiện để ghép vào nội dung (có thể để trống)
// (class có thuộc tính thay vì record có constructor để EF dịch được Concat sang SQL)
public class NotificationTarget
{
    public string UserId { get; set; } = "";
    public string Name { get; set; } = "";
}

public interface INotificationService
{
    /// <summary>Ghi một thông báo cho một người. Không bao giờ ném lỗi ra ngoài: ghi lỗi thì chỉ log warning.</summary>
    Task CreateAsync(string userId, NotificationType type, string title, string message, string? linkUrl);

    /// <summary>Ghi cùng một thông báo cho nhiều người. Truy vấn tìm người nhận cũng chạy trong try/catch nên không làm hỏng luồng chính.</summary>
    Task CreateManyAsync(IQueryable<NotificationTarget> targets, NotificationType type, string title, Func<string, string> message, string? linkUrl);

    Task<int> CountUnreadAsync(string userId);
    Task<List<NotificationDto>> GetRecentAsync(string userId, int take = 20);   // mới nhất trước
    Task<NotificationInboxVm> GetInboxAsync(string userId, int page, int pageSize, bool onlyUnread);
    Task MarkReadAsync(string userId, int id);
    Task MarkAllReadAsync(string userId);
}

public class NotificationService : INotificationService
{
    // Bấm nút hai lần liên tiếp (ví dụ "Tôi đã chuyển khoản") thì chỉ báo một lần. So cả đường dẫn: hai sự kiện trùng tên, trùng giờ là hai tin khác nhau. Sự cố không áp dụng: thà báo thừa còn hơn sót
    private static readonly TimeSpan DuplicateWindow = TimeSpan.FromMinutes(5);

    private readonly AppDbContext _db;               // chỉ dùng để ĐỌC và đánh dấu đã đọc
    private readonly IServiceScopeFactory _scopes;   // GHI thông báo bằng DbContext riêng, xem SaveAsync
    private readonly ILogger<NotificationService> _log;

    public NotificationService(AppDbContext db, IServiceScopeFactory scopes, ILogger<NotificationService> log)
    { _db = db; _scopes = scopes; _log = log; }

    // ================= Ghi =================
    public async Task CreateAsync(string userId, NotificationType type, string title, string message, string? linkUrl)
    {
        try { await SaveAsync(new[] { (userId, message) }, type, title, linkUrl); }
        catch (Exception ex) { _log.LogWarning(ex, "Không ghi được thông báo {Type} cho {User}", type, userId); }
    }

    public async Task CreateManyAsync(IQueryable<NotificationTarget> targets, NotificationType type, string title, Func<string, string> message, string? linkUrl)
    {
        try
        {
            var list = await targets.ToListAsync();
            await SaveAsync(list.DistinctBy(t => t.UserId).Select(t => (t.UserId, message(t.Name))).ToList(), type, title, linkUrl);
        }
        catch (Exception ex) { _log.LogWarning(ex, "Không ghi được thông báo {Type}", type); }
    }

    // Dùng scope (DbContext) riêng thay vì _db của request. Nếu dùng chung, một dòng thông báo lỗi sẽ kẹt lại trong ChangeTracker
    // và làm hỏng lần SaveChanges kế tiếp của luồng đặt sân, thanh toán; ngược lại cũng không vô tình lưu hộ thay đổi dở dang của luồng chính.
    private async Task SaveAsync(IReadOnlyCollection<(string UserId, string Message)> items, NotificationType type, string title, string? linkUrl)
    {
        if (items.Count == 0) return;
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var now = DateTime.Now;
        title = Cut(title, 150);
        linkUrl = SafeLink(linkUrl);
        var checkDuplicate = type is not (NotificationType.IncidentReported or NotificationType.IncidentEscalated);

        foreach (var (userId, raw) in items)
        {
            if (string.IsNullOrEmpty(userId)) continue;
            var message = Cut(raw, 500);
            var since = now - DuplicateWindow;
            if (checkDuplicate && await db.Notifications.AnyAsync(n => n.UserId == userId && n.Type == type
                    && n.Title == title && n.Message == message && n.LinkUrl == linkUrl && n.CreatedAt >= since)) continue;
            db.Notifications.Add(new Notification { UserId = userId, Type = type, Title = title, Message = message, LinkUrl = linkUrl, CreatedAt = now });
        }
        await db.SaveChangesAsync();
    }

    private static string Cut(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";

    // Chỉ nhận đường dẫn nội bộ ("/Bookings/Manage"), bỏ link ra ngoài ("https://...", "//...")
    private static string? SafeLink(string? url) =>
        url is { Length: > 0 and <= 300 } && url[0] == '/' && !url.StartsWith("//") && !url.StartsWith("/\\") ? url : null;

    // ================= Đọc =================
    public Task<int> CountUnreadAsync(string userId) =>
        _db.Notifications.AsNoTracking().CountAsync(n => n.UserId == userId && !n.IsRead);

    public async Task<List<NotificationDto>> GetRecentAsync(string userId, int take = 20)
    {
        var rows = await _db.Notifications.AsNoTracking().Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id).Take(take).ToListAsync();
        return rows.Select(ToDto).ToList();
    }

    public async Task<NotificationInboxVm> GetInboxAsync(string userId, int page, int pageSize, bool onlyUnread)
    {
        var mine = _db.Notifications.AsNoTracking().Where(n => n.UserId == userId);
        var unread = await mine.CountAsync(n => !n.IsRead);
        var q = onlyUnread ? mine.Where(n => !n.IsRead) : mine;
        var total = onlyUnread ? unread : await mine.CountAsync();
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Clamp(page, 1, pages);
        var rows = await q.OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new NotificationInboxVm
        {
            Items = rows.Select(ToDto).ToList(), Page = page, TotalPages = pages, Total = total, Unread = unread, OnlyUnread = onlyUnread
        };
    }

    // ================= Đánh dấu đã đọc =================
    // Luôn lọc theo UserId nên không ai đánh dấu được thông báo của người khác
    public Task MarkReadAsync(string userId, int id) =>
        _db.Notifications.Where(n => n.Id == id && n.UserId == userId && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));

    public Task MarkAllReadAsync(string userId) =>
        _db.Notifications.Where(n => n.UserId == userId && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));

    // ================= Hiển thị =================
    // Tên icon theo loại, là tên file trong wwwroot/images/icons. View vẽ bằng partial _Icon, chuông vẽ bằng fssIcon() trong site.js
    public static string MapIcon(NotificationType t) => t switch
    {
        NotificationType.BookingCreated    => "calendar",
        NotificationType.PaymentConfirmed  => "check",
        NotificationType.IncidentReported  => "alert",
        NotificationType.IncidentEscalated => "flame",
        NotificationType.BookingCancelled  => "x",
        NotificationType.EventRegistration => "ticket",
        NotificationType.Reminder          => "clock",
        _                                  => "info"
    };

    // Class màu theo loại. Màu thật nằm trong site.css (.notif-green, .notif-blue...) và đều đọc từ biến CSS
    public static string MapColor(NotificationType t) => t switch
    {
        NotificationType.BookingCreated    => "notif-green",
        NotificationType.PaymentConfirmed  => "notif-blue",
        NotificationType.IncidentReported  => "notif-red",
        NotificationType.IncidentEscalated => "notif-orange",
        NotificationType.EventRegistration => "notif-purple",
        NotificationType.Reminder          => "notif-yellow",
        _                                  => "notif-gray"
    };

    private static NotificationDto ToDto(Notification n)
    {
        return new NotificationDto
        {
            Id = n.Id, Type = n.Type, Icon = MapIcon(n.Type), Css = MapColor(n.Type), Title = n.Title, Message = n.Message,
            LinkUrl = n.LinkUrl, IsRead = n.IsRead, CreatedAt = n.CreatedAt
        };
    }
}
