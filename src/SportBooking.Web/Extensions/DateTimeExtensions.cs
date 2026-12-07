using System;
namespace SportBooking.Web.Extensions;

public static class DateTimeExtensions
{
    // "vừa xong", "5 phút trước", "2 giờ trước", "3 ngày trước"; từ 7 ngày trở lên hiện ngày dd/MM/yyyy.
    // Dùng DateTime.Now cho cùng quy ước với các cột thời gian khác trong project (CreatedAt, PaidAt...)
    public static string TimeAgo(this DateTime dt)
    {
        var span = DateTime.Now - dt;
        if (span.TotalMinutes < 1) return "vừa xong";       // gồm cả trường hợp dt hơi lệch về tương lai
        if (span.TotalHours < 1) return $"{(int)span.TotalMinutes} phút trước";
        if (span.TotalDays < 1) return $"{(int)span.TotalHours} giờ trước";
        if (span.TotalDays < 7) return $"{(int)span.TotalDays} ngày trước";
        return dt.ToString("dd/MM/yyyy");
    }
}
