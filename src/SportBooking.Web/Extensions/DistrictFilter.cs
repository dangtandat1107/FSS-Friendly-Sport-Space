using System.Text;
namespace SportBooking.Web.Extensions;

public static class DistrictFilter
{
    // Khớp từ đầu chuỗi, không phân biệt hoa thường. Từ khóa kết thúc bằng số thì ký tự kế tiếp không được là số:
    // "Quận 1" không khớp "Quận 10". Chuẩn hóa Unicode vì một số bộ gõ gửi tiếng Việt dạng tổ hợp.
    public static bool Matches(string district, string query)
    {
        var d = district.Trim().Normalize(NormalizationForm.FormC);
        var q = query.Trim().Normalize(NormalizationForm.FormC);
        if (!d.StartsWith(q, StringComparison.OrdinalIgnoreCase)) return false;
        return q.Length == 0 || d.Length == q.Length || !(char.IsDigit(q[^1]) && char.IsDigit(d[q.Length]));
    }
}
