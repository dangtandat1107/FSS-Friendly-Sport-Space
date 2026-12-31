using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportBooking.Web.Data;
using SportBooking.Web.Models;
using SportBooking.Web.Services;
using SportBooking.Web.ViewModels;
namespace SportBooking.Web.Controllers;

// Trợ lý AI tư vấn chọn môn (rule-based expert system). Không gọi API bên ngoài.
// Không đặt [Authorize] ở cấp lớp để khách chưa đăng nhập vẫn chat được; từng action cần đăng nhập tự khai báo.
public class ChatbotController : Controller
{
    private readonly AppDbContext _db;
    private readonly IChatbotService _chat;
    private readonly IIncidentService _incidents;

    public ChatbotController(AppDbContext db, IChatbotService chat, IIncidentService incidents)
    { _db = db; _chat = chat; _incidents = incidents; }

    private string? UserId => User.FindFirstValue(ClaimTypes.NameIdentifier);   // null nếu là khách

    // Lời chào + 5 chip gợi ý, hiện khi panel mở lần đầu và chưa có tin nhắn
    [AllowAnonymous, HttpGet]
    public IActionResult Widget()
    {
        var r = new ChatReply { Intent = "welcome", Group = _chat.SuggestionChips() };
        r.Lines.Add("Xin chào! Mình là trợ lý FSS. Bạn muốn mình giúp gì?");
        return PartialView("_ChatBotMessage", r);
    }

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Send(string? message)
    {
        if (string.IsNullOrWhiteSpace(message)) return BadRequest();
        return PartialView("_ChatBotMessage", await _chat.ReplyAsync(UserId, message));
    }

    // step: 1 đến số câu của trắc nghiệm (câu 1-2 là chiều cao, cân nặng và được bỏ qua bằng answer = -1), answer: giá trị của nút đã chọn. Đáp án được kiểm tra lại ở server, không tin dữ liệu client
    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Onboard(int step, int answer)
    {
        var reply = await _chat.OnboardAsync(UserId!, step, answer);
        if (reply == null) return BadRequest();
        return PartialView("_ChatBotMessage", reply);
    }

    // Khách tự đánh giá mức độ sau buổi chơi (nền tảng feedback loop). Chỉ cho lịch của chính mình, đã xác nhận và đã kết thúc
    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Feedback(int bookingId, WorkoutLevel level, string? note)
    {
        if (!Enum.IsDefined(level)) return BadRequest();
        note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (note != null && note.Length > 300) return BadRequest(new { ok = false, message = "Ghi chú tối đa 300 ký tự." });

        var uid = UserId!;
        var booking = await _db.Bookings.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == bookingId && b.CustomerId == uid && b.Status == BookingStatus.Confirmed);
        if (booking == null) return NotFound(new { ok = false, message = "Không tìm thấy lịch đặt." });
        if (booking.EndTime > DateTime.Now) return BadRequest(new { ok = false, message = "Buổi chơi chưa kết thúc nên chưa đánh giá được." });
        if (await _db.WorkoutFeedback.AnyAsync(f => f.BookingId == bookingId))
            return Conflict(new { ok = false, message = "Bạn đã đánh giá mức độ cho buổi này rồi." });

