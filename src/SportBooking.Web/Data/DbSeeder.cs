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
        CourtFormat Format, CourtSurface Surface, bool Indoor, decimal? OldPrice = null);   // OldPrice: giá seed trước đây, để cập nhật CSDL đã có

    private static readonly SampleCourt[] Samples =
    {
        // Cầu lông: chia theo mặt sân
        new(SportType.Badminton,  "Sân cầu lông A1",            "Quận 1",  "12 Nguyễn Huệ",       150000,  CourtFormat.None,      CourtSurface.PvcMat,          true, 80000),
        new(SportType.Badminton,  "Sân cầu lông A2",            "Quận 1",  "12 Nguyễn Huệ",       180000,  CourtFormat.None,      CourtSurface.Wood,            true, 80000),
        new(SportType.Badminton,  "Sân cầu lông VIP A3",        "Quận 1",  "12 Nguyễn Huệ",       220000, CourtFormat.None,      CourtSurface.Wood,            true, 140000),
        // Bóng đá: sân 5, 7, 11 người
        new(SportType.Football,   "Sân bóng đá mini B1",        "Quận 7",  "45 Nguyễn Thị Thập",  350000, CourtFormat.Five,      CourtSurface.ArtificialGrass, false),
        new(SportType.Football,   "Sân bóng đá 7 người B2",     "Quận 7",  "45 Nguyễn Thị Thập",  650000, CourtFormat.Seven,     CourtSurface.ArtificialGrass, false, 500000),
        new(SportType.Football,   "Sân bóng đá 11 người B3",    "Thủ Đức", "100 Võ Văn Ngân",     1500000, CourtFormat.Eleven,   CourtSurface.NaturalGrass,    false, 1200000),
        // Tennis: mặt sân và trong nhà, ngoài trời
        new(SportType.Tennis,     "Sân tennis C1",              "Quận 3",  "88 Võ Văn Tần",       200000, CourtFormat.None,      CourtSurface.Hard,            false),
        new(SportType.Tennis,     "Sân tennis đất nện C2",      "Quận 3",  "88 Võ Văn Tần",       300000, CourtFormat.None,      CourtSurface.Clay,            false),
        new(SportType.Tennis,     "Sân tennis có mái che C3",   "Quận 3",  "88 Võ Văn Tần",       280000, CourtFormat.None,      CourtSurface.Hard,            true),
        // Pickleball: một loại sân cho cả đánh đơn và đôi
        new(SportType.Pickleball, "Sân pickleball P1",          "Quận 2",  "25 Trần Não",         150000, CourtFormat.None,      CourtSurface.Hard,            false, 120000),
        new(SportType.Pickleball, "Sân pickleball P2",          "Quận 2",  "25 Trần Não",         200000, CourtFormat.None,      CourtSurface.Wood,            true, 150000),
        // Bóng rổ: nửa sân và cả sân
        new(SportType.Basketball, "Sân bóng rổ R1",             "Quận 10", "70 Lý Thường Kiệt",   200000, CourtFormat.HalfCourt, CourtSurface.Hard,            false, 250000),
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
        // Giá chỉ được đổi khi sân demo vẫn đang đúng giá seed cũ: chạy lại nhiều lần không sao, giá chủ sân đã sửa thì giữ nguyên.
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
                continue;
            }
            if (existing.CourtFormat == CourtFormat.None && existing.Surface == CourtSurface.Unspecified && !existing.IsIndoor)
            {
                existing.CourtFormat = s.Format; existing.Surface = s.Surface; existing.IsIndoor = s.Indoor;
            }
            if (s.OldPrice != null && existing.OwnerId == owner.Id && existing.PricePerHour == s.OldPrice)
                existing.PricePerHour = s.Price;
        }
        await db.SaveChangesAsync();

        await SeedBadgesAsync(db);
        await SeedDrinksAsync(db, owner.Id);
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

        await SeedDemoEventsAsync(db, userMgr, owner);
        await SeedDemoNotificationsAsync(db, owner, customer);
    }

    // Thông báo mẫu để chuông của chủ sân và khách demo không trống. Chỉ tạo khi bảng Notifications chưa có dòng nào
    private static async Task SeedDemoNotificationsAsync(AppDbContext db, ApplicationUser owner, ApplicationUser customer)
    {
        if (await db.Notifications.AnyAsync()) return;

        var now = DateTime.Now;
        Notification Make(ApplicationUser to, NotificationType type, string title, string message, string link, int minutesAgo, bool read = false) => new()
        {
            UserId = to.Id, Type = type, Title = title, Message = message, LinkUrl = link, IsRead = read, CreatedAt = now.AddMinutes(-minutesAgo)
        };
        db.Notifications.AddRange(
            Make(owner, NotificationType.EventRegistration, "Đăng ký sự kiện mới", "Khách Demo 2 vừa đăng ký \"Giao lưu cầu lông cuối tuần\".", "/Events/Mine", 12),
            Make(owner, NotificationType.Reminder, "Kiểm tra lịch hôm nay", "Xem các lịch đã xác nhận để chuẩn bị sân và đơn nước trước giờ khách đến.", "/Bookings/Manage?status=confirmed", 95),
            Make(owner, NotificationType.SystemInfo, "Chuông thông báo đã sẵn sàng", "Lịch đặt mới, thanh toán, hủy lịch và sự cố sẽ hiện tại đây sau tối đa 5 giây.", "/Notifications/Inbox", 1500, read: true),
            Make(customer, NotificationType.Reminder, "Bạn chưa đánh giá Sân tennis C1", "Buổi chơi đã kết thúc. Dành 10 giây chấm sao để người khác chọn sân dễ hơn.", "/Bookings/My", 40),
            Make(customer, NotificationType.SystemInfo, "Chào mừng bạn đến với FSS", "Chọn sân, chọn giờ rồi thanh toán bằng mã VietQR trong 15 phút để giữ chỗ.", "/Courts", 1600, read: true));
        await db.SaveChangesAsync();
    }

    // 2 sự kiện demo của chủ sân: 1 miễn phí còn hạn (để đăng ký thử), 1 có phí đã hết hạn (để demo bị chặn). Chỉ tạo khi chủ sân demo chưa có sự kiện nào
    private static async Task SeedDemoEventsAsync(AppDbContext db, UserManager<ApplicationUser> userMgr,
        ApplicationUser owner)
    {
        if (await db.Events.AnyAsync(e => e.OwnerId == owner.Id)) return;

        var an = await EnsureUser(userMgr, "customer2@demo.com", "Khách Demo 2", "Customer@123", "Customer");
        var binh = await EnsureUser(userMgr, "customer3@demo.com", "Khách Demo 3", "Customer@123", "Customer");
        var badminton = await db.Courts.FirstOrDefaultAsync(c => c.Name == "Sân cầu lông A1" && c.OwnerId == owner.Id);
        var football = await db.Courts.FirstOrDefaultAsync(c => c.Name == "Sân bóng đá mini B1" && c.OwnerId == owner.Id);

        Event Make(string title, string desc, Court? court, SportType sport, int startDays, int deadlineDays, int max, decimal fee, string image)
        {
            var start = DateTime.Today.AddDays(startDays).AddHours(18);
            return new Event
            {
                OwnerId = owner.Id, CourtId = court?.Id, Title = title, Description = desc, SportType = sport,
                StartTime = start, EndTime = start.AddHours(2), RegistrationDeadline = DateTime.Today.AddDays(deadlineDays).AddHours(18),
                MaxParticipants = max, EntryFee = fee, Status = EventStatus.Published, ImageUrl = $"/images/events/{image}.svg"
            };
        }

        var free = Make("Giao lưu cầu lông cuối tuần", "Buổi giao lưu cho người mới, mang theo vợt.", badminton, SportType.Badminton, 5, 3, 16, 0, "giao-luu-cau-long");
        var paid = Make("Ngày hội bóng đá sân 5", "Phí gồm nước uống, trả trực tiếp tại sân.", football, SportType.Football, 7, -1, 20, 100000, "ngay-hoi-bong-da");
        free.Registrations.Add(new EventRegistration { UserId = an.Id, Status = RegistrationStatus.Confirmed });   // miễn phí thì xác nhận luôn
        free.Registrations.Add(new EventRegistration { UserId = binh.Id, Status = RegistrationStatus.Confirmed });
        // customer@demo.com không được đăng ký sẵn: còn nút Đăng ký ở cả hai sự kiện
        paid.Registrations.Add(new EventRegistration { UserId = an.Id, RegisteredAt = paid.RegistrationDeadline.AddDays(-1) });
        db.Events.AddRange(free, paid);
        await db.SaveChangesAsync();
    }

    // Một dòng trong menu đồ uống mẫu. OldName là tên cũ của cùng sản phẩm (đã seed ở phiên bản trước) để đổi tên thay vì tạo trùng
    private record SampleProduct(string Name, string Desc, ProductCategory Cat, decimal Price, int Stock, string? OldName = null);

    // Ảnh minh họa theo nhóm, có sẵn trong wwwroot/images/products
    private static string GroupImage(ProductCategory c) => "/images/products/" + c switch
    {
        ProductCategory.Water => "nuoc-suoi.svg",
        ProductCategory.Electrolyte => "nuoc-dien-giai.svg",
        ProductCategory.EnergyTea => "tang-luc-tra.svg",
        ProductCategory.SoftDrink => "nuoc-ngot.svg",
        ProductCategory.Snack => "an-nhe.svg",
        ProductCategory.Towel => "khan-lanh.svg",
        _ => "phu-kien.svg"
    };

    // Phiên bản trước gán đường dẫn ảnh .jpg nhưng file ảnh không có trong repo, nên trang Đồ uống hiện ảnh vỡ
    private static bool NeedsGroupImage(string? url) =>
        string.IsNullOrEmpty(url) || (url.StartsWith("/images/products/") && url.EndsWith(".jpg"));

    private static readonly SampleProduct[] DrinkMenu =
    {
        // Nước suối
        new("Nước suối Aquafina 500ml",     "Mát lạnh, uống liền giữa set",        ProductCategory.Water,       8000m, 100),
        new("Nước suối La Vie 500ml",       "Chai nhỏ gọn, bỏ túi vợt",            ProductCategory.Water,       8000m, 100, "Nước suối Lavie 500ml"),
        new("Nước suối Aquafina 1,5L",      "Chai lớn dùng chung cả nhóm",         ProductCategory.Water,      15000m,  60),
        // Bù điện giải
        new("Revive Chanh Muối 500ml",      "Bù muối khoáng chống chuột rút",      ProductCategory.Electrolyte,15000m,  80, "Nước điện giải Revive 500ml"),
        new("Pocari Sweat 500ml",           "Bù nước, bù khoáng sau trận",         ProductCategory.Electrolyte,18000m,  60),
        new("Aquarius 500ml",               "Nhẹ bụng, uống mát giữa hiệp",        ProductCategory.Electrolyte,15000m,  60),
        new("Nước dừa tươi đóng chai",      "Ngọt thanh, giải khát tự nhiên",      ProductCategory.Electrolyte,20000m,  40),
        // Tăng lực và trà
        new("Red Bull lon",                 "Tỉnh táo cho hiệp quyết định",        ProductCategory.EnergyTea,  20000m,  60),
        new("Sting lon",                    "Tăng lực giá mềm cho cả đội",         ProductCategory.EnergyTea,  18000m,  60),
        new("Warrior lon",                  "Nạp lại năng lượng nhanh",            ProductCategory.EnergyTea,  15000m,  60),
        new("Trà xanh Không Độ",            "Trà xanh không đường, đỡ ngán",       ProductCategory.EnergyTea,  10000m,  80),
        new("Trà Ô Long Tea+ Plus",         "Thanh nhiệt, ít ngọt",                ProductCategory.EnergyTea,  12000m,  80),
        new("Trà bí đao",                   "Mát gan, giải nhiệt ngày nóng",       ProductCategory.EnergyTea,  10000m,  80),
        // Nước ngọt
        new("Pepsi lon 330ml",              "Lon 330ml, uống lạnh sảng khoái",     ProductCategory.SoftDrink,  12000m,  80),
        new("Coca-Cola lon 330ml",          "Lon 330ml, uống lạnh sảng khoái",     ProductCategory.SoftDrink,  12000m,  80),
        new("7Up lon 330ml",                "Chanh mát, không cafein",             ProductCategory.SoftDrink,  12000m,  80),
        // Ăn nhẹ, nạp năng lượng
        new("Chuối",                        "Chống tụt đường giữa set",            ProductCategory.Snack,       5000m,  60),
        new("Chuối cặp 2 trái",             "Hai trái, tiện chia nhau",            ProductCategory.Snack,       9000m,  40),
        new("Thanh năng lượng Play More",   "Gọn trong túi, nạp nhanh",            ProductCategory.Snack,      15000m,  40),
        new("Bánh AFC",                     "Giòn nhẹ, lót dạ trước giờ chơi",     ProductCategory.Snack,      10000m,  50),
        new("Sữa chua uống",                "Dịu bụng, bổ sung men sau trận",      ProductCategory.Snack,      12000m,  50),
        // Khăn lạnh và phụ kiện
        new("Khăn lạnh",                    "Lau mồ hôi tức thì",                  ProductCategory.Towel,       5000m, 100),
        new("Đá viên ly lớn",               "Ly lớn, mát lạnh cho cả nhóm",        ProductCategory.Accessory,  10000m,  60),
        new("Quấn cán vợt",                 "Quấn mới, cầm chắc tay, không trượt", ProductCategory.Accessory,  25000m,  30),
        new("Ống cầu lông lẻ",              "Mua lẻ, không cần nguyên hộp",        ProductCategory.Accessory,  15000m,  30)
    };

    // Đồ ăn nhẹ và phụ kiện dành riêng cho môn dùng vợt: chỉ seed cho cầu lông, tennis, pickleball
    private static bool IsRacketOnly(SampleProduct m) =>
        m.Cat == ProductCategory.Snack || m.Name is "Quấn cán vợt" or "Ống cầu lông lẻ";

    // Mô tả cũ do chính seeder tạo ở phiên bản trước: chỉ những mô tả này mới bị thay, mô tả chủ sân tự nhập thì giữ nguyên
    private static readonly HashSet<string> LegacyDescs = new()
    {
        "Chai 500ml, mát lạnh", "Chai lớn dùng chung cả nhóm", "Bù nước và khoáng sau khi chơi", "Lon 330ml", "Khăn lạnh dùng một lần"
    };

    // Khuyến mãi mặc định và đồ uống mẫu cho các sân của chủ sân demo. Ngưỡng khuyến mãi chỉnh trực tiếp trong bảng Promotions, không phải sửa code
    private static async Task SeedDrinksAsync(AppDbContext db, string demoOwnerId)
    {
        if (!await db.Promotions.AnyAsync(p => p.Type == PromotionType.BulkQuantityGift))
            db.Promotions.Add(new Promotion { Name = "Mua từ 6 chai tặng 1 chai", Type = PromotionType.BulkQuantityGift, Condition = 6, Reward = 1 });
        if (!await db.Promotions.AnyAsync(p => p.Type == PromotionType.StreakFreeWater))
            db.Promotions.Add(new Promotion { Name = "Chuỗi tập luyện 7 ngày: free 1 nước suối", Type = PromotionType.StreakFreeWater, Condition = StreakPolicy.WarriorDays, Reward = 1 });

        // Upsert theo (CourtId, Name), chỉ cho sân của chủ sân demo để không tự thêm hàng vào sân của chủ sân thật.
        // Sản phẩm đã có thì chỉ đổi tên (nếu là tên cũ), bổ sung ảnh khi chưa có và đổi mô tả cũ của seeder; KHÔNG đụng tới giá, tồn kho, trạng thái bán.
        // Sân bóng đá và bóng rổ không bán đồ ăn nhẹ và phụ kiện vợt: các món đó không được thêm, nếu đã có từ trước thì ẩn (IsActive = false), không xóa
        // để BookingItems cũ vẫn tham chiếu được.
        var courts = await db.Courts.Where(c => c.OwnerId == demoOwnerId).Select(c => new { c.Id, c.SportType }).ToListAsync();
        var courtIds = courts.Select(c => c.Id).ToList();
        var products = await db.Products.Where(p => courtIds.Contains(p.CourtId)).ToListAsync();
        foreach (var court in courts)
        {
            var courtId = court.Id;
            var teamSport = court.SportType is SportType.Football or SportType.Basketball;
            var mine = products.Where(p => p.CourtId == courtId).ToList();
            foreach (var m in DrinkMenu)
            {
                var p = mine.FirstOrDefault(x => x.Name == m.Name)
                     ?? (m.OldName == null ? null : mine.FirstOrDefault(x => x.Name == m.OldName));
                if (teamSport && IsRacketOnly(m))
                {
                    if (p != null) p.IsActive = false;
                    continue;
                }
                if (p == null)
                {
                    p = new Product { CourtId = courtId, Name = m.Name, Description = m.Desc, Category = m.Cat, Price = m.Price, Stock = m.Stock, ImageUrl = GroupImage(m.Cat) };
                    db.Products.Add(p);
                    mine.Add(p);   // để vòng lặp sau không tạo trùng
                    continue;
                }
                p.Name = m.Name;
                if (NeedsGroupImage(p.ImageUrl)) p.ImageUrl = GroupImage(m.Cat);
                if (string.IsNullOrWhiteSpace(p.Description) || LegacyDescs.Contains(p.Description)) p.Description = m.Desc;
            }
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
