using SportBooking.Web.Models;
namespace SportBooking.Web.Services;

// Tiến trình nền chạy cùng ứng dụng: mỗi 10 giây tìm các lịch quá 15 phút giữ chỗ mà chưa thanh toán,
// chuyển sang "Hết hạn thanh toán" (khung giờ trống lại) rồi báo cho khách và chủ sân.
// Cùng cách làm với IncidentEscalationWorker, không cần thêm thư viện.
public class BookingExpiryWorker : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);
    // Chỉ gửi thông báo cho lịch vừa hết hạn. Lịch quá hạn từ lâu (dữ liệu có trước bản này) chỉ đổi trạng thái, không báo lại
    private static readonly TimeSpan NotifyWindow = TimeSpan.FromMinutes(10);

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<BookingExpiryWorker> _log;

    public BookingExpiryWorker(IServiceScopeFactory scopes, ILogger<BookingExpiryWorker> log)
    { _scopes = scopes; _log = log; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    using var scope = _scopes.CreateScope();   // PaymentService dùng DbContext theo từng request nên cần scope riêng
                    var expired = await scope.ServiceProvider.GetRequiredService<IPaymentService>().ExpireOverdueAsync();
                    if (expired.Count == 0) continue;

                    _log.LogInformation("Đã chuyển {Count} lịch quá hạn giữ chỗ sang Hết hạn thanh toán", expired.Count);
                    var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();
                    var recent = DateTime.Now - NotifyWindow;
                    foreach (var b in expired.Where(b => b.ExpiresAt > recent))
                    {
                        var when = $"{b.StartTime:HH:mm}–{b.EndTime:HH:mm} ngày {b.StartTime:dd/MM/yyyy}";
                        await notifications.CreateAsync(b.CustomerId, NotificationType.BookingCancelled, "Hết hạn giữ chỗ",
                            $"{b.Court?.Name}, {when}. Lịch {b.Code} chưa được thanh toán trong {IBookingService.PaymentTimeoutMinutes} phút nên đã hết hạn, khung giờ đã trống lại.", "/Bookings/My");
                        if (b.Court != null)
                            await notifications.CreateAsync(b.Court.OwnerId, NotificationType.BookingCancelled, "Lịch giữ chỗ hết hạn",
                                $"{b.Court.Name}, {when}. Khách chưa thanh toán lịch {b.Code} trong {IBookingService.PaymentTimeoutMinutes} phút, khung giờ đã trống lại.", "/Bookings/Manage?status=expired");
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _log.LogError(ex, "Lỗi khi quét lịch quá hạn giữ chỗ");   // một lần lỗi không làm dừng tiến trình
                }
            }
        }
        catch (OperationCanceledException) { /* ứng dụng đang tắt */ }
    }
}
