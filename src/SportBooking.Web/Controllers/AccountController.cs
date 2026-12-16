using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using SportBooking.Web.Models;
using SportBooking.Web.Services;
using SportBooking.Web.ViewModels;
namespace SportBooking.Web.Controllers;

public class AccountController : Controller
{
    private const string ResetPurpose = "ResetPassword";
    private const int MaxSendPer15Min = 3;
    private const int MaxVerifyTries = 5;

    private readonly UserManager<ApplicationUser> _um;
    private readonly SignInManager<ApplicationUser> _sm;
    private readonly IAppEmailSender _email;
    private readonly IMemoryCache _cache;
    private readonly ILogger<AccountController> _log;

    public AccountController(UserManager<ApplicationUser> um, SignInManager<ApplicationUser> sm,
        IAppEmailSender email, IMemoryCache cache, ILogger<AccountController> log)
    { _um = um; _sm = sm; _email = email; _cache = cache; _log = log; }

    // ---------------- Đăng nhập ----------------
    [HttpGet] public IActionResult Login(string? returnUrl) { ViewData["ReturnUrl"] = returnUrl; return View(new LoginVm()); }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginVm vm, string? returnUrl)
    {
        if (!ModelState.IsValid) return View(vm);
        var r = await _sm.PasswordSignInAsync(vm.Email, vm.Password, true, lockoutOnFailure: true);
        if (r.Succeeded) return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl!) : RedirectToAction("Index", "Home");
        ModelState.AddModelError("", r.IsLockedOut ? "Tài khoản bị khóa tạm thời." : "Sai email hoặc mật khẩu.");
        return View(vm);
    }

    // ---------------- Đăng ký ----------------
    [HttpGet] public IActionResult Register() => View(new RegisterVm());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterVm vm)
    {
        if (vm.Role is not ("Customer" or "Owner")) ModelState.AddModelError(nameof(vm.Role), "Vai trò không hợp lệ.");
        if (!ModelState.IsValid) return View(vm);

        var u = new ApplicationUser { UserName = vm.Email, Email = vm.Email, FullName = vm.FullName, EmailConfirmed = true };
        var r = await _um.CreateAsync(u, vm.Password);
        if (!r.Succeeded)
        {
            foreach (var e in r.Errors) ModelState.AddModelError("", e.Description);
            return View(vm);
        }
        await _um.AddToRoleAsync(u, vm.Role);
        await _sm.SignInAsync(u, true);
        return RedirectToAction("Index", "Home");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout() { await _sm.SignOutAsync(); return RedirectToAction("Index", "Home"); }

    public IActionResult Denied() => View();

    // ---------------- Quên mật khẩu: bước 1 - nhập email, gửi mã ----------------
    [HttpGet] public IActionResult ForgotPassword() => View(new ForgotPasswordVm());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordVm vm)
    {
        if (!ModelState.IsValid) return View(vm);

        // Giới hạn số lần yêu cầu gửi mã (tính cả email không tồn tại để không lộ thông tin)
        var sendKey = $"fp:send:{vm.Email.Trim().ToLowerInvariant()}";
        _cache.TryGetValue(sendKey, out int sent);
        if (sent >= MaxSendPer15Min)
        {
            ModelState.AddModelError("", "Bạn đã yêu cầu quá nhiều lần. Vui lòng thử lại sau 15 phút.");
            return View(vm);
        }
        _cache.Set(sendKey, sent + 1, TimeSpan.FromMinutes(15));

        var user = await _um.FindByEmailAsync(vm.Email.Trim());
        if (user == null)
            _log.LogWarning("Quên mật khẩu: email {Email} không tồn tại trong hệ thống (không báo cho người dùng)", vm.Email.Trim());
        else
        {
            // Mã 6 chữ số do Identity sinh ra, gắn với tài khoản và hết hạn sau vài phút
            var code = await _um.GenerateUserTokenAsync(user, TokenOptions.DefaultEmailProvider, ResetPurpose);
            // Email chỉ dùng style inline và bảng (table) để Gmail/Outlook hiển thị đúng; không dùng class, ảnh ngoài hay flex
            var safeName = System.Net.WebUtility.HtmlEncode(user.FullName);
            var body = $@"<table role='presentation' width='100%' cellpadding='0' cellspacing='0' border='0' style='background:#F1F5F9;padding:24px 12px'>
<tr><td align='center'>
<table role='presentation' width='100%' cellpadding='0' cellspacing='0' border='0' style='max-width:560px;background:#FFFFFF;border-radius:12px;box-shadow:0 2px 8px rgba(0,0,0,.06)'>
<tr><td style='padding:32px 28px;font-family:Arial,Helvetica,sans-serif;color:#1E293B'>
<div style='font-size:20px;font-weight:800;color:#113E2B'>FSS - Friendly Sport Space</div>
<p style='margin:20px 0 4px;font-size:15px'>Xin chào {safeName},</p>
<p style='margin:0 0 20px;font-size:15px;line-height:1.5'>Bạn vừa yêu cầu đặt lại mật khẩu. Dùng mã dưới đây để tiếp tục:</p>
<div style='background:#F0FDF4;border:2px dashed #C5E84D;border-radius:8px;padding:16px;text-align:center;font-size:32px;font-weight:800;letter-spacing:8px;color:#113E2B'>{code}</div>
<p style='margin:20px 0 0;font-size:13px;line-height:1.5;color:#64748B'>Mã có hiệu lực trong vài phút. Nếu bạn không yêu cầu, hãy bỏ qua email này — tài khoản của bạn vẫn an toàn.</p>
<hr style='border:0;border-top:1px solid #E2E8F0;margin:24px 0 16px' />
<p style='margin:0;font-size:13px;line-height:1.6;color:#64748B'>Cảm ơn bạn đã đồng hành cùng FSS.<br />Trân trọng,<br />Đội ngũ Friendly Sport Space.</p>
</td></tr></table>
</td></tr></table>";
            try { await _email.SendAsync(user.Email!, "Mã đặt lại mật khẩu FSS", body); }
            catch (Exception ex)
            {
                _log.LogError(ex, "Gửi email đặt lại mật khẩu thất bại");
                ModelState.AddModelError("", "Không gửi được email lúc này. Vui lòng thử lại sau.");
                return View(vm);
            }
        }

        // Luôn trả lời giống nhau dù email có tồn tại hay không
        TempData["Msg"] = "Nếu email tồn tại trong hệ thống, mã xác nhận đã được gửi. Hãy kiểm tra hộp thư (cả mục Spam).";
        return RedirectToAction(nameof(ResetPassword), new { email = vm.Email.Trim() });
    }

    // ---------------- Quên mật khẩu: bước 2 - nhập mã + mật khẩu mới ----------------
    [HttpGet] public IActionResult ResetPassword(string? email) => View(new ResetPasswordVm { Email = email ?? "" });

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordVm vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var tryKey = $"fp:try:{vm.Email.Trim().ToLowerInvariant()}";
        _cache.TryGetValue(tryKey, out int tries);
        if (tries >= MaxVerifyTries)
        {
            ModelState.AddModelError("", "Bạn nhập sai mã quá nhiều lần. Vui lòng yêu cầu mã mới sau 15 phút.");
            return View(vm);
        }
        _cache.Set(tryKey, tries + 1, TimeSpan.FromMinutes(15));

        var user = await _um.FindByEmailAsync(vm.Email.Trim());
        var ok = user != null &&
                 await _um.VerifyUserTokenAsync(user, TokenOptions.DefaultEmailProvider, ResetPurpose, vm.Code.Trim());
        if (!ok)
        {
            ModelState.AddModelError(nameof(vm.Code), "Mã không đúng hoặc đã hết hạn.");
            return View(vm);
        }

        var token = await _um.GeneratePasswordResetTokenAsync(user!);
        var r = await _um.ResetPasswordAsync(user!, token, vm.NewPassword);
        if (!r.Succeeded)
        {
            foreach (var e in r.Errors) ModelState.AddModelError("", e.Description);
            return View(vm);
        }

        _cache.Remove(tryKey);
        await _um.SetLockoutEndDateAsync(user!, null);
        await _um.ResetAccessFailedCountAsync(user!);
        _log.LogInformation("User {Email} đã đặt lại mật khẩu", user!.Email);

        TempData["Msg"] = "Đặt lại mật khẩu thành công. Hãy đăng nhập bằng mật khẩu mới.";
        return RedirectToAction(nameof(Login));
    }
}
