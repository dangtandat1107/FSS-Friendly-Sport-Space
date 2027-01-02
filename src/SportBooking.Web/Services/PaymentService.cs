using System.Data;
using Microsoft.EntityFrameworkCore;
using SportBooking.Web.Data;
using SportBooking.Web.Models;
namespace SportBooking.Web.Services;

// Stats: chuỗi tập luyện sau khi tự xác nhận (null nếu chưa tính). AlreadyPaid: giao dịch đã xác nhận từ trước, không báo lại.
// InvalidCode: lỗi do mã giao dịch, khách sửa mã rồi gửi lại được. TransferContent: nội dung chuyển khoản đã in trên mã QR.
public record PaymentResult(bool Success, string? Error = null, Payment? Payment = null, UserStats? Stats = null,
    bool AlreadyPaid = false, bool InvalidCode = false, string? TransferContent = null);

public interface IPaymentService
{
    /// <summary>Khách chọn phương thức: tạo giao dịch chờ thanh toán (hoặc trả về giao dịch đang chờ xác nhận).</summary>
    Task<PaymentResult> StartAsync(string customerId, int bookingId, PaymentMethod method);

    /// <summary>Khách nhập mã giao dịch từ ứng dụng ngân hàng: hệ thống kiểm tra mã rồi tự xác nhận ngay, không qua chủ sân
    /// (giao dịch Paid và lưu mã, lịch Confirmed, cập nhật chuỗi, đơn nước sang "Chờ chuẩn bị").</summary>
    Task<PaymentResult> ConfirmByCodeAsync(string customerId, int paymentId, string? transactionCode);

    /// <summary>Tiến trình nền gọi: các lịch quá 15 phút giữ chỗ mà chưa thanh toán thì chuyển "Hết hạn thanh toán". Trả về các lịch vừa hết hạn.</summary>
    Task<List<Booking>> ExpireOverdueAsync(int take = 50);
}

public class PaymentService : IPaymentService
{
    private readonly AppDbContext _db;
    private readonly ILogger<PaymentService> _log;
    private readonly IStreakService _streaks;
    private readonly IDrinkOrderService _drinks;
    public PaymentService(AppDbContext db, ILogger<PaymentService> log, IStreakService streaks, IDrinkOrderService drinks)
    { _db = db; _log = log; _streaks = streaks; _drinks = drinks; }

    public async Task<PaymentResult> StartAsync(string customerId, int bookingId, PaymentMethod method)
    {
        var booking = await _db.Bookings.Include(b => b.Payments)
            .FirstOrDefaultAsync(b => b.Id == bookingId && b.CustomerId == customerId);
        if (booking == null) return new(false, "Không tìm thấy lịch đặt.");
        if (booking.Status != BookingStatus.Pending) return new(false, "Lịch này không ở trạng thái chờ thanh toán.");
        if (booking.Payments.Any(p => p.Status == PaymentStatus.Paid))
            return new(false, "Lịch này đã được thanh toán.");

        // Dữ liệu cũ đã báo chuyển khoản thì quay lại màn hình nhập mã giao dịch, không tạo giao dịch mới
        var awaiting = booking.Payments.FirstOrDefault(p => p.Status == PaymentStatus.AwaitingConfirmation);
        if (awaiting != null) return new(true, null, awaiting);

        if (booking.IsExpired)
        {
            await ExpireAsync(booking);
            return new(false, "Đã quá 15 phút giữ chỗ nên lịch đã hết hạn.");
        }

        // Mỗi lần chọn lại phương thức thì giao dịch cũ chưa trả bị hủy
        foreach (var old in booking.Payments.Where(p => p.Status == PaymentStatus.Pending))
            old.Status = PaymentStatus.Cancelled;

        var payment = new Payment
        {
            BookingId = booking.Id,
            Amount = booking.GrandTotal,   // tiền sân + tiền nước; mã VietQR dựng theo số này
            Method = method,
            Status = PaymentStatus.Pending,
            TransactionCode = $"FSS{booking.Id}{Random.Shared.Next(1000, 9999)}",
            CreatedAt = DateTime.Now
        };
        _db.Payments.Add(payment);
        await _db.SaveChangesAsync();

        _log.LogInformation("Payment {Code} started for booking {Id} via {Method}", payment.TransactionCode, booking.Id, method);
        return new(true, null, payment);
    }

