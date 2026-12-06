using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SportBooking.Web.Extensions;
using SportBooking.Web.Models;
using SportBooking.Web.Services;
namespace SportBooking.Web.Data;

public static class DbSeeder
{
    public static readonly string[] Roles = { "Admin", "Owner", "Customer", "Staff" };

    private record SampleCourt(SportType Sport, string Name, string District, string Address, decimal Price,
        CourtFormat Format, CourtSurface Surface, bool Indoor);

    private static readonly SampleCourt[] Samples =
    {
        // Cầu lông: chia theo mặt sân
        new(SportType.Badminton,  "Sân cầu lông A1",            "Quận 1",  "12 Nguyễn Huệ",       80000,  CourtFormat.None,      CourtSurface.PvcMat,          true),
        new(SportType.Badminton,  "Sân cầu lông A2",            "Quận 1",  "12 Nguyễn Huệ",       80000,  CourtFormat.None,      CourtSurface.Wood,            true),
        new(SportType.Badminton,  "Sân cầu lông VIP A3",        "Quận 1",  "12 Nguyễn Huệ",       140000, CourtFormat.None,      CourtSurface.Wood,            true),
        // Bóng đá: sân 5, 7, 11 người
        new(SportType.Football,   "Sân bóng đá mini B1",        "Quận 7",  "45 Nguyễn Thị Thập",  350000, CourtFormat.Five,      CourtSurface.ArtificialGrass, false),
        new(SportType.Football,   "Sân bóng đá 7 người B2",     "Quận 7",  "45 Nguyễn Thị Thập",  500000, CourtFormat.Seven,     CourtSurface.ArtificialGrass, false),
        new(SportType.Football,   "Sân bóng đá 11 người B3",    "Thủ Đức", "100 Võ Văn Ngân",     1200000, CourtFormat.Eleven,   CourtSurface.NaturalGrass,    false),
        // Tennis: mặt sân và trong nhà, ngoài trời
        new(SportType.Tennis,     "Sân tennis C1",              "Quận 3",  "88 Võ Văn Tần",       200000, CourtFormat.None,      CourtSurface.Hard,            false),
        new(SportType.Tennis,     "Sân tennis đất nện C2",      "Quận 3",  "88 Võ Văn Tần",       300000, CourtFormat.None,      CourtSurface.Clay,            false),
        new(SportType.Tennis,     "Sân tennis có mái che C3",   "Quận 3",  "88 Võ Văn Tần",       280000, CourtFormat.None,      CourtSurface.Hard,            true),
        // Pickleball: một loại sân cho cả đánh đơn và đôi
        new(SportType.Pickleball, "Sân pickleball P1",          "Quận 2",  "25 Trần Não",         120000, CourtFormat.None,      CourtSurface.Hard,            false),
        new(SportType.Pickleball, "Sân pickleball P2",          "Quận 2",  "25 Trần Não",         150000, CourtFormat.None,      CourtSurface.Wood,            true),
        // Bóng rổ: nửa sân và cả sân
        new(SportType.Basketball, "Sân bóng rổ R1",             "Quận 10", "70 Lý Thường Kiệt",   250000, CourtFormat.HalfCourt, CourtSurface.Hard,            false),
        new(SportType.Basketball, "Sân bóng rổ R2",             "Quận 10", "70 Lý Thường Kiệt",   250000, CourtFormat.FullCourt, CourtSurface.Wood,            true),
        new(SportType.Basketball, "Sân bóng rổ 3x3 R3",         "Quận 10", "70 Lý Thường Kiệt",   150000, CourtFormat.HalfCourt, CourtSurface.Hard,            false),
    };

    public static async Task InitAsync(IServiceProvider sp)
    {
        var db = sp.GetRequiredService<AppDbContext>();
        var log = sp.GetRequiredService<ILogger<AppDbContext>>();

        // SQL Server trong Docker khởi động chậm -> thử lại tối đa 10 lần
        for (var i = 1; ; i++)
        {
            try { await db.Database.MigrateAsync(); break; }
            catch (Exception ex) when (i < 10)
            {
                log.LogWarning("DB chưa sẵn sàng (lần {Try}): {Msg}", i, ex.Message);
                await Task.Delay(3000);
            }
        }

        var roleMgr = sp.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var r in Roles)
            if (!await roleMgr.RoleExistsAsync(r)) await roleMgr.CreateAsync(new IdentityRole(r));

        var userMgr = sp.GetRequiredService<UserManager<ApplicationUser>>();
        await EnsureUser(userMgr, "admin@demo.com", "Quản trị viên", "Admin@123", "Admin");
        var owner = await EnsureUser(userMgr, "owner@demo.com", "Chủ sân Demo", "Owner@123", "Owner");
        var customer = await EnsureUser(userMgr, "customer@demo.com", "Khách Demo", "Customer@123", "Customer");

