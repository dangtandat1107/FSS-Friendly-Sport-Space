using System.Text;
using Microsoft.EntityFrameworkCore;
using SportBooking.Web.Data;
using SportBooking.Web.Extensions;
using SportBooking.Web.Models;
using SportBooking.Web.ViewModels;
namespace SportBooking.Web.Services;

// Rule-based recommendation engine (expert system): không gọi LLM hay API bên ngoài.
// Ba phần: (1) nhận diện ý định bằng từ khóa tiếng Việt, (2) trắc nghiệm nhanh, (3) chấm điểm môn thể thao (SportScoring.cs).
// Từ khóa và lời thoại nằm trong file này; trọng số và bảng điểm nằm trong SportScoring.cs.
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
                $"Chào mừng bạn đến với thể thao! Mình hỏi nhanh {Steps.Length} câu để gợi ý môn phù hợp nhé."),
            "onboarding_returning" => await StartOnboardingAsync(userId, intent, FitnessLevel.Beginner,
                $"Quay lại luyện tập là một khởi đầu rất tốt! Mình hỏi nhanh {Steps.Length} câu để chọn môn vừa sức cho bạn nhé."),
            "gentle" => await StartOnboardingAsync(userId, intent, FitnessLevel.Beginner,
                $"Mình sẽ ưu tiên các môn nhẹ nhàng, ít va chạm. Trả lời nhanh {Steps.Length} câu để mình gợi ý chính xác hơn nhé."),
            "reevaluate" => await StartOnboardingAsync(userId, intent, FitnessLevel.Beginner,
                $"Cảm ơn bạn đã cho mình biết. Mình hỏi lại {Steps.Length} câu để gợi ý môn khác phù hợp hơn nhé."),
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
        r.Links.Add(new ChatLink("Gọi 115", "tel:115"));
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

    // ================= 5. Trắc nghiệm onboarding =================
    // Câu 1-2 (chiều cao, cân nặng) không bắt buộc: khách bấm "Bỏ qua" (answer = SkipValue) thì lưu null. Giá trị của nút là số giữa của khoảng
    // (1m55-1m65 -> 160 cm; 60-70kg -> 65 kg), hai đầu lấy 150/190 cm và 45/85 kg. Không hỏi tuổi, giới tính hay bệnh nền.
    private const int SkipValue = -1;
    private const int LastOptionalStep = 2;
    private const string BodyPrivacyNote = "Chiều cao và cân nặng chỉ dùng để gợi ý môn phù hợp, không hiển thị công khai.";

    private static readonly (string Title, (string Label, int Value)[] Options)[] Steps =
    {
        ("Chiều cao của bạn?", new[] { ("Dưới 1m55", 150), ("1m55-1m65", 160), ("1m65-1m75", 170), ("1m75-1m85", 180), ("Trên 1m85", 190) }),
        ("Cân nặng của bạn?", new[] { ("Dưới 50kg", 45), ("50-60kg", 55), ("60-70kg", 65), ("70-80kg", 75), ("Trên 80kg", 85) }),
        ("Bạn chơi để làm gì?", new[] { ("Giảm cân", (int)SportGoal.LoseWeight), ("Tăng sức bền", (int)SportGoal.Endurance),
                                        ("Vui cùng nhóm", (int)SportGoal.FunWithFriends), ("Thi đấu nhẹ", (int)SportGoal.Competition) }),
        ("Bạn tập mấy lần/tuần?", new[] { ("1 lần", (int)TrainingFrequency.OnceWeek), ("2-3 lần", (int)TrainingFrequency.TwoThreeWeek),
                                         ("Hàng ngày", (int)TrainingFrequency.Daily) }),
        ("Có mấy người chơi, tính cả bạn?", new[] { ("1 mình", 1), ("2 người", 2), ("3-5 người", 4), ("6-10 người", 8), ("Trên 10 người", 12) }),
        ("Ngân sách thuê sân mỗi giờ (cả nhóm)?", Options<BudgetLevel>()),
        ("Bạn muốn vận động mức nào?", Options<IntensityLevel>()),
        ("Bạn có chấn thương cũ hoặc chỗ nào hay đau không?", Options<InjuryArea>()),
        ("Bạn thường rảnh lúc nào?", Options<FreeTimeSlot>())
    };

    // Nút trả lời lấy từ enum: nhãn là Display Name, giá trị là số nguyên của enum
    private static (string Label, int Value)[] Options<T>() where T : struct, Enum =>
        Enum.GetValues<T>().Select(v => (v.DisplayName(), Convert.ToInt32(v))).ToArray();

    private static QuickReplyGroup StepGroup(int step)
    {
        var (title, options) = Steps[step - 1];
        var opts = options.Select(o => new QuickOption(o.Label, o.Value.ToString())).ToList();
        var optional = step <= LastOptionalStep;
        if (optional) opts.Add(new QuickOption("Bỏ qua", SkipValue.ToString(), Skip: true));
        return new QuickReplyGroup
        {
            Kind = "step", Step = step, Title = $"Câu {step}/{Steps.Length}: {title}",
            Options = opts, Note = optional ? BodyPrivacyNote : null
        };
    }

    private async Task<ChatReply> StartOnboardingAsync(string? userId, string intent, FitnessLevel entryLevel, string intro)
    {
        var r = new ChatReply();
        r.Lines.Add(intro);

        // Khách chưa đăng nhập: không lưu được hồ sơ nên không làm trắc nghiệm, chỉ gợi ý nhanh và mời đăng nhập
        if (userId == null)
        {
            // Gợi ý theo số người đi cùng, tính bằng đúng bộ chấm điểm nên không phải lúc nào cũng ra một môn
            r.Lines.Clear();
            r.Lines.Add("Môn hợp với bạn còn tùy đi mấy người và muốn chơi nặng hay nhẹ. Gợi ý nhanh:");
            var gentle = intent == "gentle";
            foreach (var (who, size, budget) in new[] { ("2 người", 2, BudgetLevel.Under200), ("Nhóm 3-5 người", 4, BudgetLevel.Under200), ("Nhóm 6-10 người", 8, BudgetLevel.From350To700) })
            {
                var guest = new UserPreferences
                {
                    FitnessLevel = entryLevel, Goals = SportGoal.FunWithFriends, PartySize = size, Budget = budget,
                    Intensity = gentle || size == 4 ? IntensityLevel.Light : IntensityLevel.Medium
                };
                var pick = RecommendSport(guest, Array.Empty<BookingHistory>(), null).Picks[0];
                r.Lines.Add($"• {who}: {pick.Label}");
                r.Links.Add(new ChatLink($"Đặt sân {pick.Sport.Meta().Label} →", $"~/Courts?sport={pick.Sport}"));
            }
            r.Lines.Add($"Đăng nhập để làm trắc nghiệm {Steps.Length} câu, mình sẽ chấm điểm từng môn theo đúng hồ sơ của bạn.");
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
            // Hai cột cũ HasJointIssue, PrefersTeam vẫn được ghi, suy ra từ câu trả lời chi tiết hơn
            case 5: pref.PartySize = answer; pref.PrefersTeam = answer >= 4; break;
            case 6: pref.Budget = (BudgetLevel)answer; break;
            case 7: pref.Intensity = (IntensityLevel)answer; break;
            case 8: pref.Injury = (InjuryArea)answer; pref.HasJointIssue = pref.Injury != InjuryArea.None; break;
            case 9: pref.FreeTime = (FreeTimeSlot)answer; break;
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
            reply.Lines.Add("Mình đã chấm điểm 5 môn theo câu trả lời của bạn:");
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
    private const int HotStreakDays = 7;

    private static SportPick Pickleball(string reason) => new(SportType.Pickleball, "Pickleball", reason);
    private static SportPick BadmintonDoubles(string reason) => new(SportType.Badminton, "Cầu lông đánh đôi (sân trong nhà)", reason, Doubles: true);

    // Buổi gợi ý không dài hơn buổi vừa chơi: lấy độ dài mặc định của môn (CourtOptions) nhưng không vượt buổi trước
    private static SportPick WithMinutes(SportPick x, int lastMinutes)
    {
        var d = CourtOptions.DefaultSlotMinutes(x.Sport, x.Format);
        return x with { Minutes = lastMinutes > 0 ? Math.Min(d, lastMinutes) : d };
    }

    // Chấm điểm cả 5 môn (SportScoring), lấy môn cao nhất làm gợi ý chính và môn kế tiếp làm gợi ý phụ
    public Recommendation RecommendSport(UserPreferences p, IReadOnlyList<BookingHistory> history, UserStats? streak,
        WorkoutFeedbackInfo? feedback = null, IReadOnlyCollection<SportType>? lowRated = null)
    {
        var notes = new List<string>();
        lowRated ??= Array.Empty<SportType>();

        // Phản hồi mức độ gần nhất chỉ có hiệu lực trong FeedbackValidDays ngày
        var fb = feedback != null && (DateTime.Today - feedback.At.Date).Days <= ChatbotPolicy.FeedbackValidDays ? feedback : null;
        var injured = fb?.Level == WorkoutLevel.Injured;
        var tooHard = fb?.Level == WorkoutLevel.TooHard;
        var injury = SportScoring.EffectiveInjury(p, injured);
        var tooEasy = fb?.Level == WorkoutLevel.TooEasy && injury == InjuryArea.None;   // đang có chỗ đau thì không nâng cường độ
        var shift = injured || tooHard ? -1 : tooEasy ? 1 : 0;

        var ranked = SportScoring.Rank(p, new SportScoring.Extras(history, lowRated, shift, injured));
        var intensity = SportScoring.EffectiveIntensity(p, shift);
        var picks = ranked.Take(2).Select((r, i) => SportScoring.ToPick(r, p, intensity, i == 0 ? "Gợi ý chính" : "Gợi ý phụ")).ToList();
        if (injured || tooHard) picks = picks.Select(x => WithMinutes(x, fb!.Minutes)).ToList();

        // --- Lời nhắn đi kèm ---
        if (injury != InjuryArea.None)
        {
            var skipped = SportInfo.All.Where(s => SportScoring.Unsafe(s, injury)).Select(s => s.Meta().Label);
            var area = injury switch { InjuryArea.Shoulder => "vai", InjuryArea.Ankle => "cổ chân", _ => "đầu gối" };
            notes.Add($"Vì {area} của bạn đang yếu, mình đã bỏ {string.Join(", ", skipped)} khỏi danh sách. Nếu còn đau, hãy hỏi ý kiến bác sĩ trước khi tập nhé.");
        }
        var bmi = CalcBmi(p.HeightCm, p.WeightKg);
        if (bmi >= ChatbotPolicy.BmiOverweight && injury == InjuryArea.None)
            notes.Add("Với thể trạng hiện tại, bạn nên khởi động kỹ và tăng cường độ từ từ để an toàn cho khớp nhé.");
        else if (bmi < ChatbotPolicy.BmiUnderweight)
            notes.Add("Bạn nhớ ăn đủ bữa và bổ sung năng lượng sau buổi tập nhé.");
        if (injured) notes.Add("Lần trước bạn báo đau mỏi hoặc chấn thương nên mình ưu tiên môn nhẹ. Nếu còn đau, hãy hỏi nhân viên sân.");
        else if (tooHard) notes.Add("Lần trước bạn thấy hơi nặng nên mình hạ cường độ một bậc khi chấm điểm.");
        else if (tooEasy) notes.Add("Lần trước bạn thấy quá dễ nên mình nâng cường độ một bậc khi chấm điểm.");
        if (lowRated.Count > 0)
            notes.Add($"Bạn từng đánh giá {string.Join(", ", lowRated.Select(s => s.Meta().Label))} dưới {ChatbotPolicy.LowRatingBelow} sao nên môn này bị trừ điểm.");

        // --- Cá nhân hóa theo chuỗi tập luyện ---
        if (streak != null)
        {
            if (streak.CurrentStreak >= HotStreakDays)
                notes.Add($"🔥 Bạn đang giữ chuỗi {streak.CurrentStreak} ngày, duy trì nhé!");
            else if (streak.LastBookingDate != null && (DateTime.Today - streak.LastBookingDate.Value.Date).Days > StreakPolicy.MaxGapDays)
                notes.Add("💪 Đã vài ngày bạn chưa ra sân, không sao cả! Buổi đầu quay lại cứ chơi nhẹ và chọn khung ngắn nhé.");
        }
        return new Recommendation(picks, notes);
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
            r.Lines.Add((pick.Role == null ? "• " : $"• {pick.Role}: ") + $"{pick.Label}, {char.ToLower(pick.Reason[0])}{pick.Reason[1..]}" + (pick.Minutes != null ? $" (nên chọn khung {pick.Minutes} phút)" : ""));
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
