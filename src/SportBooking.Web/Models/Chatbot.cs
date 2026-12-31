using System.ComponentModel.DataAnnotations;
namespace SportBooking.Web.Models;

// ---------- Trợ lý AI tư vấn chọn môn (Rule-based recommendation engine / expert system) ----------
// Không đổi thứ tự hoặc xóa giá trị đã có, vì database lưu số nguyên của enum

public enum FitnessLevel
{
    [Display(Name = "Chưa từng chơi")] Never = 0,
    [Display(Name = "Mới bắt đầu")] Beginner = 1,
    [Display(Name = "Trung bình")] Intermediate = 2,
    [Display(Name = "Nâng cao")] Advanced = 3
}

public enum SportGoal
{
    [Display(Name = "Giảm cân")] LoseWeight = 0,
    [Display(Name = "Tăng sức bền")] Endurance = 1,
    [Display(Name = "Vui với bạn bè")] FunWithFriends = 2,
    [Display(Name = "Thi đấu nhẹ")] Competition = 3
}

public enum TrainingFrequency
{
    [Display(Name = "1 lần/tuần")] OnceWeek = 1,
    [Display(Name = "2-3 lần/tuần")] TwoThreeWeek = 2,
    [Display(Name = "Hàng ngày")] Daily = 3
}

// Ngân sách thuê sân mỗi giờ. Mốc lấy theo giá sân thật của FSS (cầu lông, pickleball từ 150k; bóng đá từ 350k)
public enum BudgetLevel
{
    [Display(Name = "Dưới 200k")] Under200 = 1,
    [Display(Name = "200k đến 350k")] From200To350 = 2,
    [Display(Name = "350k đến 700k")] From350To700 = 3,
    [Display(Name = "Trên 700k")] Over700 = 4
}

public enum IntensityLevel
{
    [Display(Name = "Nhẹ")] Light = 1,
    [Display(Name = "Vừa")] Medium = 2,
    [Display(Name = "Cao")] High = 3
}

public enum InjuryArea
{
    [Display(Name = "Không")] None = 0,
    [Display(Name = "Đầu gối")] Knee = 1,
    [Display(Name = "Cổ chân")] Ankle = 2,
    [Display(Name = "Vai")] Shoulder = 3
}

public enum FreeTimeSlot
{
    [Display(Name = "Buổi sáng")] Morning = 1,
    [Display(Name = "Buổi trưa")] Noon = 2,
    [Display(Name = "Buổi tối")] Evening = 3
}

public enum WorkoutLevel
{
    [Display(Name = "Quá dễ")] TooEasy = 0,
    [Display(Name = "Vừa sức")] JustRight = 1,
    [Display(Name = "Quá nặng")] TooHard = 2,
    [Display(Name = "Bị chấn thương")] Injured = 3
}

public enum ChatSender
{
    User = 0,
    Bot = 1
}

// Câu trả lời onboarding của khách, quan hệ 1-1 với ApplicationUser (cùng kiểu với UserStats)
public class UserPreferences
{
    public string UserId { get; set; } = "";             // khóa chính, đồng thời là khóa ngoại tới AspNetUsers
    public ApplicationUser? User { get; set; }

    public FitnessLevel FitnessLevel { get; set; }
    public SportGoal Goals { get; set; }
    public TrainingFrequency Frequency { get; set; } = TrainingFrequency.OnceWeek;
    public bool HasJointIssue { get; set; }               // khớp yếu hoặc chấn thương cũ
    public bool PrefersTeam { get; set; }                 // true: thích đồng đội, false: thích cá nhân
    public int? HeightCm { get; set; }                    // chiều cao (cm), lấy giá trị giữa của khoảng khách chọn; null = khách bỏ qua. Chỉ để gợi ý, không hiển thị công khai
    public decimal? WeightKg { get; set; }                // cân nặng (kg), cùng quy ước với HeightCm
    // Năm chiều thêm ở bản chấm điểm (SportScoring). null = hồ sơ cũ chưa trả lời, chiều đó không tính điểm
    public int? PartySize { get; set; }                   // số người đi cùng, lấy số đại diện của khoảng: 1, 2, 4 (3-5), 8 (6-10), 12 (trên 10)
    public BudgetLevel? Budget { get; set; }
    public IntensityLevel? Intensity { get; set; }
    public InjuryArea? Injury { get; set; }
    public FreeTimeSlot? FreeTime { get; set; }
    public DateTime? LastRecommendationAt { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

// Khách tự đánh giá mức độ sau buổi chơi, nền tảng cho vòng phản hồi (feedback loop). Mỗi lịch đặt chỉ có tối đa một phản hồi
public class WorkoutFeedback
{
    public int Id { get; set; }
    public int BookingId { get; set; }
    public Booking? Booking { get; set; }
    public string UserId { get; set; } = "";
    public ApplicationUser? User { get; set; }

    public WorkoutLevel Level { get; set; }
    public string? Note { get; set; }                     // tối đa 300 ký tự
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

// Nhật ký hội thoại để debug và nhắc quay lại. UserId null nếu là khách chưa đăng nhập
public class ChatMessage
{
    public int Id { get; set; }
    public string? UserId { get; set; }
    public ApplicationUser? User { get; set; }

    public ChatSender Sender { get; set; }
    public string Content { get; set; } = "";             // tối đa 1000 ký tự
    public string? Intent { get; set; }                   // ý định nhận diện được (xem ChatbotService.ClassifyIntent)
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
