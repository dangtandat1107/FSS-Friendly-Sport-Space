using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;
namespace SportBooking.Web.Services;

public class EmailOptions
{
    public string Host { get; set; } = "smtp.gmail.com";
    public int Port { get; set; } = 587;
    public string User { get; set; } = "";
    public string Password { get; set; } = "";   // Gmail App Password (16 ký tự)
    public string FromName { get; set; } = "FSS - Friendly Sport Space";
}

public interface IAppEmailSender
{
    Task SendAsync(string to, string subject, string htmlBody);
}

public class SmtpEmailSender : IAppEmailSender
{
    private readonly EmailOptions _opt;
    private readonly ILogger<SmtpEmailSender> _log;
    private readonly IHostEnvironment _env;

    public SmtpEmailSender(IOptions<EmailOptions> opt, ILogger<SmtpEmailSender> log, IHostEnvironment env)
    { _opt = opt.Value; _log = log; _env = env; }

    public async Task SendAsync(string to, string subject, string htmlBody)
    {
        if (string.IsNullOrWhiteSpace(_opt.User) || string.IsNullOrWhiteSpace(_opt.Password))
        {
            // Chưa cấu hình SMTP: Development thì in nội dung (đã bỏ thẻ HTML) ra Console để lấy mã test
            if (_env.IsDevelopment())
            {
                var text = System.Text.RegularExpressions.Regex.Replace(htmlBody, "<[^>]+>", " ");
                text = System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ").Trim();
                _log.LogWarning("[DEV] SMTP chưa cấu hình, KHÔNG gửi email thật. Tới: {To} | Tiêu đề: {Subject} | Nội dung: {Body}", to, subject, text);
                return;
            }
            // Môi trường khác: báo lỗi thật để nơi gọi không tưởng là đã gửi
            _log.LogError("SMTP chưa cấu hình (Email:User / Email:Password), không gửi được email tới {To}", to);
            throw new InvalidOperationException("SMTP chưa được cấu hình.");
        }

        using var client = new SmtpClient(_opt.Host, _opt.Port)
        {
            EnableSsl = true,
            Timeout = 15000,
            Credentials = new NetworkCredential(_opt.User, _opt.Password.Replace(" ", ""))
        };
        using var msg = new MailMessage
        {
            From = new MailAddress(_opt.User, _opt.FromName),
            Subject = subject,
            Body = htmlBody,
            IsBodyHtml = true
        };
        msg.To.Add(to);
        await client.SendMailAsync(msg);
        _log.LogInformation("Đã gửi email '{Subject}' tới {To}", subject, to);
    }
}
