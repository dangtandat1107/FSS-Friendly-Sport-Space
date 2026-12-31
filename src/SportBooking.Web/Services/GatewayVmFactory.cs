using Microsoft.Extensions.Options;
using SportBooking.Web.Models;
using SportBooking.Web.ViewModels;
namespace SportBooking.Web.Services;

public interface IGatewayVmFactory
{
    /// <summary>Dựng dữ liệu trang QR: tài khoản nhận tiền và mã VietQR có sẵn số tiền, nội dung.</summary>
    GatewayVm Build(PaymentMethod method, decimal amount, string content);
}

// Chuyển nguyên từ PaymentsController.BuildGatewayVm ra đây để thanh toán sân và phí sự kiện dùng chung một chỗ, không chép lại
public class GatewayVmFactory : IGatewayVmFactory
{
    private readonly IVietQrService _qr;
    private readonly PaymentOptions _opt;
    private readonly IWebHostEnvironment _env;
    public GatewayVmFactory(IVietQrService qr, IOptions<PaymentOptions> opt, IWebHostEnvironment env) { _qr = qr; _opt = opt.Value; _env = env; }

    public GatewayVm Build(PaymentMethod method, decimal amount, string content)
    {
        var isMomo = method == PaymentMethod.Momo;
        var acct = isMomo ? _opt.Momo : _opt.Bank;
        static string Or(string? v, string fallback) => string.IsNullOrWhiteSpace(v) ? fallback : v;

        var vm = new GatewayVm
        {
            IsMomo = isMomo,
            IsDemo = string.IsNullOrWhiteSpace(acct.AccountNumber),
            BankName = Or(acct.BankName, isMomo ? "Ví MoMo" : "Ngân hàng minh họa"),
            AccountNo = Or(acct.AccountNumber, isMomo ? "0900 000 000" : "0123456789"),
            AccountName = Or(acct.AccountName, "FSS SPORT SPACE")
        };

        if (!isMomo && !string.IsNullOrWhiteSpace(acct.BankBin) && !string.IsNullOrWhiteSpace(acct.AccountNumber))
        {
            // VietQR động: đã điền sẵn số tiền và nội dung
            var payload = _qr.BuildPayload(acct.BankBin, acct.AccountNumber, amount, content);
            vm.QrDataUri = _qr.RenderPngDataUri(payload);
            vm.QrKind = QrKind.Dynamic;
        }
        else if (!string.IsNullOrWhiteSpace(acct.QrImage) && _env.WebRootFileProvider.GetFileInfo(acct.QrImage).Exists)
        {
            vm.QrImagePath = acct.QrImage;
            vm.QrKind = QrKind.Static;
        }
        return vm;
    }
}
