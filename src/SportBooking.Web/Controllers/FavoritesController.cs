using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportBooking.Web.Data;
using SportBooking.Web.Extensions;
using SportBooking.Web.Models;
namespace SportBooking.Web.Controllers;

[Authorize(Roles = "Customer")]
public class FavoritesController : Controller
{
    private readonly AppDbContext _db;
    public FavoritesController(AppDbContext db) { _db = db; }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task<IActionResult> Index()
    {
        var courts = await _db.UserFavorites.AsNoTracking()
            .Where(f => f.UserId == UserId && f.Court!.Status != CourtStatus.Closed).OrderByDescending(f => f.CreatedAt)
            .Select(f => f.Court!).ToListAsync();
        foreach (var c in courts) c.IsFavorite = true;
        await _db.LoadRatingsAsync(courts);
        return View(courts);
    }

    // Bấm trái tim: chưa thích thì thêm, đã thích thì bỏ. UserId lấy từ cookie đăng nhập, không nhận từ form
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(int courtId, string? returnUrl)
    {
        var fav = await _db.UserFavorites.FirstOrDefaultAsync(f => f.UserId == UserId && f.CourtId == courtId);
        if (fav != null) _db.UserFavorites.Remove(fav);
        else
        {
            if (!await _db.Courts.AnyAsync(c => c.Id == courtId && c.Status != CourtStatus.Closed)) return NotFound();
            _db.UserFavorites.Add(new UserFavorite { UserId = UserId, CourtId = courtId });
        }

        var liked = fav == null;
        try { await _db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            // Hai lần bấm cùng lúc: chỉ mục duy nhất (hoặc dòng đã bị xóa) chặn lần sau. Trả về trạng thái thật
            _db.ChangeTracker.Clear();
            liked = await _db.UserFavorites.AnyAsync(f => f.UserId == UserId && f.CourtId == courtId);
        }

        if (Request.Headers["X-Requested-With"] == "fetch") return Json(new { liked });
        return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl!) : RedirectToAction(nameof(Index));
    }
}
