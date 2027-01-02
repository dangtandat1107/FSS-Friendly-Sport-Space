using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Serilog;
using SportBooking.Web.Data;
using SportBooking.Web.Extensions;
using SportBooking.Web.Models;
using SportBooking.Web.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, cfg) => cfg
    .ReadFrom.Configuration(ctx.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console());

builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Default")));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(o =>
{
    o.Password.RequireNonAlphanumeric = false;
    o.Password.RequiredLength = 6;
    o.User.RequireUniqueEmail = true;
}).AddEntityFrameworkStores<AppDbContext>()
  .AddDefaultTokenProviders()
  .AddClaimsPrincipalFactory<AppClaimsFactory>();

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Account/Login";
    o.AccessDeniedPath = "/Account/Denied";
});

builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection("Email"));
builder.Services.Configure<PaymentOptions>(builder.Configuration.GetSection("Payment"));
builder.Services.AddTransient<IAppEmailSender, SmtpEmailSender>();
builder.Services.AddMemoryCache();

builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddScoped<IIncidentService, IncidentService>();
builder.Services.AddScoped<IStreakService, StreakService>();
builder.Services.AddScoped<IEventService, EventService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IChatbotService, ChatbotService>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<IPromotionService, PromotionService>();
builder.Services.AddScoped<IDrinkOrderService, DrinkOrderService>();
builder.Services.AddHostedService<DrinkNoShowWorker>();
builder.Services.AddHostedService<IncidentEscalationWorker>();
builder.Services.AddHostedService<BookingExpiryWorker>();   // tự hết hạn lịch giữ chỗ quá 15 phút
builder.Services.AddSingleton<IVietQrService, VietQrService>();
builder.Services.AddScoped<IGatewayVmFactory, GatewayVmFactory>();
builder.Services.AddSingleton<IAvatarService, AvatarService>();
builder.Services.AddSingleton<IImageStore, ImageStore>();
builder.Services.AddControllersWithViews();
builder.Services.AddResponseCompression();   // nén gzip/brotli cho HTML, CSS, JS, SVG
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");

var app = builder.Build();
SportInfo.UseWebRoot(app.Environment.WebRootFileProvider);

using (var scope = app.Services.CreateScope())
    await DbSeeder.InitAsync(scope.ServiceProvider);

if (!app.Environment.IsDevelopment()) app.UseExceptionHandler("/Home/Error");

// Chuông thông báo hỏi server mỗi 5 giây nên không ghi log các lần gọi đó ở mức Information
app.UseSerilogRequestLogging(o => o.GetLevel = (ctx, _, ex) =>
    ex != null || ctx.Response.StatusCode >= 500 ? Serilog.Events.LogEventLevel.Error
    : ctx.Request.Path.StartsWithSegments("/Notifications/UnreadCount") ? Serilog.Events.LogEventLevel.Debug
    : Serilog.Events.LogEventLevel.Information);
app.UseResponseCompression();
// Trang 404 có giao diện, chỉ khi trình duyệt mở trang (Accept: text/html); ảnh thiếu và các lệnh gọi AJAX vẫn trả mã lỗi như cũ
app.UseWhen(ctx => ctx.Request.Headers.Accept.ToString().Contains("text/html"),
    b => b.UseStatusCodePagesWithReExecute("/Home/Status/{0}"));
app.UseStaticFiles(new StaticFileOptions
{
    // Tệp có ?v= trên đường dẫn (CSS, JS, ảnh sân) đổi nội dung là đổi ?v=, nên trình duyệt được giữ lâu. Ảnh khác giữ 1 ngày
    OnPrepareResponse = c =>
    {
        var req = c.Context.Request;
        if (req.Query.ContainsKey("v")) c.Context.Response.Headers.CacheControl = "public,max-age=31536000,immutable";
        else if (req.Path.StartsWithSegments("/images")) c.Context.Response.Headers.CacheControl = "public,max-age=86400";
    }
});
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");

app.Run();
