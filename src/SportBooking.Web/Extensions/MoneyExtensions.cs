using System.Globalization;
namespace SportBooking.Web.Extensions;

public static class MoneyExtensions
{
    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

    // 80000 -> "80.000". Chỉ dùng khi hiển thị, không đổi culture của ứng dụng nên không ảnh hưởng việc đọc dữ liệu từ form
    public static string ToVnd(this decimal amount) => amount.ToString("N0", Vi);
}
