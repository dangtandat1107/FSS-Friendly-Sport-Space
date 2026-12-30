using SportBooking.Web.Extensions;
using SportBooking.Web.Models;
namespace SportBooking.Web.ViewModels;

public class NotificationDto
{
    public int Id { get; set; }
    public NotificationType Type { get; set; }
    public string Icon { get; set; } = "";            // tên icon, xem NotificationService.MapIcon
    public string Css { get; set; } = "";             // class màu, xem NotificationService.MapColor
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string? LinkUrl { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }
    public string TimeAgo => CreatedAt.TimeAgo();     // "2 phút trước", dùng lại helper sẵn có
}

// Trang Notifications/Inbox: lịch sử đầy đủ, phân trang đơn giản
public class NotificationInboxVm
{
    public List<NotificationDto> Items { get; set; } = new();
    public int Page { get; set; } = 1;
    public int TotalPages { get; set; } = 1;
    public int Total { get; set; }
    public int Unread { get; set; }
    public bool OnlyUnread { get; set; }
}
