using System.Text;
using Microsoft.EntityFrameworkCore;
using SportBooking.Web.Data;
using SportBooking.Web.Extensions;
using SportBooking.Web.Models;
using SportBooking.Web.ViewModels;
namespace SportBooking.Web.Services;

// Rule-based recommendation engine (expert system): không gọi LLM hay API bên ngoài.
// Ba phần: (1) nhận diện ý định bằng từ khóa tiếng Việt, (2) trắc nghiệm 4 bước, (3) luật gợi ý môn thể thao.
// Mọi từ khóa, lời thoại và luật nằm trong file này để chỉnh một chỗ.
public interface IChatbotService
{
    Task<ChatReply> ReplyAsync(string? userId, string message);
    Task<ChatReply?> OnboardAsync(string userId, int step, int answer);
    Task<int?> FindPlayingBookingIdAsync(string userId);
    Task LogBotAsync(string? userId, ChatReply reply, string? userText = null);
    QuickReplyGroup SuggestionChips();
    Recommendation RecommendSport(UserPreferences pref, IReadOnlyList<BookingHistory> history, UserStats? streak);
}

public class ChatbotService : IChatbotService
{
    private readonly AppDbContext _db;
    private readonly IStreakService _streaks;

    public ChatbotService(AppDbContext db, IStreakService streaks) { _db = db; _streaks = streaks; }

    public const string HelpText = "Tôi có thể giúp bạn chọn môn, báo giá, hoặc đặt sân. Bạn muốn hỏi gì?";

    private static readonly string[] Chips =
    {
        "Tôi chưa từng chơi môn nào",
        "Tôi lâu rồi không tập",
        "Tôi muốn môn nhẹ nhàng, ít va chạm",
        "Tôi muốn đặt sân",
        "Giá sân thế nào?"
    };

    // ================= 1. Nhận diện ý định =================
    // Thứ tự có ý nghĩa: y tế khẩn cấp luôn được kiểm tra đầu tiên để không bao giờ bị ý định khác "nuốt" mất.
    // Từ khóa một chữ so khớp nguyên từ (tránh "giá" khớp nhầm trong "đánh giá"); từ khóa nhiều chữ dùng Contains.
    private static readonly (string Intent, string[] Keywords)[] IntentRules =
    {
        ("medical_emergency",    new[] { "đau ngực", "khó thở", "ngất", "gãy", "chảy máu", "chấn thương nặng" }),
        ("onboarding_never",     new[] { "chưa từng", "mới bắt đầu", "chưa chơi" }),
        ("onboarding_returning", new[] { "lâu không", "lâu rồi", "ngừng", "quay lại", "ít tập" }),
        ("gentle",               new[] { "nhẹ nhàng", "ít va chạm", "khớp", "đầu gối", "đau gối", "an toàn" }),
        ("price",                new[] { "giá", "bao nhiêu tiền", "tiền sân" }),
        ("booking",              new[] { "đặt sân", "đặt lịch", "book" }),
        ("reevaluate",           new[] { "đổi môn", "không hợp", "chán", "quá nặng", "quá dễ" }),
    };

    public static string ClassifyIntent(string text)
    {
        var t = (text ?? "").Normalize(NormalizationForm.FormC).ToLowerInvariant();
        t = t.Replace("đánh giá", " ");   // "đánh giá" (review) không phải hỏi giá tiền
        if (t.Trim().Length == 0) return "general";
        var words = Tokenize(t);
        foreach (var (intent, keywords) in IntentRules)
            foreach (var k in keywords)
                if (k.Contains(' ') ? t.Contains(k) : words.Contains(k)) return intent;
        return "general";
    }

    private static HashSet<string> Tokenize(string t)
    {
        var set = new HashSet<string>();
        var sb = new StringBuilder();
        foreach (var ch in t)
        {
            if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            else if (sb.Length > 0) { set.Add(sb.ToString()); sb.Clear(); }
        }
        if (sb.Length > 0) set.Add(sb.ToString());
        return set;
    }

    public QuickReplyGroup SuggestionChips() => BuildChips();

