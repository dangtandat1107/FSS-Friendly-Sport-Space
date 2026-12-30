namespace SportBooking.Web.Models;

// Sự kiện do chủ sân tạo để khách đăng ký tham gia (không ghép đội, không thanh toán online)
public class Event
{
    public int Id { get; set; }
    public string OwnerId { get; set; } = "";
    public ApplicationUser? Owner { get; set; }
    public int? CourtId { get; set; }          // có thể không gắn với sân cụ thể
    public Court? Court { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public SportType SportType { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public DateTime RegistrationDeadline { get; set; }
    public int MaxParticipants { get; set; }
    // Chỉ để hiển thị (0 = miễn phí). Hệ thống không trừ tiền, không tạo Payments; khách trả trực tiếp cho chủ sân
    public decimal EntryFee { get; set; }
    public EventStatus Status { get; set; } = EventStatus.Draft;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public List<EventRegistration> Registrations { get; set; } = new();
}

// Hủy đăng ký chỉ đổi Status, đăng ký lại dùng lại đúng dòng cũ (vì (EventId, UserId) là duy nhất)
public class EventRegistration
{
    public int Id { get; set; }
    public int EventId { get; set; }
    public Event? Event { get; set; }
    public string UserId { get; set; } = "";
    public ApplicationUser? User { get; set; }
    public DateTime RegisteredAt { get; set; } = DateTime.Now;
    public RegistrationStatus Status { get; set; } = RegistrationStatus.Registered;
}
