using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SportBooking.Web.Data;
using SportBooking.Web.Extensions;
using SportBooking.Web.Models;
using SportBooking.Web.Services;
using SportBooking.Web.ViewModels;
namespace SportBooking.Web.Controllers;

[Authorize]
public class PaymentsController : Controller
{
    private readonly AppDbContext _db;
    private readonly IPaymentService _svc;
    private readonly IGatewayVmFactory _gateway;
    private readonly PaymentOptions _opt;
    private readonly INotificationService _notifications;
    private readonly IAppEmailSender _email;
    private readonly EmailOptions _mail;
    private readonly ILogger<PaymentsController> _log;

    public PaymentsController(AppDbContext db, IPaymentService svc, IGatewayVmFactory gateway,
        IOptions<PaymentOptions> opt, INotificationService notifications,
        IAppEmailSender email, IOptions<EmailOptions> mail, ILogger<PaymentsController> log)
    { _db = db; _svc = svc; _gateway = gateway; _opt = opt.Value; _notifications = notifications; _email = email; _mail = mail.Value; _log = log; }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // ---------- Khách hàng ----------

    // Bước 1: xem lại lịch đặt và chọn phương thức thanh toán
    [Authorize(Roles = "Customer")]
    public async Task<IActionResult> Pay(int bookingId)
    {
        var b = await _db.Bookings.AsNoTracking().Include(x => x.Court).Include(x => x.Payments).Include(x => x.Items)   // Items: đơn nước hiện trong bảng chi tiết
            .FirstOrDefaultAsync(x => x.Id == bookingId && x.CustomerId == UserId);
        if (b == null) return NotFound();

        var awaiting = b.Payments.FirstOrDefault(p => p.Status == PaymentStatus.AwaitingConfirmation);
        if (awaiting != null) return RedirectToAction(nameof(Gateway), new { id = awaiting.Id });

        if (b.Status != BookingStatus.Pending || b.IsExpired)
        {
            TempData["Err"] = b.Status == BookingStatus.Expired || b.IsExpired ? "Đã quá 15 phút giữ chỗ nên lịch này đã hết hạn." : "Lịch này không còn chờ thanh toán.";
            return RedirectToAction("My", "Bookings");
        }
        return View(new PayVm { Booking = b, MomoAvailable = !string.IsNullOrWhiteSpace(_opt.Momo.AccountNumber) });
    }