    private static QuickReplyGroup BuildChips() => new()
    {
        Kind = "chip",
        Options = Chips.Select(c => new QuickOption(c, c)).ToList()
    };

    // ================= 2. Xử lý tin nhắn =================
    public async Task<ChatReply> ReplyAsync(string? userId, string message)
    {
        var text = Trunc((message ?? "").Trim(), 500);
        var intent = ClassifyIntent(text);

        var reply = intent switch
        {
            "medical_emergency" => await MedicalAsync(userId),
            "onboarding_never" => await StartOnboardingAsync(userId, intent, FitnessLevel.Never,
                "Chào mừng bạn đến với thể thao! Mình hỏi nhanh 4 câu để gợi ý môn phù hợp nhé."),
            "onboarding_returning" => await StartOnboardingAsync(userId, intent, FitnessLevel.Beginner,
                "Quay lại luyện tập là một khởi đầu rất tốt! Mình hỏi nhanh 4 câu để chọn môn vừa sức cho bạn nhé."),
            "gentle" => await StartOnboardingAsync(userId, intent, FitnessLevel.Beginner,
                "Mình sẽ ưu tiên các môn nhẹ nhàng, ít va chạm. Trả lời nhanh 4 câu để mình gợi ý chính xác hơn nhé."),
            "reevaluate" => await StartOnboardingAsync(userId, intent, FitnessLevel.Beginner,
                "Cảm ơn bạn đã cho mình biết. Mình hỏi lại 4 câu để gợi ý môn khác phù hợp hơn nhé."),
            "price" => await PriceAsync(),
            "booking" => BookingLink(),
            _ => General()
        };
        reply.Intent = intent;

        await LogAsync(userId, text, intent, reply);
        return reply;
    }

    private static ChatReply General()
    {
        var r = new ChatReply();
        r.Lines.Add(HelpText);
        r.Group = BuildChips();
        return r;
    }

    private static ChatReply BookingLink()
    {
        var r = new ChatReply();
        r.Lines.Add("Bạn có thể xem sân trống và đặt sân ngay tại trang Tìm sân.");
        r.Links.Add(new ChatLink("Đến trang tìm sân →", "~/Courts"));
        return r;
    }

    // ================= 3. Safety handoff =================
    // Tình huống y tế: KHÔNG tư vấn môn. Chỉ cảnh báo, số 115 và (nếu đang trong giờ chơi) nút SOS nối với IncidentService
    private async Task<ChatReply> MedicalAsync(string? userId)
    {
        var r = new ChatReply { Danger = true };
        r.Lines.Add("⚠️ Đây có thể là tình huống y tế khẩn cấp. Vui lòng dừng chơi và liên hệ nhân viên sân hoặc gọi 115 ngay.");
        r.Lines.Add("Tôi không thể thay thế nhân viên y tế.");
        r.Links.Add(new ChatLink("📞 Gọi 115", "tel:115"));
        if (userId != null) r.SosBookingId = await FindPlayingBookingIdAsync(userId);   // chưa có lịch đang chơi thì ẩn nút SOS
        return r;
    }

    // Lịch của chính người dùng, đã xác nhận và đang trong khung giờ chơi (cùng điều kiện IncidentService xếp vào luồng SOS)
    public async Task<int?> FindPlayingBookingIdAsync(string userId)
    {
        var now = DateTime.Now;
        return await _db.Bookings.AsNoTracking()
            .Where(b => b.CustomerId == userId && b.Status == BookingStatus.Confirmed && b.StartTime <= now && now < b.EndTime)
            .OrderBy(b => b.StartTime).Select(b => (int?)b.Id).FirstOrDefaultAsync();
    }

