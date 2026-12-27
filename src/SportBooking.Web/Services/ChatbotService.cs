using System.Text;
using Microsoft.EntityFrameworkCore;
using SportBooking.Web.Data;
using SportBooking.Web.Extensions;
using SportBooking.Web.Models;
using SportBooking.Web.ViewModels;
namespace SportBooking.Web.Services;

// Rule-based recommendation engine (expert system): không gọi LLM hay API bên ngoài.
// Ba phần: (1) nhận diện ý định bằng từ khóa tiếng Việt, (2) trắc nghiệm 6 bước, (3) luật gợi ý môn thể thao.
// Mọi từ khóa, lời thoại và luật nằm trong file này để chỉnh một chỗ.
public interface IChatbotService
{
    Task<ChatReply> ReplyAsync(string? userId, string message);
    Task<ChatReply?> OnboardAsync(string userId, int step, int answer);
    Task<int?> FindPlayingBookingIdAsync(string userId);
    Task LogBotAsync(string? userId, ChatReply reply, string? userText = null);
    QuickReplyGroup SuggestionChips();
    Recommendation RecommendSport(UserPreferences pref, IReadOnlyList<BookingHistory> history, UserStats? streak,
        WorkoutFeedbackInfo? feedback = null, IReadOnlyCollection<SportType>? lowRated = null);
    Task<bool> ShouldNudgeAsync(string userId);
    Task<ChatReply> ComebackAsync(string userId);
}

