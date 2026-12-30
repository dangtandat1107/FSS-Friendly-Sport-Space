using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SportBooking.Web.Data;
using SportBooking.Web.Models;
namespace SportBooking.Web.Extensions;

public static class FavoriteExtensions
{
    // Đánh dấu sân đã thích để thẻ sân vẽ trái tim đầy. Chỉ Customer mới có sân yêu thích
    public static async Task LoadFavoritesAsync(this AppDbContext db, ClaimsPrincipal user, IReadOnlyCollection<Court> courts)
    {
        if (!user.IsInRole("Customer") || courts.Count == 0) return;
        var uid = user.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var ids = await db.UserFavorites.AsNoTracking().Where(f => f.UserId == uid).Select(f => f.CourtId).ToListAsync();
        foreach (var c in courts) c.IsFavorite = ids.Contains(c.Id);
    }
}
