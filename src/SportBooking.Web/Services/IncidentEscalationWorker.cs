using SportBooking.Web.Data;
using SportBooking.Web.Models;
namespace SportBooking.Web.Services;

// Tiến trình nền chạy cùng ứng dụng: mỗi 30 giây quét các sự cố quá hạn tiếp nhận và leo thang lên Admin.
// Dùng BackgroundService có sẵn của .NET nên không cần thêm thư viện.
public class IncidentEscalationWorker : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<IncidentEscalationWorker> _log;

    public IncidentEscalationWorker(IServiceScopeFactory scopes, ILogger<IncidentEscalationWorker> log)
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
                    using var scope = _scopes.CreateScope();   // IncidentService dùng DbContext theo từng request nên cần scope riêng
                    var count = await scope.ServiceProvider.GetRequiredService<IIncidentService>().EscalateOverdueAsync();
                    if (count > 0) _log.LogWarning("Đã leo thang {Count} sự cố quá hạn lên Admin", count);
                    if (count > 0) await scope.ServiceProvider.GetRequiredService<INotificationService>().CreateManyAsync(AdminTargets(scope.ServiceProvider.GetRequiredService<AppDbContext>()), NotificationType.IncidentEscalated, "Sự cố quá hạn tiếp nhận", _ => $"{count} sự cố chưa có ai tiếp nhận đúng hạn, đã chuyển lên Admin lúc {DateTime.Now:HH:mm dd/MM}.", "/Incidents/Manage?tab=escalated");
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _log.LogError(ex, "Lỗi khi quét sự cố quá hạn");   // một lần lỗi không làm dừng tiến trình
                }
            }
        }
        catch (OperationCanceledException) { /* ứng dụng đang tắt */ }
    }

    private static IQueryable<NotificationTarget> AdminTargets(AppDbContext db) =>
        from ur in db.UserRoles
        join r in db.Roles on ur.RoleId equals r.Id
        where r.Name == "Admin"
        select new NotificationTarget { UserId = ur.UserId, Name = "" };
}