        // Thêm sân mẫu chưa có (theo tên). Sân mẫu đã có từ trước mà chưa có thông tin loại sân thì được bổ sung.
        foreach (var s in Samples)
        {
            var existing = await db.Courts.FirstOrDefaultAsync(c => c.Name == s.Name);
            if (existing == null)
            {
                db.Courts.Add(new Court
                {
                    Name = s.Name, SportType = s.Sport, District = s.District, Address = s.Address, PricePerHour = s.Price,
                    CourtFormat = s.Format, Surface = s.Surface, IsIndoor = s.Indoor, OwnerId = owner.Id,
                    SlotDurationMinutes = CourtOptions.DefaultSlotMinutes(s.Sport, s.Format)
                });
            }
            else if (existing.CourtFormat == CourtFormat.None && existing.Surface == CourtSurface.Unspecified && !existing.IsIndoor)
            {
                existing.CourtFormat = s.Format; existing.Surface = s.Surface; existing.IsIndoor = s.Indoor;
            }
        }
        await db.SaveChangesAsync();

        await SeedBadgesAsync(db);
        await SeedDrinksAsync(db);
        await SeedDemoReviewsAsync(db, customer);

        // Nhân viên demo phụ trách 3 sân (cầu lông A1, bóng đá mini B1, tennis C1) để thử luồng sự cố
        var staff = await EnsureUser(userMgr, "staff@demo.com", "Nhân viên Demo", "Staff@123", "Staff");
        // Sửa tài khoản demo tạo từ DB cũ: EnsureUser không đổi role của user đã tồn tại
        if (!await userMgr.IsInRoleAsync(staff, "Staff")) await userMgr.AddToRoleAsync(staff, "Staff");
        if (await userMgr.IsInRoleAsync(staff, "Customer")) await userMgr.RemoveFromRoleAsync(staff, "Customer");
        if (!await db.Staffs.AnyAsync(s => s.UserId == staff.Id))
        {
            var names = new[] { "Sân cầu lông A1", "Sân bóng đá mini B1", "Sân tennis C1" };
            foreach (var c in await db.Courts.Where(c => names.Contains(c.Name)).ToListAsync())
                db.Staffs.Add(new Staff { UserId = staff.Id, CourtId = c.Id });
            await db.SaveChangesAsync();
        }
    }

    // Khuyến mãi mặc định và đồ uống mẫu cho mỗi sân. Ngưỡng khuyến mãi chỉnh trực tiếp trong bảng Promotions, không phải sửa code
    private static async Task SeedDrinksAsync(AppDbContext db)
    {
        if (!await db.Promotions.AnyAsync(p => p.Type == PromotionType.BulkQuantityGift))
            db.Promotions.Add(new Promotion { Name = "Mua từ 6 chai tặng 1 chai", Type = PromotionType.BulkQuantityGift, Condition = 6, Reward = 1 });
        if (!await db.Promotions.AnyAsync(p => p.Type == PromotionType.StreakFreeWater))
            db.Promotions.Add(new Promotion { Name = "Chuỗi tập luyện 7 ngày: free 1 nước suối", Type = PromotionType.StreakFreeWater, Condition = StreakPolicy.WarriorDays, Reward = 1 });

        // Chỉ tạo sản phẩm mẫu khi chưa có sản phẩm nào, để không ghi đè dữ liệu chủ sân đã nhập
        if (!await db.Products.AnyAsync())
        {
            var menu = new[]
            {
                (Name: "Nước suối Lavie 500ml", Desc: "Chai 500ml, mát lạnh", Cat: ProductCategory.Water, Price: 8000m, Stock: 100),
                (Name: "Nước suối Aquafina 1,5L", Desc: "Chai lớn dùng chung cả nhóm", Cat: ProductCategory.Water, Price: 15000m, Stock: 60),
                (Name: "Nước điện giải Revive 500ml", Desc: "Bù nước và khoáng sau khi chơi", Cat: ProductCategory.Electrolyte, Price: 15000m, Stock: 80),
                (Name: "Pepsi lon 330ml", Desc: "Lon 330ml", Cat: ProductCategory.SoftDrink, Price: 12000m, Stock: 80),
                (Name: "Khăn lạnh", Desc: "Khăn lạnh dùng một lần", Cat: ProductCategory.Towel, Price: 5000m, Stock: 100)
            };
            foreach (var courtId in await db.Courts.Select(c => c.Id).ToListAsync())
                foreach (var m in menu)
                    db.Products.Add(new Product { CourtId = courtId, Name = m.Name, Description = m.Desc, Category = m.Cat, Price = m.Price, Stock = m.Stock });
        }
        await db.SaveChangesAsync();
    }

    // Danh mục huy hiệu chuỗi tập luyện. Mốc ngày lấy từ StreakPolicy; thêm huy hiệu mới chỉ cần thêm một dòng ở đây
    private static async Task SeedBadgesAsync(AppDbContext db)
    {
        var all = new[]
        {
            new Badge { Code = "starter", Name = "Người mới bắt đầu", Icon = "🌱", RequiredStreakDays = StreakPolicy.StarterDays, Description = "Đạt chuỗi 3 ngày tập (được nghỉ xen kẽ tối đa 2 ngày liên tiếp)" },
            new Badge { Code = "warrior", Name = "Chiến binh", Icon = "⚔️", RequiredStreakDays = StreakPolicy.WarriorDays, Description = "Đạt chuỗi 7 ngày tập, có thể kèm ngày nghỉ" },
            new Badge { Code = "discipline", Name = "Kỷ luật thép", Icon = "🛡️", RequiredStreakDays = StreakPolicy.DisciplineDays, Description = "Có chuỗi dài nhất từ 14 ngày tập trở lên" },
            new Badge { Code = "legend", Name = "Huyền thoại", Icon = "👑", RequiredStreakDays = StreakPolicy.LegendDays, Description = "Đạt chuỗi 30 ngày tập, có thể kèm ngày nghỉ" }
        };
        // Mã huy hiệu là khóa cố định; tên, biểu tượng, mốc và mô tả luôn lấy theo code (sửa ở đây rồi chạy lại là cập nhật)
        var existing = await db.Badges.ToListAsync();
        foreach (var b in all)
        {
            var cur = existing.FirstOrDefault(x => x.Code == b.Code);
            if (cur == null) db.Badges.Add(b);
            else { cur.Name = b.Name; cur.Icon = b.Icon; cur.RequiredStreakDays = b.RequiredStreakDays; cur.Description = b.Description; }
        }
        await db.SaveChangesAsync();
    }

    // Giao diện không cho đặt giờ trong quá khứ, nên cần lịch đã qua và đánh giá mẫu để thử ngay luồng đánh giá
    // và điểm trung bình trên thẻ sân. Chỉ tạo khi khách demo chưa có lịch nào đã kết thúc.
    private static async Task SeedDemoReviewsAsync(AppDbContext db, ApplicationUser customer)
    {
        var now = DateTime.Now;
        if (await db.Bookings.AnyAsync(b => b.CustomerId == customer.Id && b.EndTime < now)) return;

        var demo = new[]
        {
            (CourtName: "Sân bóng đá mini B1", DaysAgo: 1, Hour: 18, Rating: 5, Comment: "Cỏ êm, đèn sáng, đá rất đã."),
            (CourtName: "Sân cầu lông A1",     DaysAgo: 2, Hour: 19, Rating: 4, Comment: "Sân sạch, thảm tốt. Chỉ hơi đông vào giờ cao điểm."),
            (CourtName: "Sân tennis C1",       DaysAgo: 3, Hour: 17, Rating: 0, Comment: "")   // chưa đánh giá, dùng để thử form đánh giá
        };
        foreach (var d in demo)
        {
            var court = await db.Courts.FirstOrDefaultAsync(c => c.Name == d.CourtName);
            if (court == null) continue;

            var start = DateTime.Today.AddDays(-d.DaysAgo).AddHours(d.Hour);
            var booking = new Booking
            {
                CourtId = court.Id, CustomerId = customer.Id,
                StartTime = start, EndTime = start.AddHours(1), TotalPrice = court.PricePerHour,
                Status = BookingStatus.Confirmed, CreatedAt = start.AddDays(-1)
            };
            db.Bookings.Add(booking);
            if (d.Rating > 0)
                db.Reviews.Add(new Review
                {
                    Booking = booking, CourtId = court.Id, CustomerId = customer.Id,
                    Rating = d.Rating, Comment = d.Comment, CreatedAt = start.AddHours(2)
                });
        }
        await db.SaveChangesAsync();
    }

    private static async Task<ApplicationUser> EnsureUser(UserManager<ApplicationUser> um, string email, string name, string pwd, string role)
    {
        var u = await um.FindByEmailAsync(email);
        if (u != null) return u;
        u = new ApplicationUser { UserName = email, Email = email, FullName = name, EmailConfirmed = true };
        var r = await um.CreateAsync(u, pwd);
        if (!r.Succeeded) throw new Exception(string.Join("; ", r.Errors.Select(e => e.Description)));
        await um.AddToRoleAsync(u, role);
        return u;
    }
}
