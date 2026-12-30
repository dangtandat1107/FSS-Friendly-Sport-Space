using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportBooking.Web.Services;
namespace SportBooking.Web.Controllers;

// Chuông thông báo trên thanh menu (mọi vai trò đã đăng nhập). Trình duyệt gọi UnreadCount mỗi 5 giây, xem cuối js/site.js
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class NotificationsController : Controller
{
    private const int PageSize = 15;
    private readonly INotificationService _notifications;
    public NotificationsController(INotificationService notifications) => _notifications = notifications;

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public async Task<IActionResult> UnreadCount() => Json(new { count = await _notifications.CountUnreadAsync(UserId) });

    [HttpGet]
    public async Task<IActionResult> List()
    {
        var list = await _notifications.GetRecentAsync(UserId);
        return Json(new
        {
            items = list.Select(n => new
            {
                id = n.Id, type = n.Type.ToString(), emoji = n.Emoji, css = n.Css, title = n.Title, message = n.Message,
                linkUrl = n.LinkUrl, isRead = n.IsRead, timeAgo = n.TimeAgo
            })
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Read(int id)
    {
        await _notifications.MarkReadAsync(UserId, id);
        return Json(new { ok = true });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReadAll()
    {
        await _notifications.MarkAllReadAsync(UserId);
        return Json(new { ok = true });
    }

    // Lịch sử đầy đủ. unread=true: chỉ thông báo chưa đọc
    [HttpGet]
    public async Task<IActionResult> Inbox(int page = 1, bool unread = false)
        => View(await _notifications.GetInboxAsync(UserId, page, PageSize, unread));
}