    // ================= 4. Bảng giá (dữ liệu thật từ Courts) =================
    private async Task<ChatReply> PriceAsync()
    {
        var rows = await _db.Courts.AsNoTracking().Where(c => c.Status == CourtStatus.Active)
            .GroupBy(c => c.SportType)
            .Select(g => new { Sport = g.Key, Min = g.Min(c => c.PricePerHour), Max = g.Max(c => c.PricePerHour) })
            .ToListAsync();

        var r = new ChatReply();
        r.Lines.Add("Bảng giá sân theo môn (giá mỗi giờ, mỗi sân có thể khác nhau):");
        foreach (var sport in SportInfo.All)
        {
            var row = rows.FirstOrDefault(x => x.Sport == sport);
            var range = row == null ? "Chưa có sân"
                : row.Min == row.Max ? $"{row.Min:N0} đ" : $"{row.Min:N0} - {row.Max:N0} đ";
            r.Prices.Add(new PriceRow(sport.Meta().Label, range, $"~/Courts?sport={sport}"));
        }
        return r;
    }

    // ================= 5. Trắc nghiệm onboarding (4 bước) =================
    private static readonly (string Title, (string Label, int Value)[] Options)[] Steps =
    {
        ("Mục tiêu của bạn?", new[] { ("Giảm cân", (int)SportGoal.LoseWeight), ("Tăng sức bền", (int)SportGoal.Endurance),
                                      ("Vui với bạn bè", (int)SportGoal.FunWithFriends), ("Thi đấu", (int)SportGoal.Competition) }),
        ("Bạn tập mấy lần/tuần?", new[] { ("1 lần", (int)TrainingFrequency.OnceWeek), ("2-3 lần", (int)TrainingFrequency.TwoThreeWeek),
                                         ("Hàng ngày", (int)TrainingFrequency.Daily) }),
        ("Bạn có vấn đề về khớp hoặc chấn thương cũ không?", new[] { ("Có", 1), ("Không", 0) }),
        ("Bạn thích chơi đồng đội hay cá nhân?", new[] { ("Đồng đội", 1), ("Cá nhân", 0) })
    };

    private static QuickReplyGroup StepGroup(int step)
    {
        var (title, options) = Steps[step - 1];
        return new QuickReplyGroup
        {
            Kind = "quiz", Step = step, Title = $"Câu {step}/4: {title}",
            Options = options.Select(o => new QuickOption(o.Label, o.Value.ToString())).ToList()
        };
    }

    private async Task<ChatReply> StartOnboardingAsync(string? userId, string intent, FitnessLevel entryLevel, string intro)
    {
        var r = new ChatReply();
        r.Lines.Add(intro);

        // Khách chưa đăng nhập: không lưu được hồ sơ nên không làm trắc nghiệm. Gợi ý theo mặc định an toàn và mời đăng nhập
        if (userId == null)
        {
            var guest = new UserPreferences
            {
                FitnessLevel = entryLevel, Goals = SportGoal.FunWithFriends, Frequency = TrainingFrequency.OnceWeek,
                HasJointIssue = intent == "gentle", PrefersTeam = false
            };
            r.Lines.Clear();
            r.Lines.Add("Với người mới hoặc cần môn nhẹ nhàng, mình gợi ý:");
            await AppendRecommendationAsync(r, RecommendSport(guest, Array.Empty<BookingHistory>(), null));
            r.Lines.Add("Đăng nhập để làm trắc nghiệm 4 câu, mình sẽ lưu hồ sơ và gợi ý sát với bạn hơn.");
            r.Links.Add(new ChatLink("Đăng nhập", "~/Account/Login"));
            r.Links.Add(new ChatLink("Đăng ký", "~/Account/Register"));
            return r;
        }

        // Tạo mới hoặc làm mới hồ sơ. FitnessLevel lấy từ ý định ban đầu vì trắc nghiệm không hỏi trực tiếp
        var pref = await _db.UserPreferences.FirstOrDefaultAsync(p => p.UserId == userId);
        if (pref == null) { pref = new UserPreferences { UserId = userId }; _db.UserPreferences.Add(pref); }
        pref.FitnessLevel = entryLevel;
        pref.UpdatedAt = DateTime.Now;
        await _db.SaveChangesAsync();

        r.Group = StepGroup(1);
        return r;
    }

