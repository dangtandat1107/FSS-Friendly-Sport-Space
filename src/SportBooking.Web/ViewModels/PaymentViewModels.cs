using SportBooking.Web.Models;
namespace SportBooking.Web.ViewModels;

public enum QrKind { Dynamic, Static, Placeholder }

public class PayVm
{
    public Booking Booking { get; set; } = null!;
    public bool MomoAvailable { get; set; }
}

public class GatewayVm
{
    public Payment Payment { get; set; } = null!;   // chỉ có khi thanh toán đặt sân; phí sự kiện không tạo Payment
    public bool IsMomo { get; set; }
    public string BankName { get; set; } = "";
    public string AccountNo { get; set; } = "";
    public string AccountName { get; set; } = "";
    public bool IsDemo { get; set; }
    public QrKind QrKind { get; set; } = QrKind.Placeholder;
    public string? QrDataUri { get; set; }     // VietQR động (có sẵn số tiền, nội dung)
    public string? QrImagePath { get; set; }   // ảnh QR tĩnh dự phòng
    public string? EnteredCode { get; set; }   // mã giao dịch khách vừa nhập (hiện lại khi báo lỗi)
    public string? CodeError { get; set; }
}

// Ô nhập mã giao dịch, dùng chung cho thanh toán đặt sân và phí sự kiện
public class TransactionCodeFormVm
{
    public string Action { get; set; } = "";
    public Dictionary<string, string> Hidden { get; set; } = new();   // các trường ẩn gửi kèm (paymentId, fee...)
    public string? Value { get; set; }
    public string? Error { get; set; }
    public bool LockOnExpire { get; set; }   // khóa ô nhập khi đồng hồ giữ chỗ về 0
}

public class PaymentSuccessVm
{
    public Booking Booking { get; set; } = null!;
    public Payment Payment { get; set; } = null!;
    public int? Streak { get; set; }   // chuỗi tập luyện sau lần thanh toán này (null nếu chưa tính)
}
