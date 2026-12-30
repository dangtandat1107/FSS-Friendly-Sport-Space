namespace SportBooking.Web.Models;

// Không đổi thứ tự hoặc xóa giá trị đã có, vì database lưu số nguyên của enum
public enum NotificationType
{
    BookingCreated = 0,
    BookingCancelled = 1,
    PaymentConfirmed = 2,
    IncidentReported = 3,
    IncidentEscalated = 4,
    EventRegistration = 5,
    Reminder = 6,
    SystemInfo = 7
}

// Một dòng thông báo của một người dùng (hiện ở chuông trên thanh menu và trang Notifications/Inbox)
public class Notification
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";          // người NHẬN thông báo
    public ApplicationUser? User { get; set; }
    public NotificationType Type { get; set; }
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string? LinkUrl { get; set; }              // đường dẫn nội bộ, bắt đầu bằng "/". null = bấm vào không chuyển trang
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
