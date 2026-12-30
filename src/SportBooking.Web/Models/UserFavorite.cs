namespace SportBooking.Web.Models;

// Sân yêu thích của khách. Cặp (UserId, CourtId) là duy nhất
public class UserFavorite
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public ApplicationUser? User { get; set; }
    public int CourtId { get; set; }
    public Court? Court { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
