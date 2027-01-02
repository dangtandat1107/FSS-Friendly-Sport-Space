using System.Text.RegularExpressions;
namespace SportBooking.Web.Services;

// Kiểm tra mã giao dịch khách chép từ ứng dụng ngân hàng. Dùng chung cho thanh toán đặt sân và phí sự kiện.
// Giới hạn có chủ đích của đồ án: chưa nối API ngân hàng nên hệ thống chỉ kiểm tra được ĐỊNH DẠNG và việc mã CHƯA TỪNG DÙNG,
// không kiểm tra được tiền đã về tài khoản hay chưa.
public static partial class TransactionCodes
{
    public const int MinLength = 6;
    public const int MaxLength = 50;   // bằng độ dài cột Payments.TransactionCode và EventRegistrations.PaymentCode

    public const string FormatError = "Mã giao dịch không hợp lệ. Mã dài 6 đến 50 ký tự, gồm chữ không dấu và số, có ít nhất một chữ số.";
    public const string UsedError = "Mã giao dịch này đã được dùng cho một lần thanh toán khác. Hãy xem lại mã trong ứng dụng ngân hàng.";

    [GeneratedRegex(@"^[A-Z0-9][A-Z0-9._/-]*$")]
    private static partial Regex Allowed();

    /// <summary>Chuẩn hóa (bỏ khoảng trắng, viết hoa) rồi kiểm tra định dạng. Trả về mã đã chuẩn hóa, hoặc lỗi để hiện cho khách.</summary>
    public static (string Code, string? Error) Check(string? raw)
    {
        var code = string.Concat((raw ?? "").Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();
        if (code.Length < MinLength || code.Length > MaxLength) return (code, FormatError);
        if (!Allowed().IsMatch(code) || !code.Any(char.IsAsciiDigit)) return (code, FormatError);
        return (code, null);
    }
}
