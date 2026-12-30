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
    public bool IsRegistered { get; set; }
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

    public List<Court> MyCourts { get; set; } = new();
}