    // Trả null nếu đáp án không hợp lệ (controller trả 400)
    public async Task<ChatReply?> OnboardAsync(string userId, int step, int answer)
    {
        if (step < 1 || step > 4) return null;
        var options = Steps[step - 1].Options;
        var chosen = options.FirstOrDefault(o => o.Value == answer);
        if (chosen.Label == null) return null;

        var pref = await _db.UserPreferences.FirstOrDefaultAsync(p => p.UserId == userId);
        if (pref == null)
        {
            var restart = new ChatReply { Intent = "general" };
            restart.Lines.Add("Mình chưa có hồ sơ của bạn. Hãy bắt đầu lại nhé.");
            restart.Group = SuggestionChips();
            return restart;
        }

        switch (step)
        {
            case 1: pref.Goals = (SportGoal)answer; break;
            case 2:
                pref.Frequency = (TrainingFrequency)answer;
                // Người "chưa từng chơi" giữ nguyên mức Never; còn lại suy ra mức thể trạng từ tần suất tập
                if (pref.FitnessLevel != FitnessLevel.Never)
                    pref.FitnessLevel = pref.Frequency switch
                    {
                        TrainingFrequency.Daily => FitnessLevel.Advanced,
                        TrainingFrequency.TwoThreeWeek => FitnessLevel.Intermediate,
                        _ => FitnessLevel.Beginner
                    };
                break;
            case 3: pref.HasJointIssue = answer == 1; break;
            case 4: pref.PrefersTeam = answer == 1; break;
        }
        pref.UpdatedAt = DateTime.Now;

        ChatReply reply;
        if (step < 4)
        {
            await _db.SaveChangesAsync();
            reply = new ChatReply { Intent = $"onboarding_step{step}", Group = StepGroup(step + 1) };
        }
        else
        {
            // Bước cuối: dữ liệu thật để cá nhân hóa (môn đã chơi từ Bookings, chuỗi từ StreakService)
            var history = await GetHistoryAsync(userId);
            var streak = await _streaks.GetStatsAsync(userId);
            var rec = RecommendSport(pref, history, streak);
            pref.LastRecommendationAt = DateTime.Now;
            await _db.SaveChangesAsync();

            reply = new ChatReply { Intent = "recommendation" };
            reply.Lines.Add("Dựa trên câu trả lời của bạn, mình gợi ý:");
            await AppendRecommendationAsync(reply, rec);
        }

        await LogAsync(userId, chosen.Label, $"onboarding_step{step}", reply);
        return reply;
    }

    private async Task<List<BookingHistory>> GetHistoryAsync(string userId)
    {
        var now = DateTime.Now;
        var rows = await _db.Bookings.AsNoTracking()
            .Where(b => b.CustomerId == userId && b.Status == BookingStatus.Confirmed && b.StartTime < now)
            .GroupBy(b => b.Court!.SportType)
            .Select(g => new { Sport = g.Key, Count = g.Count() })
            .ToListAsync();
        return rows.Select(x => new BookingHistory(x.Sport, x.Count)).ToList();
    }

    // ================= 6. Recommendation engine =================
    private const int FavoriteMinPlays = 3;      // chơi từ 3 lần trở lên thì coi là môn quen
    private const int HotStreakDays = 7;

    private static SportPick Pickleball(string reason) => new(SportType.Pickleball, "Pickleball", reason);
    private static SportPick BadmintonDoubles(string reason) => new(SportType.Badminton, "Cầu lông đánh đôi (sân trong nhà)", reason);
    private static SportPick Badminton(string reason) => new(SportType.Badminton, "Cầu lông", reason);
    private static SportPick Football5(string reason) => new(SportType.Football, "Bóng đá sân 5", reason);
    private static SportPick Football7(string reason) => new(SportType.Football, "Bóng đá sân 7", reason);
    private static SportPick Basketball3x3(string reason) => new(SportType.Basketball, "Bóng rổ 3x3 (nửa sân)", reason);
    private static SportPick Tennis(string reason) => new(SportType.Tennis, "Tennis", reason);