        _db.WorkoutFeedback.Add(new WorkoutFeedback { BookingId = bookingId, UserId = uid, Level = level, Note = note });
        try { await _db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Conflict(new { ok = false, message = "Bạn đã đánh giá mức độ cho buổi này rồi." }); }   // chỉ mục duy nhất BookingId chặn bấm hai lần cùng lúc
        // Chọn "Đau mỏi / chấn thương": gợi ý báo sự cố y tế (nút gọi ReportInjury), chỉ khi còn trong thời hạn báo sự cố
        var offerIncident = level == WorkoutLevel.Injured && DateTime.Now <= booking.EndTime.AddHours(IncidentPolicy.FeedbackWindowHours);
        return Json(new { ok = true, message = "Cảm ơn bạn, gợi ý lần sau sẽ phù hợp hơn.", offerIncident });
    }

    // Nút "Báo sự cố y tế" sau khi khách chọn "Đau mỏi / chấn thương". Dùng lại IncidentService nên các kiểm tra
    // (chủ lịch, thời hạn báo, chống trùng) vẫn do service đảm nhiệm. Chỉ nhận khi khách đã phản hồi Injured cho đúng lịch này
    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReportInjury(int bookingId)
    {
        var uid = UserId!;
        if (!await _db.WorkoutFeedback.AnyAsync(f => f.BookingId == bookingId && f.UserId == uid && f.Level == WorkoutLevel.Injured))
            return BadRequest(new { ok = false, message = "Bạn chưa báo đau mỏi cho lịch này." });

        var res = await _incidents.CreateIncidentAsync(uid, new CreateIncidentRequest(
            bookingId, IncidentCategory.Medical, ComplaintReason.LateSymptoms,
            "Phản hồi từ trợ lý FSS: người chơi báo đau mỏi hoặc chấn thương sau buổi chơi."));
        if (!res.Ok) return BadRequest(new { ok = false, message = res.Error });
        return Json(new { ok = true, message = $"Đã gửi báo cáo {res.Incident!.Code}. Chủ sân sẽ xem xét và liên hệ bạn.",
                          url = Url.Action("Details", "Incidents", new { id = res.Incident.Id }) });
    }

    // Trang nào cũng có thể gọi (JS kiểm tra sessionStorage trước nên chỉ gọi một lần mỗi phiên). Khách không thấy nudge
    [Authorize(Roles = "Customer"), HttpGet]
    public async Task<IActionResult> Nudge()
    {
        var show = await _chat.ShouldNudgeAsync(UserId!);
        return Json(new { show, text = ChatbotPolicy.NudgeText });
    }

    // Bấm vào lời nhắc: gợi ý ngay môn để quay lại dựa trên môn khách chơi nhiều nhất
    [Authorize(Roles = "Customer"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Comeback() => PartialView("_ChatBotMessage", await _chat.ComebackAsync(UserId!));

    // Nút "Báo SOS khẩn cấp": nối trợ lý với tính năng sự cố có sẵn. IncidentService tự kiểm tra quyền sở hữu lịch,
    // tự xác định luồng SOS theo giờ hiện tại và chống lạm dụng, nên controller không tự tạo Incident.
    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Sos(int bookingId)
    {
        var uid = UserId!;
        var r = new ChatReply { Intent = "sos" };

        // Chỉ nhận SOS cho lịch của chính mình và đang trong giờ chơi (nút đã ẩn nếu không có, đây là kiểm tra lại ở server)
        if (await _chat.FindPlayingBookingIdAsync(uid) != bookingId)
        {
            r.Danger = true;
            r.Lines.Add("Hiện không có lịch nào đang trong giờ chơi nên chưa gửi được SOS. Nếu khẩn cấp, hãy gọi 115 hoặc báo ngay nhân viên sân.");
            r.Links.Add(new ChatLink("Gọi 115", "tel:115"));
        }
        else
        {
            var res = await _incidents.CreateIncidentAsync(uid, new CreateIncidentRequest(
                bookingId, IncidentCategory.Medical, null, "SOS từ trợ lý FSS: người chơi báo có dấu hiệu y tế khẩn cấp trong giờ chơi."));
            if (!res.Ok)
            {
                r.Danger = true;
                r.Lines.Add(res.Error ?? "Chưa gửi được SOS. Vui lòng báo trực tiếp nhân viên sân hoặc gọi 115.");
                r.Links.Add(new ChatLink("Gọi 115", "tel:115"));
            }
            else
            {
                r.Lines.Add($"🚨 Đã gửi SOS {res.Incident!.Code}. Nhân viên sân đang được thông báo. Nếu nguy hiểm đến tính mạng, hãy gọi 115 ngay.");
                r.Links.Add(new ChatLink("Xem báo cáo →", $"~/Incidents/Details/{res.Incident.Id}"));
            }
        }
        await _chat.LogBotAsync(uid, r, "Báo SOS khẩn cấp");
        return PartialView("_ChatBotMessage", r);
    }
}