// Các con số nghiệp vụ của vòng phản hồi và nhắc quay lại, chỉnh một chỗ
public static class ChatbotPolicy
{
    public const int FeedbackPromptDays = 7;    // chỉ gợi ý hỏi "buổi vừa rồi thế nào" trong 7 ngày sau khi buổi chơi kết thúc
    public const int FeedbackValidDays = 30;    // phản hồi quá 30 ngày thì không còn dùng để điều chỉnh gợi ý
    public const int LowRatingBelow = 3;        // điểm trung bình đánh giá của một môn thấp hơn mức này thì giảm ưu tiên môn đó
    // Chỉ số cơ thể theo chuẩn BMI CHÂU Á (người Việt), không dùng ngưỡng WHO: <18.5 thiếu cân, 18.5-22.9 bình thường, 23 trở lên thừa cân
    public const double BmiUnderweight = 18.5;
    public const double BmiOverweight = 23.0;
    public const int TallCm = 175;              // từ mức này thêm gợi ý Tennis hoặc Bóng rổ
    public const int ShortCm = 160;             // từ mức này trở xuống ưu tiên môn sân nhỏ, linh hoạt
    public const string NudgeText = "👋 Lâu rồi bạn chưa ra sân. Muốn tôi gợi ý môn nhẹ nhàng để quay lại không?";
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
                "Chào mừng bạn đến với thể thao! Mình hỏi nhanh 6 câu để gợi ý môn phù hợp nhé."),
            "onboarding_returning" => await StartOnboardingAsync(userId, intent, FitnessLevel.Beginner,
                "Quay lại luyện tập là một khởi đầu rất tốt! Mình hỏi nhanh 6 câu để chọn môn vừa sức cho bạn nhé."),
            "gentle" => await StartOnboardingAsync(userId, intent, FitnessLevel.Beginner,
                "Mình sẽ ưu tiên các môn nhẹ nhàng, ít va chạm. Trả lời nhanh 6 câu để mình gợi ý chính xác hơn nhé."),
            "reevaluate" => await StartOnboardingAsync(userId, intent, FitnessLevel.Beginner,
                "Cảm ơn bạn đã cho mình biết. Mình hỏi lại 6 câu để gợi ý môn khác phù hợp hơn nhé."),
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
                : row.Min == row.Max ? $"{row.Min.ToVnd()} đ" : $"{row.Min.ToVnd()} - {row.Max.ToVnd()} đ";
            r.Prices.Add(new PriceRow(sport.Meta().Label, range, $"~/Courts?sport={sport}"));
        }
        return r;
    }

    // ================= 5. Trắc nghiệm onboarding (6 bước) =================
    // Câu 1-2 (chiều cao, cân nặng) không bắt buộc: khách bấm "Bỏ qua" (answer = SkipValue) thì lưu null. Giá trị của nút là số giữa của khoảng
    // (1m55-1m65 -> 160 cm; 60-70kg -> 65 kg), hai đầu lấy 150/190 cm và 45/85 kg. Không hỏi tuổi, giới tính hay bệnh nền.
    private const int SkipValue = -1;
    private const int LastOptionalStep = 2;
    private const string BodyPrivacyNote = "Chiều cao và cân nặng chỉ dùng để gợi ý môn phù hợp, không hiển thị công khai.";

    private static readonly (string Title, (string Label, int Value)[] Options)[] Steps =
    {
        ("Chiều cao của bạn?", new[] { ("Dưới 1m55", 150), ("1m55-1m65", 160), ("1m65-1m75", 170), ("1m75-1m85", 180), ("Trên 1m85", 190) }),
        ("Cân nặng của bạn?", new[] { ("Dưới 50kg", 45), ("50-60kg", 55), ("60-70kg", 65), ("70-80kg", 75), ("Trên 80kg", 85) }),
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
        var opts = options.Select(o => new QuickOption(o.Label, o.Value.ToString())).ToList();
        var optional = step <= LastOptionalStep;
        if (optional) opts.Add(new QuickOption("Bỏ qua", SkipValue.ToString(), Skip: true));
        return new QuickReplyGroup
        {
            Kind = "quiz", Step = step, Title = $"Câu {step}/{Steps.Length}: {title}",
            Options = opts, Note = optional ? BodyPrivacyNote : null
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
            r.Lines.Add("Đăng nhập để làm trắc nghiệm 6 câu, mình sẽ lưu hồ sơ và gợi ý sát với bạn hơn.");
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
        if (step < 1 || step > Steps.Length) return null;
        var options = Steps[step - 1].Options;
        var skipped = step <= LastOptionalStep && answer == SkipValue;   // chỉ câu 1-2 được bỏ qua; các câu khác vẫn phải chọn một đáp án hợp lệ
        (string Label, int Value) chosen = skipped ? ("Bỏ qua", SkipValue) : options.FirstOrDefault(o => o.Value == answer);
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
            case 1: pref.HeightCm = skipped ? null : answer; break;               // bỏ qua thì xóa giá trị cũ (nếu có), không giữ lại số liệu khách không muốn chia sẻ
            case 2: pref.WeightKg = skipped ? null : answer; break;
            case 3: pref.Goals = (SportGoal)answer; break;
            case 4:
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
            case 5: pref.HasJointIssue = answer == 1; break;
            case 6: pref.PrefersTeam = answer == 1; break;
        }
        pref.UpdatedAt = DateTime.Now;

        ChatReply reply;
        if (step < Steps.Length)
        {
            await _db.SaveChangesAsync();
            reply = new ChatReply { Intent = $"onboarding_step{step}", Group = StepGroup(step + 1) };
        }
        else
        {
            // Bước cuối: dữ liệu thật để cá nhân hóa (môn đã chơi từ Bookings, chuỗi từ StreakService)
            var history = await GetHistoryAsync(userId);
            var streak = await _streaks.GetStatsAsync(userId);
            var feedback = await GetLatestFeedbackAsync(userId);
            var lowRated = await GetLowRatedSportsAsync(userId);
            var rec = RecommendSport(pref, history, streak, feedback, lowRated);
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
    private static SportPick BadmintonDoubles(string reason) => new(SportType.Badminton, "Cầu lông đánh đôi (sân trong nhà)", reason, Doubles: true);
    private static SportPick BadmintonSingles(string reason) => new(SportType.Badminton, "Cầu lông đánh đơn", reason);
    private static SportPick Badminton(string reason) => new(SportType.Badminton, "Cầu lông", reason);
    private static SportPick Football5(string reason) => new(SportType.Football, "Bóng đá sân 5", reason, CourtFormat.Five);
    private static SportPick Football7(string reason) => new(SportType.Football, "Bóng đá sân 7", reason, CourtFormat.Seven);
    private static SportPick Football11(string reason) => new(SportType.Football, "Bóng đá sân 11", reason, CourtFormat.Eleven);
    private static SportPick Basketball3x3(string reason) => new(SportType.Basketball, "Bóng rổ 3x3 (nửa sân)", reason, CourtFormat.HalfCourt);
    private static SportPick Basketball5x5(string reason) => new(SportType.Basketball, "Bóng rổ 5x5 (cả sân)", reason, CourtFormat.FullCourt);
    private static SportPick Tennis(string reason) => new(SportType.Tennis, "Tennis", reason);

    // Hạ cấp khi khách thấy quá nặng hoặc bị đau: Bóng đá -> sân 5, Tennis -> Pickleball, Cầu lông đơn -> đôi, Bóng rổ -> 3x3
    private static SportPick Downgrade(SportPick x) => x.Sport switch
    {
        SportType.Football when x.Format != CourtFormat.Five => Football5("Sân nhỏ hơn, nhẹ hơn và mỗi buổi ngắn hơn."),
        SportType.Tennis => Pickleball("Nhẹ hơn Tennis, sân nhỏ và dễ chơi hơn."),
        SportType.Badminton when !x.Doubles => BadmintonDoubles("Đánh đôi nhẹ hơn đánh đơn vì có đồng đội chia sẻ vận động."),
        SportType.Basketball when x.Format != CourtFormat.HalfCourt => Basketball3x3("Nửa sân 3x3 nhẹ hơn chơi cả sân."),
        _ => x
    };

    // Nâng cấp khi khách thấy quá dễ: Pickleball -> Tennis, sân 5 -> 7 (-> 11 nếu nâng cao), cầu lông đôi -> đơn, Bóng rổ -> 5x5
    private static SportPick Upgrade(SportPick x, FitnessLevel level) => x.Sport switch
    {
        SportType.Pickleball => Tennis("Nặng hơn Pickleball, di chuyển nhiều và thử thách hơn."),
        SportType.Football when x.Format == CourtFormat.Five => Football7("Sân lớn hơn, chạy nhiều hơn và thử thách hơn."),
        SportType.Football when x.Format == CourtFormat.Seven && level == FitnessLevel.Advanced => Football11("Sân tiêu chuẩn, cường độ cao hơn."),
        SportType.Football when x.Format == CourtFormat.None => Football7("Sân lớn hơn, chạy nhiều hơn và thử thách hơn."),
        SportType.Badminton when x.Doubles => BadmintonSingles("Đánh đơn vận động nhiều hơn đánh đôi."),
        SportType.Basketball when x.Format != CourtFormat.FullCourt => Basketball5x5("Chơi cả sân 5x5, cường độ cao hơn."),
        _ => x
    };

    // Buổi gợi ý không dài hơn buổi vừa chơi: lấy độ dài mặc định của môn (CourtOptions) nhưng không vượt buổi trước
    private static SportPick WithMinutes(SportPick x, int lastMinutes)
    {
        var d = CourtOptions.DefaultSlotMinutes(x.Sport, x.Format);
        return x with { Minutes = lastMinutes > 0 ? Math.Min(d, lastMinutes) : d };
    }

    public Recommendation RecommendSport(UserPreferences p, IReadOnlyList<BookingHistory> history, UserStats? streak,
        WorkoutFeedbackInfo? feedback = null, IReadOnlyCollection<SportType>? lowRated = null)
    {
        var picks = new List<SportPick>();
        var notes = new List<string>();
        lowRated ??= Array.Empty<SportType>();

        // Phản hồi mức độ gần nhất chỉ có hiệu lực trong FeedbackValidDays ngày
        var fb = feedback != null && (DateTime.Today - feedback.At.Date).Days <= ChatbotPolicy.FeedbackValidDays ? feedback : null;
        var injured = fb?.Level == WorkoutLevel.Injured;
        var tooHard = fb?.Level == WorkoutLevel.TooHard;
        var tooEasy = fb?.Level == WorkoutLevel.TooEasy;
        // Vừa bị đau hoặc chấn thương thì tạm tính như khớp yếu (chỉ trong phép tính này, không ghi vào hồ sơ)
        var joint = p.HasJointIssue || injured;
        var beginner = p.FitnessLevel is FitnessLevel.Never or FitnessLevel.Beginner;

        // --- Luật theo thể trạng (nghiệp vụ chốt). Luật đầu tiên khớp sẽ quyết định danh sách ---
        if (joint)
        {
            // Khớp yếu: chỉ môn nhẹ, sân nhỏ. Tuyệt đối không gợi ý Bóng đá sân 11 và Bóng rổ 5x5
            picks.Add(Pickleball("Nhẹ nhàng, sân nhỏ, ít va chạm và ít phải bật nhảy."));
            picks.Add(BadmintonDoubles("Đánh đôi trong nhà, cường độ vừa, ít va chạm."));
            if (p.HasJointIssue) notes.Add("Nếu khớp đang đau, hãy hỏi ý kiến bác sĩ trước khi tập nhé.");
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

        // --- Luật theo chỉ số cơ thể (BMI châu Á + chiều cao). Đặt sau luật khớp yếu, trước luật mục tiêu ---
        // Khách bỏ qua chiều cao/cân nặng (null) thì bmi = null, các điều kiện bên dưới đều sai và mọi luật cũ chạy y nguyên.
        var bmi = CalcBmi(p.HeightCm, p.WeightKg);
        var overweight = bmi >= ChatbotPolicy.BmiOverweight;      // so sánh với double? null cho kết quả false
        var underweight = bmi < ChatbotPolicy.BmiUnderweight;
        if (!joint)   // khớp yếu đã có danh sách môn nhẹ ở trên nên không thêm nữa
        {
            if (overweight)
            {
                // Thừa cân: bỏ các môn nặng khớp (Tennis, Bóng đá sân 11, Bóng rổ cả sân), đưa môn ít tạp khớp lên đầu
                picks.RemoveAll(x => x.Sport == SportType.Tennis
                                  || (x.Sport == SportType.Football && x.Format == CourtFormat.Eleven)
                                  || (x.Sport == SportType.Basketball && x.Format == CourtFormat.FullCourt));
                PutFirst(picks, Pickleball("Cường độ vừa, sân nhỏ, ít bật nhảy nên nhẹ cho khớp."),
                                BadmintonDoubles("Đánh đôi trong nhà, cường độ vừa, ít va chạm."));
            }
            else if (underweight)
                PutFirst(picks, Badminton("Cường độ vừa, linh hoạt, không đòi hỏi quá nhiều sức."),
                                Pickleball("Dễ chơi, sân nhỏ, hợp để xây dần thể lực."));

            // Người thấp từ ShortCm trở xuống: sân nhỏ, môn linh hoạt. Người cao từ TallCm: thêm môn lợi thế sải tay (chỉ khi không bị ràng buộc khớp)
            if (p.HeightCm <= ChatbotPolicy.ShortCm)
                PutFirst(picks, Badminton("Linh hoạt, di chuyển nhanh, hợp với người nhỏ gọn."),
                                Pickleball("Sân nhỏ, dễ kiểm soát, không đòi hỏi tầm với."));
            else if (p.HeightCm >= ChatbotPolicy.TallCm && !overweight)
            {
                var tall = p.PrefersTeam
                    ? Basketball3x3("Chiều cao là lợi thế khi tranh bóng và ném rổ.")
                    : Tennis("Sải tay dài là lợi thế ở cú giao bóng và khi ra lưới.");
                if (picks.All(x => x.Sport != tall.Sport)) picks.Insert(Math.Min(1, picks.Count), tall);   // vào vị trí thứ hai để không đẩy mất môn chính
            }
        }
        if (overweight && !joint)
            notes.Add("Với thể trạng hiện tại, môn nhẹ nhàng ít va chạm sẽ an toàn cho khớp hơn, duy trì đều để cải thiện sức bền nhé.");
        else if (underweight)
            notes.Add("Bạn nhớ ăn đủ bữa và bổ sung năng lượng sau buổi tập nhé.");

        // --- Luật theo mục tiêu: bổ sung khi chưa đủ 2 môn (không áp dụng khi có vấn đề khớp) ---
        if (!joint && picks.Count < 2)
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

        // --- Cá nhân hóa từ lịch sử đặt sân: môn đã chơi từ 3 lần trở lên được đưa lên đầu (trừ môn khách từng chấm thấp) ---
        var fav = history.Where(h => h.PlayCount >= FavoriteMinPlays && !lowRated.Contains(h.Sport)
                                  && (!joint || h.Sport is SportType.Pickleball or SportType.Badminton))   // vẫn giữ luật an toàn cho khớp yếu
                         .OrderByDescending(h => h.PlayCount).FirstOrDefault();
        if (fav != null)
        {
            picks.RemoveAll(x => x.Sport == fav.Sport);
            picks.Insert(0, new SportPick(fav.Sport, fav.Sport.Meta().Label, $"Bạn đã chơi {fav.PlayCount} lần rồi, quen tay nên dễ duy trì nhất."));
        }

        // --- Vòng phản hồi: điều chỉnh theo mức độ buổi chơi gần nhất ---
        if (injured || tooHard)
        {
            picks = picks.Select(Downgrade).ToList();
            notes.Add(injured
                ? "Lần trước bạn báo đau mỏi hoặc chấn thương nên mình ưu tiên môn nhẹ. Nếu còn đau, hãy hỏi nhân viên sân."
                : "Lần trước bạn thấy hơi nặng, tôi gợi ý môn nhẹ hơn nhé.");
        }
        else if (tooEasy && !joint)   // đang có vấn đề khớp thì không nâng cấp
        {
            picks = picks.Select(x => Upgrade(x, p.FitnessLevel)).ToList();
            notes.Add("Bạn thấy quá dễ, thử môn nặng hơn không?");
        }
        picks = picks.GroupBy(x => (x.Sport, x.Format, x.Doubles)).Select(g => g.First()).ToList();   // hạ cấp có thể làm hai môn trùng nhau
        if (injured || tooHard) picks = picks.Select(x => WithMinutes(x, fb!.Minutes)).ToList();

        // --- Môn khách từng chấm dưới 3 sao (trung bình) thì giảm ưu tiên: xếp xuống sau ---
        if (picks.Any(x => lowRated.Contains(x.Sport)))
        {
            picks = picks.OrderBy(x => lowRated.Contains(x.Sport) ? 1 : 0).ToList();   // OrderBy ổn định nên thứ tự cũ được giữ
            var names = picks.Where(x => lowRated.Contains(x.Sport)).Select(x => x.Sport.Meta().Label).Distinct();
            notes.Add($"Bạn từng đánh giá {string.Join(", ", names)} dưới {ChatbotPolicy.LowRatingBelow} sao nên mình xếp môn này sau.");
        }
        if (picks.Count > 2) picks = picks.Take(2).ToList();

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

        return new Recommendation(picks, notes);
    }

    // Đưa các môn lên đầu danh sách theo đúng thứ tự truyền vào; môn cùng loại đã có trước đó bị thay (không trùng)
    private static void PutFirst(List<SportPick> picks, params SportPick[] first)
    {
        picks.RemoveAll(x => first.Any(f => f.Sport == x.Sport));
        picks.InsertRange(0, first);
    }

    // BMI = cân nặng (kg) / chiều cao (m)^2. Thiếu một trong hai số (khách bỏ qua) thì trả null
    public static double? CalcBmi(int? heightCm, decimal? weightKg)
    {
        if (!heightCm.HasValue || !weightKg.HasValue || heightCm <= 0 || weightKg <= 0) return null;
        var m = heightCm.Value / 100.0;
        return (double)weightKg.Value / (m * m);
    }

    // Phản hồi mức độ gần nhất (theo giờ kết thúc buổi chơi). Việc còn hiệu lực hay không do RecommendSport quyết định
    private async Task<WorkoutFeedbackInfo?> GetLatestFeedbackAsync(string userId)
    {
        var row = await _db.WorkoutFeedback.AsNoTracking()
            .Where(f => f.UserId == userId)
            .OrderByDescending(f => f.Booking!.EndTime)
            .Select(f => new { f.Level, f.Booking!.StartTime, f.Booking.EndTime })
            .FirstOrDefaultAsync();
        return row == null ? null : new WorkoutFeedbackInfo(row.Level, (int)(row.EndTime - row.StartTime).TotalMinutes, row.EndTime);
    }

    // Các môn mà điểm đánh giá sân trung bình của chính khách thấp hơn LowRatingBelow (dữ liệu thật từ bảng Reviews)
    private async Task<List<SportType>> GetLowRatedSportsAsync(string userId)
    {
        var rows = await (from rv in _db.Reviews.AsNoTracking()
                          where rv.CustomerId == userId
                          join c in _db.Courts on rv.CourtId equals c.Id
                          group rv by c.SportType into g
                          select new { Sport = g.Key, Avg = g.Average(x => x.Rating) }).ToListAsync();
        return rows.Where(x => x.Avg < ChatbotPolicy.LowRatingBelow).Select(x => x.Sport).ToList();
    }

    // ================= 7. Nhắc quay lại khi đứt chuỗi (re-engagement) =================
    private static bool IsHeavy(SportType s) => s is SportType.Football or SportType.Basketball;

    // Chuỗi đã đứt (ngày chơi gần nhất cách quá MaxGapDays), từng chơi, và chưa có lịch sắp tới thì mới nhắc
    public async Task<bool> ShouldNudgeAsync(string userId)
    {
        var stats = await _streaks.GetStatsAsync(userId);
        if (stats.TotalBookings <= 0 || stats.LastBookingDate == null) return false;
        if ((DateTime.Today - stats.LastBookingDate.Value.Date).Days <= StreakPolicy.MaxGapDays) return false;

        var now = DateTime.Now;
        return !await _db.Bookings.AnyAsync(b => b.CustomerId == userId && b.Status == BookingStatus.Confirmed && b.StartTime > now);
    }

    // Môn chơi nhiều nhất là môn nặng (hoặc vừa phản hồi quá nặng/đau) thì gợi ý môn nhẹ để dễ quay lại; còn lại thì giữ môn quen
    public async Task<ChatReply> ComebackAsync(string userId)
    {
        var history = await GetHistoryAsync(userId);
        var top = history.OrderByDescending(h => h.PlayCount).FirstOrDefault();
        var fb = await GetLatestFeedbackAsync(userId);
        var recentHard = fb != null && (DateTime.Today - fb.At.Date).Days <= ChatbotPolicy.FeedbackValidDays
                         && fb.Level is WorkoutLevel.TooHard or WorkoutLevel.Injured;

        var r = new ChatReply { Intent = "comeback" };
        var picks = new List<SportPick>();
        var notes = new List<string>();

        if (top == null || IsHeavy(top.Sport) || recentHard)
        {
            r.Lines.Add(top != null && IsHeavy(top.Sport)
                ? $"Bạn chơi {top.Sport.Meta().Label} nhiều nhất ({top.PlayCount} lần). Sau thời gian nghỉ, mình gợi ý môn nhẹ hơn để dễ quay lại:"
                : "Để dễ quay lại, mình gợi ý môn nhẹ nhàng:");
            picks.Add(Pickleball("Nhẹ nhàng, sân nhỏ, dễ làm nóng lại cơ thể."));
            picks.Add(BadmintonDoubles("Đánh đôi trong nhà, cường độ vừa, có bạn chơi cùng."));
            if (top != null && IsHeavy(top.Sport)) notes.Add($"Khi lấy lại phong độ, bạn quay lại {top.Sport.Meta().Label} sẽ dễ hơn nhiều.");
        }
        else
        {
            r.Lines.Add($"Bạn chơi {top.Sport.Meta().Label} nhiều nhất ({top.PlayCount} lần). Quay lại với môn quen là dễ nhất:");
            picks.Add(new SportPick(top.Sport, top.Sport.Meta().Label, "Môn quen tay của bạn."));
            notes.Add("Chỉ cần ra sân 1 buổi là bạn đã bắt đầu lại chuỗi 🔥");
        }

        await AppendRecommendationAsync(r, new Recommendation(picks, notes));
        await LogBotAsync(userId, r, "👋 Gợi ý môn để quay lại");
        return r;
    }

    // Ghi các môn gợi ý, link đặt sân, sân được đánh giá cao nhất (từ bảng Reviews) và các lời nhắn vào tin nhắn
    private async Task AppendRecommendationAsync(ChatReply r, Recommendation rec)
    {
        foreach (var pick in rec.Picks)
        {
            r.Lines.Add($"• {pick.Label}: {pick.Reason}" + (pick.Minutes != null ? $" (nên chọn khung {pick.Minutes} phút)" : ""));
            r.Links.Add(new ChatLink($"Đặt sân {pick.Sport.Meta().Label} →", $"~/Courts?sport={pick.Sport}"));

            var top = await TopRatedCourtAsync(pick.Sport);
            if (top != null && top.Value.Avg >= ChatbotPolicy.LowRatingBelow) r.Links.Add(new ChatLink($"⭐ {top.Value.Name} ({top.Value.Avg:0.0}/5, {top.Value.Count} đánh giá)", $"~/Courts/Details/{top.Value.Id}"));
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