    public Recommendation RecommendSport(UserPreferences p, IReadOnlyList<BookingHistory> history, UserStats? streak)
    {
        var picks = new List<SportPick>();
        var notes = new List<string>();
        var beginner = p.FitnessLevel is FitnessLevel.Never or FitnessLevel.Beginner;

        // --- Luật theo thể trạng (nghiệp vụ chốt). Luật đầu tiên khớp sẽ quyết định danh sách ---
        if (p.HasJointIssue)
        {
            // Khớp yếu: chỉ môn nhẹ, sân nhỏ. Tuyệt đối không gợi ý Bóng đá sân 11 và Bóng rổ 5x5
            picks.Add(Pickleball("Nhẹ nhàng, sân nhỏ, ít va chạm và ít phải bật nhảy."));
            picks.Add(BadmintonDoubles("Đánh đôi trong nhà, cường độ vừa, ít va chạm."));
            notes.Add("Nếu khớp đang đau, hãy hỏi ý kiến bác sĩ trước khi tập nhé.");
        }
        else if (beginner)
        {
            if (!p.PrefersTeam) picks.Add(Pickleball("Dễ học, sân nhỏ, chơi một mình hoặc đánh đôi đều được."));
            else
            {
                picks.Add(BadmintonDoubles("Đánh đôi, dễ làm quen và vui khi có đồng đội."));
                picks.Add(Football5("Sân nhỏ, chơi theo đội, dễ bắt nhịp."));
            }
        }
        else if (p.Goals == SportGoal.Competition)
        {
            picks.Add(Tennis("Đối kháng trực tiếp, rèn kỹ thuật và thể lực để thi đấu."));
            picks.Add(Badminton("Nhịp độ nhanh, nhiều giải phong trào để thi đấu."));
        }
        else if (p.PrefersTeam && p.Goals == SportGoal.FunWithFriends)
        {
            picks.Add(Basketball3x3("Nhịp độ nhanh, rất vui khi chơi cùng bạn bè."));
            picks.Add(Football7("Chơi theo đội, vận động nhiều mà vẫn vui."));
        }

        // --- Luật theo mục tiêu: bổ sung khi chưa đủ 2 môn (không áp dụng khi có vấn đề khớp) ---
        if (!p.HasJointIssue && picks.Count < 2)
        {
            SportPick?[] extra = p.Goals switch
            {
                SportGoal.LoseWeight => new[] { Badminton("Cường độ vừa, đốt năng lượng tốt và dễ duy trì đều."),
                                                Pickleball("Cường độ vừa, dễ duy trì nên hợp để giảm cân.") },
                SportGoal.Endurance => new[] { p.PrefersTeam ? Football7("Chạy nhiều, rèn sức bền rất tốt.") : null,
                                               Tennis("Di chuyển liên tục, rèn sức bền và sự linh hoạt.") },
                _ => Array.Empty<SportPick?>()
            };
            foreach (var e in extra)
                if (e != null && picks.All(x => x.Sport != e.Sport) && picks.Count < 2) picks.Add(e);
        }

        // Chưa có luật nào khớp (trung bình trở lên, mục tiêu không rõ): chọn hai môn cường độ vừa
        if (picks.Count == 0)
        {
            picks.Add(Badminton("Cường độ vừa, linh hoạt, dễ rủ bạn bè."));
            picks.Add(Pickleball("Cường độ vừa, dễ chơi và dễ duy trì."));
        }

        // --- Cá nhân hóa từ lịch sử đặt sân: môn đã chơi từ 3 lần trở lên được đưa lên đầu ---
        var fav = history.Where(h => h.PlayCount >= FavoriteMinPlays
                                  && (!p.HasJointIssue || h.Sport is SportType.Pickleball or SportType.Badminton))   // vẫn giữ luật an toàn cho khớp yếu
                         .OrderByDescending(h => h.PlayCount).FirstOrDefault();
        if (fav != null)
        {
            picks.RemoveAll(x => x.Sport == fav.Sport);
            picks.Insert(0, new SportPick(fav.Sport, fav.Sport.Meta().Label, $"Bạn đã chơi {fav.PlayCount} lần rồi, quen tay nên dễ duy trì nhất."));
        }

        // --- Cá nhân hóa theo chuỗi tập luyện ---
        if (streak != null)
        {
            if (streak.CurrentStreak >= HotStreakDays)
                notes.Add($"🔥 Bạn đang giữ chuỗi {streak.CurrentStreak} ngày, duy trì nhé!");
            else if (streak.LastBookingDate != null && (DateTime.Today - streak.LastBookingDate.Value.Date).Days > StreakPolicy.MaxGapDays)
            {
                var gentle = picks.FirstOrDefault(x => x.Sport is SportType.Pickleball or SportType.Badminton);
                if (gentle == null)
                {
                    gentle = Pickleball("Nhẹ nhàng để làm nóng lại cơ thể.");
                    if (picks.Count >= 2) picks.RemoveAt(picks.Count - 1);
                    picks.Add(gentle);
                }
                notes.Add($"💪 Đã vài ngày bạn chưa ra sân, không sao cả! Bắt đầu lại nhẹ nhàng với {gentle.Label} nhé.");
            }
        }

        if (picks.Count > 2) picks = picks.Take(2).ToList();
        return new Recommendation(picks, notes);
    }

