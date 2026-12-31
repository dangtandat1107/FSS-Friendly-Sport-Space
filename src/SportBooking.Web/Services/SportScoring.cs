using SportBooking.Web.Extensions;
using SportBooking.Web.Models;
using SportBooking.Web.ViewModels;
namespace SportBooking.Web.Services;

// Chấm điểm môn thể thao cho trợ lý FSS. Luật viết tay, không gọi LLM hay dịch vụ ngoài.
//   điểm(môn) = tổng [trọng số của chiều x điểm 0-10 của câu trả lời] + cộng/trừ theo chấn thương, thể trạng, lịch sử, đánh giá
// Mỗi chiều chỉ góp một phần điểm nên không câu trả lời nào tự quyết định môn. Riêng an toàn thì loại hẳn: xem Unsafe.
// Chỉnh gợi ý chỉ cần sửa các bảng số dưới đây. Thứ tự cột: Cầu lông, Bóng đá, Tennis, Pickleball, Bóng rổ (đúng thứ tự enum SportType).
public static class SportScoring
{
    public const double PartyWeight = 3, IntensityWeight = 2, BudgetWeight = 1.5, GoalWeight = 1.5, TimeWeight = 0.75, FrequencyWeight = 0.5;
    private const int GoodScore = 7;             // từ mức này trở lên thì chiều đó được nêu trong lý do
    private const int FavoriteMinPlays = 3;      // chơi từ 3 lần trở lên thì coi là môn quen

    //                                                             CL  BĐ  TN  PB  BR
    private static readonly Dictionary<int, int[]> Party = new()
    {
        [1]  = new[] {  6,  1,  7,  5,  7 },
        [2]  = new[] { 10,  0,  9,  5,  4 },
        [4]  = new[] {  7,  2,  5, 10,  7 },     // 3-5 người
        [8]  = new[] {  2, 10,  1,  3,  7 },     // 6-10 người
        [12] = new[] {  1, 10,  0,  2,  6 },     // trên 10 người
    };
    private static readonly Dictionary<IntensityLevel, int[]> Intensity = new()
    {
        [IntensityLevel.Light]  = new[] { 6, 2, 3, 10,  3 },
        [IntensityLevel.Medium] = new[] { 9, 7, 7,  7,  7 },
        [IntensityLevel.High]   = new[] { 6, 9, 9,  1, 10 },
    };
    // Theo giá sân thật trong FSS: cầu lông 150-220k, pickleball 150-200k, bóng rổ 150-250k, tennis 200-300k, bóng đá 350k-1,5 triệu
    private static readonly Dictionary<BudgetLevel, int[]> Budget = new()
    {
        [BudgetLevel.Under200]    = new[] { 9,  0,  3, 9, 8 },
        [BudgetLevel.From200To350] = new[] { 6,  2, 10, 5, 8 },
        [BudgetLevel.From350To700] = new[] { 3, 10,  6, 3, 5 },
        [BudgetLevel.Over700]     = new[] { 2, 10,  5, 2, 4 },
    };
    private static readonly Dictionary<SportGoal, int[]> Goal = new()
    {
        [SportGoal.LoseWeight]     = new[] { 7, 8, 7, 5, 8 },
        [SportGoal.Endurance]      = new[] { 6, 9, 8, 3, 8 },
        [SportGoal.FunWithFriends] = new[] { 7, 8, 3, 8, 7 },
        [SportGoal.Competition]    = new[] { 8, 7, 9, 5, 7 },
    };
    private static readonly Dictionary<FreeTimeSlot, int[]> Time = new()
    {
        [FreeTimeSlot.Morning] = new[] { 6, 6, 8, 8, 6 },
        [FreeTimeSlot.Noon]    = new[] { 9, 1, 3, 5, 4 },     // trưa nắng: ưu tiên môn có sân trong nhà
        [FreeTimeSlot.Evening] = new[] { 7, 9, 6, 7, 8 },
    };
    private static readonly Dictionary<TrainingFrequency, int[]> Frequency = new()
    {
        [TrainingFrequency.OnceWeek]     = new[] { 6, 8, 5, 7, 6 },
        [TrainingFrequency.TwoThreeWeek] = new[] { 8, 6, 7, 7, 7 },
        [TrainingFrequency.Daily]        = new[] { 7, 3, 6, 8, 5 },
    };
    // Cộng trừ thẳng vào điểm. Môn nằm trong Unsafe đã bị loại nên để 0
    private static readonly Dictionary<InjuryArea, int[]> InjuryPoints = new()
    {
        [InjuryArea.None]     = new[] {  0, 0, 0,  0, 0 },
        [InjuryArea.Knee]     = new[] { -8, 0, 0, -2, 0 },
        [InjuryArea.Ankle]    = new[] { -9, 0, 0, -3, 0 },
        [InjuryArea.Shoulder] = new[] { -4, 0, 0, -5, 0 },    // cầu và vợt cầu lông rất nhẹ, tay cầm nhẹ hơn vợt pickleball
    };