    [Authorize(Roles = "Customer"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(int bookingId, PaymentMethod method)
    {
        if (method == PaymentMethod.Momo && string.IsNullOrWhiteSpace(_opt.Momo.AccountNumber))
            method = PaymentMethod.BankTransfer;   // MoMo chưa cấu hình thì dùng chuyển khoản

        var r = await _svc.StartAsync(UserId, bookingId, method);
        if (!r.Success) { TempData["Err"] = r.Error; return RedirectToAction("My", "Bookings"); }
        return RedirectToAction(nameof(Gateway), new { id = r.Payment!.Id });
    }

    // Bước 2: hiện mã QR, đồng hồ đếm ngược 15 phút và ô nhập mã giao dịch
    [Authorize(Roles = "Customer")]
    public async Task<IActionResult> Gateway(int id)
    {
        var p = await _db.Payments.AsNoTracking()
            .Include(x => x.Booking).ThenInclude(b => b!.Court)
            .FirstOrDefaultAsync(x => x.Id == id && x.Booking!.CustomerId == UserId);
        if (p == null) return NotFound();
        if (p.Status == PaymentStatus.Paid && p.Booking!.Status == BookingStatus.Confirmed)
            return RedirectToAction(nameof(Success), new { id = p.BookingId });   // đã xác nhận ở tab khác
        if (p.Booking!.Status == BookingStatus.Expired)
        {
            TempData["Err"] = "Đã quá 15 phút giữ chỗ nên lịch này đã hết hạn.";
            return RedirectToAction("My", "Bookings");
        }
        if (p.Status != PaymentStatus.Pending && p.Status != PaymentStatus.AwaitingConfirmation)
        {
            TempData["Err"] = "Giao dịch này đã được xử lý.";
            return RedirectToAction("My", "Bookings");
        }
        // Giao dịch cũ (AwaitingConfirmation) vẫn mở được sau hạn giữ chỗ để khách nhập mã; giao dịch thường thì không
        if (p.Booking!.Status != BookingStatus.Pending || (p.Booking.IsExpired && p.Status == PaymentStatus.Pending))
        {
            TempData["Err"] = "Đã quá 15 phút giữ chỗ nên lịch này đã hết hạn.";
            return RedirectToAction("My", "Bookings");
        }

        var vm = BuildGatewayVm(p);
        vm.EnteredCode = TempData["TxnCode"] as string;     // giữ lại mã khách vừa nhập khi báo lỗi
        vm.CodeError = TempData["TxnErr"] as string;
        return View(vm);
    }

    // Bước 3: khách nhập mã giao dịch từ ứng dụng ngân hàng, hệ thống kiểm tra mã rồi tự xác nhận ngay. Chủ sân không phải làm gì.
    // Giới hạn có chủ đích của đồ án: chưa nối API ngân hàng nên chỉ kiểm tra định dạng mã và việc mã chưa từng dùng.
    [Authorize(Roles = "Customer"), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmPayment(int paymentId, string? transactionCode)
    {
        var r = await _svc.ConfirmByCodeAsync(UserId, paymentId, transactionCode);
        if (!r.Success)
        {
            if (r.InvalidCode)
            {
                // Sai mã thì ở lại trang QR để khách sửa, không mất lượt giữ chỗ
                TempData["TxnErr"] = r.Error;
                TempData["TxnCode"] = transactionCode?.Trim() is { Length: > 0 and <= 60 } typed ? typed : null;
                return RedirectToAction(nameof(Gateway), new { id = paymentId });
            }
            TempData["Err"] = r.Error;
            return RedirectToAction("My", "Bookings");
        }

        var payment = r.Payment!;
        var booking = payment.Booking!;
        if (r.AlreadyPaid) return RedirectToAction(nameof(Success), new { id = booking.Id });   // đã xác nhận từ trước: không báo lại

        var when = $"{booking.StartTime:HH:mm}–{booking.EndTime:HH:mm} ngày {booking.StartTime:dd/MM/yyyy}";
        await _notifications.CreateManyAsync(_db.Courts.Where(c => c.Id == booking.CourtId).Select(c => new NotificationTarget { UserId = booking.CustomerId, Name = c.Name }), NotificationType.PaymentConfirmed, "Thanh toán thành công!", court => $"Lịch {when} tại {court} đã được xác nhận. Mã {booking.Code}, số tiền {payment.Amount.ToVnd()} đ, mã giao dịch {payment.TransactionCode}.", $"/Bookings/Detail/{booking.Id}");
        await _notifications.CreateManyAsync(_db.Courts.Where(c => c.Id == booking.CourtId).Select(c => new NotificationTarget { UserId = c.OwnerId, Name = c.Name }), NotificationType.PaymentConfirmed, "Khách đã thanh toán", court => $"{court}: khách đã thanh toán {payment.Amount.ToVnd()} đ cho lịch {when} (mã {booking.Code}). Mã giao dịch {payment.TransactionCode}, nội dung chuyển khoản {r.TransferContent}. Hệ thống đã tự xác nhận, bạn không cần thao tác.", "/Bookings/Manage?status=confirmed");
        await SendReceiptEmailAsync(booking, payment);

        if (r.Stats is { CurrentStreak: > 0 } stats) TempData["PaidStreak"] = stats.CurrentStreak;   // trang thành công hiện chuỗi tập luyện
        return RedirectToAction(nameof(Success), new { id = booking.Id });
    }

    // Bước 4: trang ăn mừng sau khi hệ thống tự xác nhận. Đường dẫn: /Payments/Success/{mã lịch}
    [Authorize(Roles = "Customer")]
    public async Task<IActionResult> Success(int id)
    {
        var b = await _db.Bookings.AsNoTracking().Include(x => x.Court).Include(x => x.Payments).Include(x => x.Items)
            .FirstOrDefaultAsync(x => x.Id == id && x.CustomerId == UserId);
        if (b == null) return NotFound();
        var paid = b.Payments.FirstOrDefault(p => p.Status == PaymentStatus.Paid);
        if (b.Status != BookingStatus.Confirmed || paid == null) return RedirectToAction("Detail", "Bookings", new { id });
        return View(new PaymentSuccessVm { Booking = b, Payment = paid, Streak = TempData["PaidStreak"] as int? });
    }

    // Email xác nhận cho khách. Chỉ gửi khi đã cấu hình SMTP; gửi ở nền và lỗi chỉ ghi log để không làm chậm hay làm hỏng việc xác nhận.
    private async Task SendReceiptEmailAsync(Booking booking, Payment payment)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_mail.User) || string.IsNullOrWhiteSpace(_mail.Password)) return;
            var to = await _db.Users.AsNoTracking().Where(u => u.Id == booking.CustomerId).Select(u => new { u.Email, u.FullName }).FirstOrDefaultAsync();
            var court = await _db.Courts.AsNoTracking().Where(c => c.Id == booking.CourtId).Select(c => c.Name).FirstOrDefaultAsync();
            if (string.IsNullOrWhiteSpace(to?.Email)) return;

            static string E(string? v) => System.Net.WebUtility.HtmlEncode(v ?? "");
            // Chỉ dùng style inline và bảng để Gmail/Outlook hiển thị đúng; không dùng class, ảnh ngoài hay flex
            var row = (string k, string v) => $"<tr><td style=\"padding:6px 12px 6px 0;color:#5b6b63;\">{k}</td><td style=\"padding:6px 0;font-weight:bold;\">{v}</td></tr>";
            var body = $"""
                <div style="font-family:Arial,Helvetica,sans-serif;font-size:15px;color:#10241c;max-width:520px;">
                  <h2 style="color:#12804f;margin:0 0 12px;">Thanh toán thành công</h2>
                  <p>Chào {E(to.FullName)},</p>
                  <p>Lịch {booking.StartTime:HH:mm}–{booking.EndTime:HH:mm} ngày {booking.StartTime:dd/MM/yyyy} tại {E(court)} đã được xác nhận.</p>
                  <table style="border-collapse:collapse;">
                    {row("Mã booking", E(booking.Code))}
                    {row("Mã giao dịch", E(payment.TransactionCode))}
                    {row("Số tiền", payment.Amount.ToVnd() + " đ")}
                  </table>
                  <p style="color:#5b6b63;font-size:13px;">Hệ thống xác nhận dựa trên mã giao dịch bạn nhập. Nếu bạn không thực hiện thanh toán này, hãy liên hệ fss.hutech@gmail.com.</p>
                </div>
                """;
            var sender = _email;   // sender không dùng DbContext nên chạy tiếp được sau khi request kết thúc
            var log = _log;
            _ = Task.Run(async () =>
            {
                try { await sender.SendAsync(to.Email!, "Xác nhận thanh toán - FSS", body); }
                catch (Exception ex) { log.LogWarning(ex, "Không gửi được email xác nhận thanh toán cho lịch {Id}", booking.Id); }
            });
        }
        catch (Exception ex) { _log.LogWarning(ex, "Không chuẩn bị được email xác nhận thanh toán cho lịch {Id}", booking.Id); }
    }

    // ---------- Dựng dữ liệu cho trang QR ----------
    private GatewayVm BuildGatewayVm(Payment p)
    {
        var vm = _gateway.Build(p.Method, p.Amount, p.TransactionCode);
        vm.Payment = p;
        return vm;
    }
}