    // Ghi các môn gợi ý, link đặt sân, sân được đánh giá cao nhất (từ bảng Reviews) và các lời nhắn vào tin nhắn
    private async Task AppendRecommendationAsync(ChatReply r, Recommendation rec)
    {
        foreach (var pick in rec.Picks)
        {
            r.Lines.Add($"• {pick.Label}: {pick.Reason}");
            r.Links.Add(new ChatLink($"Đặt sân {pick.Sport.Meta().Label} →", $"~/Courts?sport={pick.Sport}"));

            var top = await TopRatedCourtAsync(pick.Sport);
            if (top != null) r.Links.Add(new ChatLink($"⭐ {top.Value.Name} ({top.Value.Avg:0.0}/5, {top.Value.Count} đánh giá)", $"~/Courts/Details/{top.Value.Id}"));
        }
        r.Lines.AddRange(rec.Notes);
    }

    private async Task<(int Id, string Name, double Avg, int Count)?> TopRatedCourtAsync(SportType sport)
    {
        var row = await (from c in _db.Courts.AsNoTracking()
                         where c.SportType == sport && c.Status == CourtStatus.Active
                         join rv in _db.Reviews on c.Id equals rv.CourtId
                         group rv by new { c.Id, c.Name } into g
                         select new { g.Key.Id, g.Key.Name, Avg = g.Average(x => x.Rating), Count = g.Count() })
                        .OrderByDescending(x => x.Avg).ThenByDescending(x => x.Count).FirstOrDefaultAsync();
        return row == null ? null : (row.Id, row.Name, row.Avg, row.Count);
    }

    // ================= 7. Ghi nhật ký hội thoại =================
    private async Task LogAsync(string? userId, string userText, string intent, ChatReply reply)
    {
        _db.ChatMessages.Add(new ChatMessage { UserId = userId, Sender = ChatSender.User, Content = Trunc(userText, 1000), Intent = intent });
        _db.ChatMessages.Add(new ChatMessage { UserId = userId, Sender = ChatSender.Bot, Content = Trunc(Flatten(reply), 1000), Intent = intent });
        await _db.SaveChangesAsync();
    }

    // Dùng cho các tin nhắn bot không đi qua ReplyAsync (ví dụ kết quả SOS); userText để trống thì chỉ ghi tin của bot
    public async Task LogBotAsync(string? userId, ChatReply reply, string? userText = null)
    {
        if (userText != null) _db.ChatMessages.Add(new ChatMessage { UserId = userId, Sender = ChatSender.User, Content = Trunc(userText, 1000), Intent = reply.Intent });
        _db.ChatMessages.Add(new ChatMessage { UserId = userId, Sender = ChatSender.Bot, Content = Trunc(Flatten(reply), 1000), Intent = reply.Intent });
        await _db.SaveChangesAsync();
    }

    private static string Flatten(ChatReply r)
    {
        var parts = new List<string>(r.Lines);
        if (r.Group?.Title != null) parts.Add(r.Group.Title);
        parts.AddRange(r.Prices.Select(p => $"{p.Sport}: {p.Range}"));
        return string.Join(" ", parts);
    }

    private static string Trunc(string s, int max) => s.Length <= max ? s : s[..max];
}