    public async Task<PaymentResult> ConfirmByCodeAsync(string customerId, int paymentId, string? transactionCode)
    {
        var (code, codeError) = TransactionCodes.Check(transactionCode);
        if (codeError != null) return new(false, codeError, InvalidCode: true);

        // Include Items để controller đọc được quà tặng (BookingItem.IsFreeGift) đã tạo lúc đặt sân
        var payment = await _db.Payments.Include(p => p.Booking).ThenInclude(b => b!.Items)
            .FirstOrDefaultAsync(p => p.Id == paymentId && p.Booking!.CustomerId == customerId);   // chỉ giao dịch của chính khách này
        if (payment == null) return new(false, "Không tìm thấy giao dịch.");
        if (payment.Status == PaymentStatus.Paid) return new(true, null, payment, AlreadyPaid: true);   // bấm lặp lại hoặc mở 2 tab: không xác nhận lần 2

        var legacy = payment.Status == PaymentStatus.AwaitingConfirmation;   // dữ liệu cũ: khách đã báo chuyển khoản, trước đây chờ chủ sân
        if (payment.Status != PaymentStatus.Pending && !legacy) return new(false, "Giao dịch này đã được xử lý.");

        var booking = payment.Booking!;
        if (booking.Status != BookingStatus.Pending) return new(false, "Lịch đặt này không còn chờ thanh toán.");
        if (booking.IsExpired)
        {
            if (!legacy)
            {
                await ExpireAsync(booking);
                return new(false, "Đã quá 15 phút giữ chỗ nên lịch đã hết hạn. Nếu bạn đã chuyển tiền, hãy liên hệ chủ sân để được hoàn lại.");
            }
            // Giao dịch cũ đã quá hạn giữ chỗ: chỉ xác nhận được nếu khung giờ đó chưa có người khác đặt
            if (await SlotTakenAsync(booking))
                return new(false, "Khung giờ này đã có người khác đặt sau khi hết hạn giữ chỗ. Hãy liên hệ chủ sân để được hoàn tiền.");
        }

        var content = payment.TransactionCode;   // nội dung chuyển khoản đã in trên mã QR, giữ lại để ghi log và báo cho chủ sân
        var now = DateTime.Now;
        int claimed;
        try
        {
            // Serializable: hai khách cùng nhập một mã giao dịch thì chỉ một người được nhận mã đó.
            // Giao dịch và lịch đổi trạng thái trong cùng một transaction, mỗi câu UPDATE có điều kiện nên bấm 2 lần cũng chỉ xác nhận 1 lần.
            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            claimed = await _db.Payments
                .Where(p => p.Id == paymentId
                    && (p.Status == PaymentStatus.Pending || p.Status == PaymentStatus.AwaitingConfirmation)
                    && !_db.Payments.Any(o => o.Id != paymentId && o.TransactionCode == code)
                    && !_db.EventRegistrations.Any(r => r.PaymentCode == code))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Status, PaymentStatus.Paid)
                    .SetProperty(p => p.PaidAt, now)
                    .SetProperty(p => p.TransactionCode, code));
            if (claimed == 1)
            {
                var held = await _db.Bookings.Where(b => b.Id == booking.Id && b.Status == BookingStatus.Pending)
                    .ExecuteUpdateAsync(s => s.SetProperty(b => b.Status, BookingStatus.Confirmed));
                if (held != 1)
                {
                    await tx.RollbackAsync();   // lịch vừa hết hạn hoặc vừa bị hủy: trả giao dịch về như cũ
                    return new(false, "Lịch đặt này không còn chờ thanh toán.");
                }
            }
            await tx.CommitAsync();
        }
        catch (Exception ex) when (ex is DbUpdateException or Microsoft.Data.SqlClient.SqlException)
        {
            _log.LogWarning(ex, "Xác nhận giao dịch {Id} bị trùng thao tác, khách cần bấm lại", paymentId);
            return new(false, "Hệ thống đang bận, bạn bấm xác nhận lại giúp nhé.", InvalidCode: true);
        }

        if (claimed != 1)
        {
            var current = await _db.Payments.AsNoTracking().Where(p => p.Id == paymentId).Select(p => p.Status).FirstAsync();
            if (current == PaymentStatus.Paid)
            {
                await _db.Entry(payment).ReloadAsync();
                await _db.Entry(booking).ReloadAsync();
                return new(true, null, payment, AlreadyPaid: true);
            }
            return current is PaymentStatus.Pending or PaymentStatus.AwaitingConfirmation
                ? new(false, TransactionCodes.UsedError, InvalidCode: true)
                : new(false, "Giao dịch này đã được xử lý.");
        }

        // Đồng bộ 2 đối tượng đang theo dõi với database rồi mới chạy các bước sau xác nhận
        await _db.Entry(payment).ReloadAsync();
        await _db.Entry(booking).ReloadAsync();

        // Lỗi ở 2 bước dưới chỉ ghi log, không làm hỏng việc xác nhận. Khuyến mãi/quà tặng đã được tính và lưu
        // ở BookingService.CreateAsync lúc đặt sân nên ở đây không tính lại (tránh tặng trùng).
        var stats = await _streaks.UpdateStreakAsync(booking.CustomerId, booking.StartTime);   // null nếu lịch cho ngày chưa tới
        await _drinks.OnConfirmedAsync(booking);                                               // trừ kho thật, nhân viên sân thấy đơn nước

        _log.LogInformation("Giao dịch {Content} của lịch {Id} tự xác nhận bằng mã giao dịch {Code}", content, booking.Id, code);
        return new(true, null, payment, stats, TransferContent: content);
    }

    public async Task<List<Booking>> ExpireOverdueAsync(int take = 50)
    {
        var now = DateTime.Now;
        // Lịch còn giao dịch cũ đang chờ xác nhận thì để yên cho khách tự nhập mã, không tự hủy
        var due = await _db.Bookings.Include(b => b.Court)
            .Where(b => b.Status == BookingStatus.Pending && b.ExpiresAt != null && b.ExpiresAt <= now
                && !b.Payments.Any(p => p.Status == PaymentStatus.AwaitingConfirmation || p.Status == PaymentStatus.Paid))
            .OrderBy(b => b.ExpiresAt).Take(take).ToListAsync();

        var done = new List<Booking>();
        foreach (var b in due)
            if (await ExpireAsync(b)) done.Add(b);
        return done;
    }

    // Khung giờ của lịch này đã có lịch khác giữ hay chưa (cùng điều kiện với lúc đặt sân)
    private Task<bool> SlotTakenAsync(Booking booking)
    {
        var now = DateTime.Now;
        return _db.Bookings.AnyAsync(b =>
            b.Id != booking.Id && b.CourtId == booking.CourtId &&
            b.StartTime < booking.EndTime && b.EndTime > booking.StartTime &&
            (b.Status == BookingStatus.Confirmed ||
             (b.Status == BookingStatus.Pending && (b.ExpiresAt == null || b.ExpiresAt > now))));
    }

    // Quá hạn giữ chỗ: lịch thành "Hết hạn thanh toán" (khung giờ trống lại), giao dịch đang chờ thì hủy.
    // UPDATE có điều kiện nên tiến trình nền và thao tác của khách không xử lý trùng một lịch. Trả về false nếu lịch đã được xử lý ở nơi khác.
    private async Task<bool> ExpireAsync(Booking booking)
    {
        var now = DateTime.Now;
        var n = await _db.Bookings
            .Where(b => b.Id == booking.Id && b.Status == BookingStatus.Pending && b.ExpiresAt != null && b.ExpiresAt <= now)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.Status, BookingStatus.Expired));
        if (n != 1) return false;

        await _db.Payments.Where(p => p.BookingId == booking.Id && p.Status == PaymentStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PaymentStatus.Cancelled));
        await _db.Entry(booking).ReloadAsync();
        await _drinks.OnCancelledAsync(booking);   // đơn nước đang giữ hàng thì chuyển sang đã hủy
        _log.LogInformation("Booking {Id} hết hạn thanh toán, khung giờ đã trống lại", booking.Id);
        return true;
    }
}
