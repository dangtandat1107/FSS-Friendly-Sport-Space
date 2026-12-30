namespace SportBooking.Web.ViewModels;

// Dùng với partial _Icon. Name là tên file trong wwwroot/images/icons (không có đuôi .svg)
public record IconVm(string Name, int Size = 18, string Class = "");
