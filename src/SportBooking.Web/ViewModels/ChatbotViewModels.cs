using SportBooking.Web.Models;
namespace SportBooking.Web.ViewModels;

// Một liên kết trong tin nhắn của bot. Path dạng "~/Courts?sport=Football" và được đổi bằng Url.Content khi hiển thị
public record ChatLink(string Text, string Path);

// Một dòng trong bảng giá
public record PriceRow(string Sport, string Range, string Path);

public record QuickOption(string Label, string Value);

// Một nhóm nút chọn nhanh. Kind = "chip": gợi ý khi chưa chat (gửi như tin nhắn); Kind = "quiz": một bước của trắc nghiệm onboarding
public class QuickReplyGroup
{
    public string Kind { get; set; } = "chip";
    public int Step { get; set; }                       // chỉ dùng cho quiz (1 đến 4)
    public string? Title { get; set; }
    public List<QuickOption> Options { get; set; } = new();
}

// Nội dung một tin nhắn của bot. Mọi chuỗi đều được Razor tự mã hóa HTML khi hiển thị nên an toàn
public class ChatReply
{
    public List<string> Lines { get; set; } = new();
    public bool Danger { get; set; }                    // dòng đầu in đậm đỏ (cảnh báo y tế)
    public List<ChatLink> Links { get; set; } = new();
    public List<PriceRow> Prices { get; set; } = new();
    public QuickReplyGroup? Group { get; set; }
    public int? SosBookingId { get; set; }              // có giá trị thì hiện nút SOS
    public string Intent { get; set; } = "general";
}

// ----- Kết quả của recommendation engine -----
public record BookingHistory(SportType Sport, int PlayCount);
public record SportPick(SportType Sport, string Label, string Reason);
public record Recommendation(List<SportPick> Picks, List<string> Notes);
