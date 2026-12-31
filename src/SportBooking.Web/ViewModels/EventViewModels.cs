using System.ComponentModel.DataAnnotations;
using SportBooking.Web.Models;
namespace SportBooking.Web.ViewModels;

public class EventListVm
{
    public List<Event> Events { get; set; } = new();
    public Dictionary<int, int> Registered { get; set; } = new();   // EventId -> số người đang đăng ký
    public List<Court> Courts { get; set; } = new();                // cho ô lọc theo sân
    public SportType? Sport { get; set; }
    public int? CourtId { get; set; }
    public DateTime? Date { get; set; }
}

// Thẻ sự kiện, dùng chung cho trang chủ và trang Sự kiện (_EventCard.cshtml)
public record EventCardVm(Event Event, int Registered);

public class EventDetailsVm
{
    public Event Event { get; set; } = null!;
    public int Registered { get; set; }
    public EventRegistration? Mine { get; set; }      // đăng ký còn hiệu lực của khách đang xem, null = chưa đăng ký
    public bool IsRegistered => Mine != null;
    public bool AwaitingPayment => Mine?.Status == RegistrationStatus.Registered && Event.EntryFee > 0;
}

// Trang QR phí sự kiện (Views/Events/Pay.cshtml)
public class EventPayVm
{
    public Event Event { get; set; } = null!;
    public string PaymentCode { get; set; } = "";
    public GatewayVm Qr { get; set; } = null!;
    // Nội dung hiện trong app ngân hàng: VietQrService chỉ giữ chữ và số, tối đa 25 ký tự theo giới hạn của mã QR
    public string BankContent
    {
        get { var s = string.Concat(PaymentCode.Where(char.IsAsciiLetterOrDigit)); return s.Length > 25 ? s[..25] : s; }
    }
}

// Không có OwnerId: chủ sự kiện luôn lấy từ tài khoản đang đăng nhập
public class EventFormVm
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên sự kiện."), StringLength(150, ErrorMessage = "Tên tối đa 150 ký tự.")]
    public string Title { get; set; } = "";

    [StringLength(1000, ErrorMessage = "Mô tả tối đa 1000 ký tự.")]
    public string? Description { get; set; }

    public int? CourtId { get; set; }

    [EnumDataType(typeof(SportType))]
    public SportType SportType { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn giờ bắt đầu.")] public DateTime? StartTime { get; set; }
    [Required(ErrorMessage = "Vui lòng chọn giờ kết thúc.")] public DateTime? EndTime { get; set; }
    [Required(ErrorMessage = "Vui lòng chọn hạn đăng ký.")] public DateTime? RegistrationDeadline { get; set; }

    [Range(1, 1000, ErrorMessage = "Số người từ 1 đến 1000.")]
    public int MaxParticipants { get; set; } = 10;

    [Range(typeof(decimal), "0", "100000000", ErrorMessage = "Phí từ 0 đến 100.000.000đ.")]
    public decimal EntryFee { get; set; }

    public bool Publish { get; set; }   // false = bản nháp

    [Display(Name = "Ảnh sự kiện")]
    public IFormFile? Image { get; set; }
    public bool RemoveImage { get; set; }      // bỏ ảnh riêng, quay về ảnh của môn
    public string? ImageUrl { get; set; }      // chỉ để hiện ảnh đang dùng, server không nhận từ form

    public List<Court> MyCourts { get; set; } = new();
}
