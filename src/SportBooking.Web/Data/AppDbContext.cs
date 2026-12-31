using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SportBooking.Web.Models;
namespace SportBooking.Web.Data;

public class AppDbContext : IdentityDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Court> Courts => Set<Court>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<Staff> Staffs => Set<Staff>();
    public DbSet<Incident> Incidents => Set<Incident>();
    public DbSet<IncidentLog> IncidentLogs => Set<IncidentLog>();
    public DbSet<UserStats> UserStats => Set<UserStats>();
    public DbSet<Badge> Badges => Set<Badge>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<BookingItem> BookingItems => Set<BookingItem>();
    public DbSet<Promotion> Promotions => Set<Promotion>();
    public DbSet<UserBadge> UserBadges => Set<UserBadge>();
    public DbSet<UserPreferences> UserPreferences => Set<UserPreferences>();
    public DbSet<WorkoutFeedback> WorkoutFeedback => Set<WorkoutFeedback>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
    public DbSet<UserFavorite> UserFavorites => Set<UserFavorite>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<EventRegistration> EventRegistrations => Set<EventRegistration>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<Court>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.District).HasMaxLength(50);
            e.Property(x => x.Address).HasMaxLength(200);
            e.Property(x => x.PricePerHour).HasPrecision(18, 0);
            e.HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Booking>(e =>
        {
            e.Property(x => x.TotalPrice).HasPrecision(18, 0);
            e.Property(x => x.DrinksTotal).HasPrecision(18, 0);
            e.HasOne(x => x.Court).WithMany(c => c.Bookings).HasForeignKey(x => x.CourtId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.CourtId, x.StartTime, x.EndTime });
        });

        b.Entity<Payment>(e =>
        {
            e.Property(x => x.Amount).HasPrecision(18, 0);
            e.Property(x => x.TransactionCode).HasMaxLength(50);
            e.HasOne(x => x.Booking).WithMany(x => x.Payments).HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.TransactionCode);
        });

        b.Entity<Review>(e =>
        {
            e.Property(x => x.Comment).HasMaxLength(1000);
            e.HasOne(x => x.Court).WithMany().HasForeignKey(x => x.CourtId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            // Quan hệ 1-1 với lịch đặt: BookingId có chỉ mục duy nhất nên mỗi lịch chỉ có một đánh giá
            e.HasOne(x => x.Booking).WithOne(x => x.Review).HasForeignKey<Review>(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.CourtId);
            e.Property(x => x.OwnerResponse).HasMaxLength(500);
            e.Property(x => x.OwnerResponseRole).HasMaxLength(10);
            e.ToTable(t => t.HasCheckConstraint("CK_Reviews_Rating", "[Rating] BETWEEN 1 AND 5"));
        });

        b.Entity<Staff>(e =>
        {
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Court).WithMany().HasForeignKey(x => x.CourtId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.UserId, x.CourtId }).IsUnique();   // một nhân viên chỉ được giao một lần cho mỗi sân
        });

        b.Entity<Incident>(e =>
        {
            e.Property(x => x.Description).HasMaxLength(1000).IsRequired();
            e.Property(x => x.ResolutionNote).HasMaxLength(1000);
            e.Property(x => x.OwnerResponse).HasMaxLength(1000);
            e.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Court).WithMany().HasForeignKey(x => x.CourtId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Reporter).WithMany().HasForeignKey(x => x.ReporterId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.HandledBy).WithMany().HasForeignKey(x => x.HandledById).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.DuplicateOf).WithMany().HasForeignKey(x => x.DuplicateOfId).OnDelete(DeleteBehavior.Restrict);
            // Mỗi lịch đặt tối đa 2 báo cáo: 1 SOS (IsRealTime = true) và 1 phản hồi (IsRealTime = false). Chặn cả khi bấm gửi hai lần cùng lúc
            e.HasIndex(x => new { x.BookingId, x.IsRealTime }).IsUnique();
            e.HasIndex(x => new { x.CourtId, x.Status });
            e.HasIndex(x => new { x.Status, x.SlaDeadline });           // tiến trình nền quét các báo cáo quá hạn
            e.HasIndex(x => x.ReporterId);
            e.HasIndex(x => x.DuplicateOfId);
        });

        b.Entity<UserStats>(e =>
        {
            e.HasKey(x => x.UserId);
            e.Property(x => x.LastBookingDate).HasColumnType("date");
            e.HasOne(x => x.User).WithOne().HasForeignKey<UserStats>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Badge>(e =>
        {
            e.Property(x => x.Code).HasMaxLength(30).IsRequired();
            e.Property(x => x.Name).HasMaxLength(60).IsRequired();
            e.Property(x => x.Icon).HasMaxLength(16).IsRequired();
            e.Property(x => x.Description).HasMaxLength(200).IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
        });

        b.Entity<UserBadge>(e =>
        {
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Badge).WithMany().HasForeignKey(x => x.BadgeId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.UserId, x.BadgeId }).IsUnique();   // mỗi huy hiệu chỉ trao một lần cho mỗi khách
        });

        b.Entity<Product>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.Property(x => x.Description).HasMaxLength(300);
            e.Property(x => x.ImageUrl).HasMaxLength(300);
            e.Property(x => x.Price).HasPrecision(18, 0);
            e.HasOne(x => x.Court).WithMany().HasForeignKey(x => x.CourtId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.CourtId, x.IsActive });
        });

        b.Entity<BookingItem>(e =>
        {
            e.Property(x => x.ProductName).HasMaxLength(120).IsRequired();
            e.Property(x => x.UnitPrice).HasPrecision(18, 0);
            e.Property(x => x.TotalPrice).HasPrecision(18, 0);
            e.HasOne(x => x.Booking).WithMany(x => x.Items).HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.BookingId);
            e.HasIndex(x => x.ProductId);
        });

        b.Entity<Promotion>(e => e.Property(x => x.Name).HasMaxLength(100).IsRequired());

        // Sân yêu thích
        b.Entity<UserFavorite>(e =>
        {
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Court).WithMany().HasForeignKey(x => x.CourtId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.UserId, x.CourtId }).IsUnique();
        });

        // Sự kiện của chủ sân
        b.Entity<Event>(e =>
        {
            e.Property(x => x.Title).HasMaxLength(150).IsRequired();
            e.Property(x => x.Description).HasMaxLength(1000);
            e.Property(x => x.EntryFee).HasPrecision(18, 0);
            e.Property(x => x.ImageUrl).HasMaxLength(300);
            e.HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Court).WithMany().HasForeignKey(x => x.CourtId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<EventRegistration>(e =>
        {
            e.Property(x => x.PaymentCode).HasMaxLength(50);
            e.HasOne(x => x.Event).WithMany(x => x.Registrations).HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.EventId, x.UserId }).IsUnique();   // lớp chặn cuối chống đăng ký trùng
        });

        // Thông báo (chuông trên thanh menu)
        b.Entity<Notification>(e =>
        {
            e.Property(x => x.Title).HasMaxLength(150).IsRequired();
            e.Property(x => x.Message).HasMaxLength(500).IsRequired();
            e.Property(x => x.LinkUrl).HasMaxLength(300);
            e.Property(x => x.IsRead).HasDefaultValue(false);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.UserId, x.IsRead });   // đếm chưa đọc nhanh (trình duyệt hỏi mỗi 5 giây)
        });

        // Trợ lý AI tư vấn chọn môn
        b.Entity<UserPreferences>(e =>
        {
            e.HasKey(x => x.UserId);
            e.Property(x => x.WeightKg).HasPrecision(5, 1);
            e.HasOne(x => x.User).WithOne().HasForeignKey<UserPreferences>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<WorkoutFeedback>(e =>
        {
            e.Property(x => x.Note).HasMaxLength(300);
            e.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.BookingId).IsUnique();   // mỗi lịch đặt chỉ có một phản hồi mức độ
            e.HasIndex(x => x.UserId);
        });

        b.Entity<ChatMessage>(e =>
        {
            e.Property(x => x.Content).HasMaxLength(1000).IsRequired();
            e.Property(x => x.Intent).HasMaxLength(50);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull);   // khách vãng lai: UserId null
            e.HasIndex(x => new { x.UserId, x.CreatedAt });
        });

        b.Entity<IncidentLog>(e =>
        {
            e.Property(x => x.Action).HasMaxLength(60).IsRequired();
            e.Property(x => x.Note).HasMaxLength(1000);
            e.Property(x => x.ActorName).HasMaxLength(120);
            e.Property(x => x.ActorRole).HasMaxLength(20);
            e.HasOne(x => x.Incident).WithMany(x => x.Logs).HasForeignKey(x => x.IncidentId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.IncidentId);
        });
    }
}
