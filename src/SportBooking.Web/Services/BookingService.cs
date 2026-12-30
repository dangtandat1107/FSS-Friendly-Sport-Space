using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SportBooking.Web.Data;
using SportBooking.Web.Models;
namespace SportBooking.Web.Services;

public record BookingResult(bool Success, string? Error = null, Booking? Booking = null);

public interface IBookingService
{
    const int OpenHour = 6;
    const int CloseHour = 22;
    const int PaymentTimeoutMinutes = 15;   // thời gian giữ chỗ chờ thanh toán
    // slots = số slot liên tiếp, mỗi slot dài Court.SlotDurationMinutes; start phải đúng mốc slot của sân (tính từ OpenHour)
    // items = null: chỉ đặt sân. items != null (kể cả rỗng): đặt kèm đơn nước, streakDays dùng để xét quà tặng theo chuỗi tập luyện
    Task<BookingResult> CreateAsync(string customerId, int courtId, DateTime start, int slots,
        IReadOnlyList<OrderLine>? items = null, int streakDays = 0);
    // Trạng thái từng slot của từng sân trong một ngày, dùng để vẽ lịch dạng lưới: grid[courtId][phút bắt đầu slot tính từ 0:00]
    Task<Dictionary<int, Dictionary<int, SlotState>>> GetDayGridAsync(IReadOnlyCollection<Court> courts, DateTime date);
}

public class BookingService : IBookingService
{
    private readonly AppDbContext _db;
    private readonly ILogger<BookingService> _log;
    private readonly IPromotionService _promos;
    private readonly INotificationService _notifications;
    public BookingService(AppDbContext db, ILogger<BookingService> log, IPromotionService promos, INotificationService notifications)
    { _db = db; _log = log; _promos = promos; _notifications = notifications; }

    public async Task<BookingResult> CreateAsync(string customerId, int courtId, DateTime start, int slots,
        IReadOnlyList<OrderLine>? items = null, int streakDays = 0)
    {
        start = new DateTime(start.Year, start.Month, start.Day, start.Hour, start.Minute, 0);

        try
        {
            var court = await _db.Courts.FindAsync(courtId);
            if (court == null) return new(false, "Sân không tồn tại.");
            if (court.Status != CourtStatus.Active) return new(false, "Sân đang bảo trì.");

            // Độ dài slot lấy từ sân (không tin dữ liệu từ trình duyệt)
            var dur = SlotSchedule.Duration(court);
            var maxSlots = SlotSchedule.MaxSlots(court);
            if (slots < 1 || slots > maxSlots)
                return new(false, $"Số slot đặt phải từ 1 đến {maxSlots} (mỗi slot {dur} phút).");

            // Giờ bắt đầu phải rơi đúng mốc slot (6:00, 6:00 + dur, 6:00 + 2*dur ...). Các slot liên tiếp được tạo từ mốc này
            // nên không thể chồng lấn nhau, ví dụ sân 90 phút (slot 16:30 - 18:00, 18:00 - 19:30) không nhận đặt 17:00 - 18:30.
            var offset = (start - start.Date.AddHours(court.OpenHour)).TotalMinutes;
            if (offset < 0 || offset % dur != 0)
                return new(false, $"Giờ bắt đầu không đúng khung slot {dur} phút của sân này.");

            var end = start.AddMinutes(slots * dur);
            if (start < DateTime.Now) return new(false, "Không thể đặt giờ trong quá khứ.");
            if (end > start.Date.AddHours(court.CloseHour))
                return new(false, $"Sân mở cửa từ {court.OpenHour}h đến {court.CloseHour}h.");

            // Serializable: 2 người cùng đặt 1 slot thì chỉ 1 người thành công
            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            // Một lịch "đang giữ chỗ" nếu đã xác nhận, hoặc đang chờ thanh toán mà chưa quá hạn.
            // Điều kiện giao khoảng thời gian cũng chặn các lịch cũ 60 phút nằm lệch mốc slot mới
            var now = DateTime.Now;
            var conflict = await _db.Bookings.AnyAsync(b =>
                b.CourtId == courtId && b.StartTime < end && b.EndTime > start &&
                (b.Status == BookingStatus.Confirmed ||
                 (b.Status == BookingStatus.Pending && (b.ExpiresAt == null || b.ExpiresAt > now))));
            if (conflict) return new(false, "Khung giờ này đã có người đặt.");

            // Đơn nước: server tự kiểm tra tồn kho, giới hạn số lượng và khuyến mãi trong cùng transaction (không tin giá hay quà tặng từ trình duyệt).
            // Nhờ Serializable nên hai người cùng đặt chai nước cuối cùng thì chỉ một người thành công.
            DrinkQuote? quote = null;
            if (items != null)
            {
                var q = await _promos.QuoteAsync(courtId, items, streakDays);
                if (!q.Ok) return new(false, string.Join(" ", q.Errors));
                if (q.Lines.Count > 0) quote = q;
            }

            var booking = new Booking
            {
                CourtId = courtId, CustomerId = customerId,
                StartTime = start, EndTime = end,
                TotalPrice = Math.Round(court.PricePerHour * dur * slots / 60m, 0, MidpointRounding.AwayFromZero),   // (phút mỗi slot / 60) x giá giờ x số slot
                DrinksTotal = quote?.DrinksTotal ?? 0,
                DrinkStatus = quote != null ? DrinkOrderStatus.Awaiting : DrinkOrderStatus.None,
                ExpiresAt = now.AddMinutes(IBookingService.PaymentTimeoutMinutes)
            };
            if (quote != null)
                foreach (var l in quote.Lines)
                    booking.Items.Add(new BookingItem
                    {
                        ProductId = l.ProductId, ProductName = l.Name, Quantity = l.Quantity,
                        UnitPrice = l.UnitPrice, TotalPrice = l.LineTotal, IsFreeGift = l.IsFree
                    });
            _db.Bookings.Add(booking);
            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            _log.LogInformation("Booking {Id} created: court {Court} {Start:u} x{Slots} slot ({Dur} phút)", booking.Id, courtId, start, slots, dur);
            await _notifications.CreateAsync(court.OwnerId, NotificationType.BookingCreated, "Lịch đặt mới", $"{court.Name}, {start:HH:mm} - {end:HH:mm} ngày {start:dd/MM/yyyy}. Mã {booking.Code}, đang chờ thanh toán.", "/Bookings/Manage");
            await _notifications.CreateAsync(customerId, NotificationType.Reminder, "Đã giữ chỗ", $"Lịch {start:HH:mm}–{end:HH:mm} ngày {start:dd/MM/yyyy}, {court.Name} đã được giữ, bạn có {IBookingService.PaymentTimeoutMinutes} phút để thanh toán.", $"/Payments/Pay?bookingId={booking.Id}");
            return new(true, null, booking);
        }
        catch (Exception ex) when (ex is DbUpdateException or SqlException
    or InvalidOperationException { InnerException: DbUpdateException or SqlException })
        {
            _log.LogWarning(ex, "Booking failed due to DB contention");
            return new(false, "Hệ thống đang bận, vui lòng thử lại.");
        }
    }