    // Luật an toàn: môn không nên chơi khi đang yếu ở vùng đó thì không bao giờ được gợi ý, dù điểm cao tới đâu
    public static bool Unsafe(SportType s, InjuryArea injury) => injury switch
    {
        InjuryArea.Knee or InjuryArea.Ankle => s is SportType.Football or SportType.Basketball or SportType.Tennis,
        InjuryArea.Shoulder => s is SportType.Tennis or SportType.Basketball,
        _ => false
    };

    // Dữ liệu ngoài hồ sơ. Shift: buổi trước quá nặng thì hạ cường độ một bậc (-1), quá dễ thì nâng một bậc (+1)
    public record Extras(IReadOnlyList<BookingHistory> History, IReadOnlyCollection<SportType> LowRated, int Shift = 0, bool Injured = false);

    public record Ranked(SportType Sport, int Percent, string Reason, bool Favorite);

    public static InjuryArea EffectiveInjury(UserPreferences p, bool injured)
    {
        if (p.Injury is { } a && a != InjuryArea.None) return a;
        // Hồ sơ cũ chỉ lưu "có vấn đề khớp", hoặc khách vừa báo đau sau buổi chơi gần nhất: tính như yếu đầu gối
        return injured || (p.Injury == null && p.HasJointIssue) ? InjuryArea.Knee : InjuryArea.None;
    }

    public static IntensityLevel? EffectiveIntensity(UserPreferences p, int shift) =>
        p.Intensity == null ? (shift < 0 ? IntensityLevel.Light : null)
            : (IntensityLevel)Math.Clamp((int)p.Intensity.Value + shift, (int)IntensityLevel.Light, (int)IntensityLevel.High);

    /// <summary>Xếp hạng các môn từ hợp nhất đến ít hợp nhất, đã loại môn không an toàn.</summary>
    public static List<Ranked> Rank(UserPreferences p, Extras x)
    {
        var injury = EffectiveInjury(p, x.Injured);
        var intensity = EffectiveIntensity(p, x.Shift);
        var bmi = ChatbotService.CalcBmi(p.HeightCm, p.WeightKg);

        // Các chiều đã có câu trả lời: trọng số, bảng điểm, câu lý do. Chiều chưa trả lời (null) thì bỏ qua
        var dims = new List<(double Weight, int[] Scores, string Reason)>
        {
            (GoalWeight, Goal[p.Goals], p.Goals switch
            {
                SportGoal.LoseWeight => "đốt nhiều năng lượng để giảm cân", SportGoal.Endurance => "rèn sức bền tốt",
                SportGoal.Competition => "hợp để thi đấu nhẹ", _ => "vui khi chơi cùng bạn bè"
            })
        };
        if (Frequency.TryGetValue(p.Frequency, out var f)) dims.Add((FrequencyWeight, f, p.Frequency switch
        {
            TrainingFrequency.Daily => "tập hằng ngày vẫn không quá tải", TrainingFrequency.TwoThreeWeek => "dễ duy trì 2-3 buổi mỗi tuần", _ => "mỗi tuần một buổi là đủ vui"
        }));
        if (p.PartySize is { } n && Party.TryGetValue(n, out var ps)) dims.Add((PartyWeight, ps, n switch
        {
            1 => "đi một mình vẫn chơi được", 2 => "vừa đúng cho 2 người", 4 => "hợp nhóm 3-5 người", 8 => "chơi nhóm đông 6-10 người", _ => "đủ chỗ cho nhóm trên 10 người"
        }));
        if (intensity is { } i) dims.Add((IntensityWeight, Intensity[i], "cường độ " + i.DisplayName().ToLower()));
        if (p.Budget is { } b) dims.Add((BudgetWeight, Budget[b], $"giá sân hợp mức {b.DisplayName().ToLower()} mỗi giờ"));
        if (p.FreeTime is { } t) dims.Add((TimeWeight, Time[t], t == FreeTimeSlot.Noon ? "có sân trong nhà nên chơi trưa không nắng" : $"hợp chơi {t.DisplayName().ToLower()}"));

        var max = dims.Sum(d => d.Weight * 10);
        return SportInfo.All.Where(s => !Unsafe(s, injury)).Select(s =>
        {
            var c = (int)s;
            var fav = x.History.FirstOrDefault(h => h.Sport == s)?.PlayCount ?? 0;
            var low = x.LowRated.Contains(s);
            var isFav = fav >= FavoriteMinPlays && !low;
            var score = dims.Sum(d => d.Weight * d.Scores[c]) + InjuryPoints[injury][c] + BodyPoints(s, p.HeightCm, bmi)
                        + (isFav ? 6 : 0) - (low ? 12 : 0);

            // Lý do: tối đa 3 chiều góp nhiều điểm nhất cho môn này
            var why = dims.Where(d => d.Scores[c] >= GoodScore).OrderByDescending(d => d.Weight * d.Scores[c]).Take(3).Select(d => d.Reason).ToList();
            if (injury != InjuryArea.None && why.Count > 0) why[^1] = InjuryReason(s, injury);
            var reason = why.Count > 0 ? "phù hợp vì " + string.Join(", ", why) + "." : "cân bằng nhất giữa các lựa chọn của bạn.";
            if (isFav) reason += $" Bạn cũng đã chơi {fav} lần rồi.";
            return (Score: score, Item: new Ranked(s, (int)Math.Clamp(Math.Round(score / max * 100), 1, 99), reason, isFav));
        }).OrderByDescending(r => r.Score).ThenBy(r => r.Item.Sport).Select(r => r.Item).ToList();
    }

