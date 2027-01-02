using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SportBooking.Web.Data;
using SportBooking.Web.Models;
namespace SportBooking.Web.Services;

public interface IEventService
{
    Task<(bool Ok, string Message)> RegisterAsync(int eventId, string userId);
    Task<(bool Ok, string Message)> CancelRegistrationAsync(int eventId, string userId);
    /// <summary>Khách bấm "Tôi đã chuyển khoản" cho sự kiện có phí. fee là số tiền khách nhìn thấy trên trang QR.</summary>
    Task<(bool Ok, string Message)> ConfirmPaymentAsync(int eventId, string userId, decimal fee, string? transactionCode);
}

public class EventService : IEventService
{
    private readonly AppDbContext _db;
    private readonly ILogger<EventService> _log;
    public EventService(AppDbContext db, ILogger<EventService> log) { _db = db; _log = log; }

    // Mã thanh toán phí sự kiện. userId là GUID 36 ký tự nên mã vừa 50 ký tự khi EventId dưới 100.000
    public static string PaymentCode(int eventId, string userId)
    {
        var code = $"FSS-EVT-{eventId}-{userId}";
        return code.Length <= 50 ? code : code[..50];
    }

    // Mọi điều kiện đọc lại từ database, không tin dữ liệu từ form
    public async Task<(bool Ok, string Message)> RegisterAsync(int eventId, string userId)
    {
        try
        {
            // Serializable (giống đặt sân): hai người giành chỗ cuối cùng thì chỉ một người thành công
            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            var ev = await _db.Events.AsNoTracking().FirstOrDefaultAsync(e => e.Id == eventId);
            if (ev == null || ev.Status == EventStatus.Draft) return (false, "Không tìm thấy sự kiện.");
            if (ev.Status == EventStatus.Cancelled) return (false, "Sự kiện đã bị hủy.");
            var now = DateTime.Now;
            if (now > ev.RegistrationDeadline)
                return (false, $"Đã hết hạn đăng ký (hạn chót {ev.RegistrationDeadline:dd/MM/yyyy HH:mm}).");

            var reg = await _db.EventRegistrations.FirstOrDefaultAsync(r => r.EventId == eventId && r.UserId == userId);
            if (reg != null && reg.Status != RegistrationStatus.Cancelled) return (false, "Bạn đã đăng ký sự kiện này.");

            var taken = await _db.EventRegistrations.CountAsync(r => r.EventId == eventId && r.Status != RegistrationStatus.Cancelled);
            if (taken >= ev.MaxParticipants) return (false, "Sự kiện đã đầy.");

            // Miễn phí: xác nhận luôn. Có phí: giữ chỗ trước (để không ai chuyển tiền xong mới biết hết chỗ), xác nhận khi khách báo đã chuyển khoản
            var status = ev.EntryFee > 0 ? RegistrationStatus.Registered : RegistrationStatus.Confirmed;
            if (reg == null) _db.EventRegistrations.Add(new EventRegistration { EventId = eventId, UserId = userId, Status = status });
            else { reg.Status = status; reg.RegisteredAt = now; reg.PaymentCode = null; }

            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return (true, ev.EntryFee > 0 ? "Đã giữ chỗ cho bạn. Chuyển khoản theo mã QR để xác nhận." : "Đăng ký thành công.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return (false, "Bạn đã đăng ký sự kiện này.");   // chỉ mục duy nhất (EventId, UserId) chặn
        }
        catch (Exception ex) when (ex is DbUpdateException or SqlException
            or InvalidOperationException { InnerException: DbUpdateException or SqlException })
        {
            _log.LogWarning(ex, "Event registration failed due to DB contention");
            return (false, "Hệ thống đang bận, vui lòng thử lại.");
        }
    }

    public async Task<(bool Ok, string Message)> CancelRegistrationAsync(int eventId, string userId)
    {
        var reg = await _db.EventRegistrations.Include(r => r.Event)
            .FirstOrDefaultAsync(r => r.EventId == eventId && r.UserId == userId && r.Status != RegistrationStatus.Cancelled);
        if (reg == null) return (false, "Bạn chưa đăng ký sự kiện này.");
        if (DateTime.Now >= reg.Event!.StartTime) return (false, "Sự kiện đã bắt đầu, không thể hủy đăng ký.");
        reg.Status = RegistrationStatus.Cancelled;
        await _db.SaveChangesAsync();
        // Giữ lại PaymentCode để chủ sân đối chiếu khi trả lại phí
        return (true, reg.PaymentCode == null ? "Đã hủy đăng ký." : "Đã hủy đăng ký. Liên hệ chủ sân để nhận lại phí đã chuyển.");
    }

    // Một câu UPDATE có điều kiện: bấm hai lần hoặc mở hai tab thì chỉ một lần thành công (chỉ báo chủ sân một lần).
    // Không có webhook ngân hàng: xác nhận theo lời khách, giống phần thanh toán đặt sân
    // Khách nhập mã giao dịch từ ứng dụng ngân hàng: kiểm tra định dạng và việc mã chưa từng dùng rồi tự xác nhận, không qua chủ sân.
    // PaymentCode lưu mã giao dịch này. Nội dung chuyển khoản (FSS-EVT-...) suy ra được từ PaymentCode(eventId, userId) nên không cần lưu.
    public async Task<(bool Ok, string Message)> ConfirmPaymentAsync(int eventId, string userId, decimal fee, string? transactionCode)
    {
        var (code, codeError) = TransactionCodes.Check(transactionCode);
        if (codeError != null) return (false, codeError);

        var now = DateTime.Now;
        int n;
        try
        {
            // Serializable: hai người cùng nhập một mã giao dịch thì chỉ một người được nhận mã đó
            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            n = await _db.EventRegistrations
                .Where(r => r.EventId == eventId && r.UserId == userId && r.Status == RegistrationStatus.Registered
                    && r.Event!.Status == EventStatus.Published && r.Event.EndTime > now && r.Event.EntryFee > 0 && r.Event.EntryFee == fee
                    && !_db.EventRegistrations.Any(o => o.PaymentCode == code)
                    && !_db.Payments.Any(p => p.TransactionCode == code))
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, RegistrationStatus.Confirmed).SetProperty(r => r.PaymentCode, code));
            await tx.CommitAsync();
        }
        catch (Exception ex) when (ex is DbUpdateException or Microsoft.Data.SqlClient.SqlException)
        {
            _log.LogWarning(ex, "Xác nhận phí sự kiện {Event} bị trùng thao tác", eventId);
            return (false, "Hệ thống đang bận, bạn bấm xác nhận lại giúp nhé.");
        }
        if (n == 1) return (true, "Thanh toán thành công! Đăng ký của bạn đã được xác nhận, hẹn gặp bạn ở sự kiện.");

        var reg = await _db.EventRegistrations.AsNoTracking().Include(r => r.Event).FirstOrDefaultAsync(r => r.EventId == eventId && r.UserId == userId);
        if (reg == null || reg.Status == RegistrationStatus.Cancelled) return (false, "Bạn chưa đăng ký sự kiện này.");
        if (reg.Status == RegistrationStatus.Confirmed) return (false, "Đăng ký này đã được xác nhận rồi.");
        if (reg.Event!.Status != EventStatus.Published || reg.Event.EndTime <= now) return (false, "Sự kiện đã hủy hoặc đã kết thúc.");
        if (await _db.EventRegistrations.AnyAsync(o => o.PaymentCode == code) || await _db.Payments.AnyAsync(p => p.TransactionCode == code))
            return (false, TransactionCodes.UsedError);
        return (false, "Chủ sân vừa đổi phí tham gia. Vui lòng xem lại số tiền trước khi xác nhận.");
    }
}