    public async Task<Dictionary<int, Dictionary<int, SlotState>>> GetDayGridAsync(IReadOnlyCollection<Court> courts, DateTime date)
    {
        var d0 = date.Date; var d1 = d0.AddDays(1);
        var now = DateTime.Now;
        var ids = courts.Select(c => c.Id).ToList();

        // Cùng điều kiện "đang giữ chỗ" với CreateAsync: đã xác nhận, hoặc đang chờ thanh toán mà chưa quá hạn
        var list = await _db.Bookings.AsNoTracking()
            .Where(b => ids.Contains(b.CourtId) && b.StartTime < d1 && b.EndTime > d0 &&
                (b.Status == BookingStatus.Confirmed ||
                 (b.Status == BookingStatus.Pending && (b.ExpiresAt == null || b.ExpiresAt > now))))
            .Select(b => new { b.CourtId, b.StartTime, b.EndTime, b.Status }).ToListAsync();

        var grid = new Dictionary<int, Dictionary<int, SlotState>>();
        foreach (var c in courts)
        {
            var row = new Dictionary<int, SlotState>();
            foreach (var m in SlotSchedule.StartMinutes(c))
                row[m] = c.Status != CourtStatus.Active ? SlotState.Closed
                       : d0.AddMinutes(m) < now ? SlotState.Past
                       : SlotState.Free;
            grid[c.Id] = row;
        }

        // Một slot bị chiếm nếu có lịch giao với khoảng thời gian của slot (kể cả lịch cũ 60 phút lệch mốc slot mới)
        var byId = courts.ToDictionary(c => c.Id);
        foreach (var b in list)
        {
            var row = grid[b.CourtId];
            var dur = SlotSchedule.Duration(byId[b.CourtId]);
            foreach (var m in row.Keys.ToList())
            {
                var slotStart = d0.AddMinutes(m);
                if (!(b.StartTime < slotStart.AddMinutes(dur) && b.EndTime > slotStart)) continue;
                // Sân bảo trì giữ nguyên; ô đã xác nhận (đỏ) không bị ô "đang giữ" (vàng) ghi đè
                if (row[m] is SlotState.Closed or SlotState.Booked) continue;
                row[m] = b.Status == BookingStatus.Confirmed ? SlotState.Booked : SlotState.Held;
            }
        }
        return grid;
    }
}

// Lịch slot của một sân: bắt đầu từ giờ mở cửa của sân (Court.OpenHour), nối tiếp nhau theo SlotDurationMinutes, slot cuối phải kết thúc trước giờ đóng cửa.
// Ví dụ sân 90 phút: 6:00, 7:30, 9:00 ... 19:30 (slot 21:00 bị bỏ vì kết thúc 22:30)
public static class SlotSchedule
{
    public const int MaxMinutesPerBooking = 240;   // giữ quy tắc cũ: một lần đặt tối đa 4 giờ

    public static int Duration(Court c) => c.SlotDurationMinutes > 0 ? c.SlotDurationMinutes : 60;
    public static int MaxSlots(Court c) => Math.Max(1, MaxMinutesPerBooking / Duration(c));

    // Phút bắt đầu (tính từ 0:00) của các slot trong ngày
    public static List<int> StartMinutes(Court c)
    {
        var dur = Duration(c);
        var list = new List<int>();
        for (var m = c.OpenHour * 60; m + dur <= c.CloseHour * 60; m += dur) list.Add(m);
        return list;
    }
}