    // Thể trạng chỉ cộng trừ nhẹ. Khách bỏ qua chiều cao, cân nặng thì không ảnh hưởng gì
    private static double BodyPoints(SportType s, int? height, double? bmi)
    {
        double v = 0;
        if (bmi >= ChatbotPolicy.BmiOverweight) v += s switch { SportType.Pickleball => 4, SportType.Badminton => 2, SportType.Football => -4, _ => -8 };
        else if (bmi < ChatbotPolicy.BmiUnderweight) v += s is SportType.Badminton or SportType.Pickleball ? 3 : 0;
        if (height >= ChatbotPolicy.TallCm) v += s switch { SportType.Basketball => 5, SportType.Tennis => 3, _ => 0 };
        else if (height <= ChatbotPolicy.ShortCm) v += s is SportType.Badminton or SportType.Pickleball ? 3 : 0;
        return v;
    }

    private static string InjuryReason(SportType s, InjuryArea a) => a switch
    {
        InjuryArea.Shoulder => s == SportType.Football ? "hầu như không dùng tới vai" : "vợt nhẹ, ít dồn lực lên vai",
        InjuryArea.Ankle => "sân nhỏ, ít xoay cổ chân",
        _ => "ít chạy và ít bật nhảy, nhẹ cho đầu gối"
    };

    // Thể thức hợp với số người và cường độ
    public static SportPick ToPick(Ranked r, UserPreferences p, IntensityLevel? intensity, string role)
    {
        var (n, high) = (p.PartySize, intensity == IntensityLevel.High);
        var (label, format, doubles) = r.Sport switch
        {
            SportType.Football when n >= 12 && high && p.FitnessLevel == FitnessLevel.Advanced => ("Bóng đá sân 11", CourtFormat.Eleven, false),
            SportType.Football when n >= 12 => ("Bóng đá sân 7", CourtFormat.Seven, false),
            SportType.Football => ("Bóng đá sân 5", CourtFormat.Five, false),
            SportType.Basketball when n >= 8 && high => ("Bóng rổ 5x5 (cả sân)", CourtFormat.FullCourt, false),
            SportType.Basketball => ("Bóng rổ 3x3 (nửa sân)", CourtFormat.HalfCourt, false),
            SportType.Badminton when n >= 4 => ("Cầu lông đánh đôi", CourtFormat.None, true),
            _ => (r.Sport.Meta().Label, CourtFormat.None, false)
        };
        return new SportPick(r.Sport, label, r.Reason, format, doubles, Role: $"{role} ({r.Percent}% phù hợp)");
    }
}
