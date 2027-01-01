using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using StudentLabor.Application.Features.Identity;

namespace StudentLabor.Infrastructure.Email;

public sealed class SmtpOptions
{
    public bool Enabled { get; set; }
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public bool UseStartTls { get; set; } = true;
    public bool UseSsl { get; set; }
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string FromAddress { get; set; } = "";
    public string FromName { get; set; } = "Cổng Lao động Sinh viên";
    public int TimeoutSeconds { get; set; } = 15;

    public bool IsConfigured =>
        Enabled &&
        !string.IsNullOrWhiteSpace(Host) &&
        Port is > 0 and <= 65535 &&
        !string.IsNullOrWhiteSpace(FromAddress);
}

public sealed class SmtpEmailSender(IOptions<SmtpOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public bool IsConfigured => options.Value.IsConfigured;

    public Task SendPasswordResetOtpAsync(string toEmail, string otpCode, TimeSpan validFor, CancellationToken ct)
    {
        var formattedCode = otpCode.Length == 6 ? $"{otpCode[..3]} {otpCode[3..]}" : otpCode;
        var minutes = Math.Max(1, (int)Math.Round(validFor.TotalMinutes));
        var subject = "Mã xác thực đặt lại mật khẩu | Cổng Lao động Sinh viên";
        var body =
            $"Chào bạn,\n\n" +
            $"Cổng Lao động Sinh viên vừa nhận được yêu cầu đặt lại mật khẩu cho tài khoản của bạn.\n\n" +
            $"Mã xác thực của bạn là: {formattedCode}\n\n" +
            $"Mã chỉ dùng được một lần trong {minutes} phút. Hãy nhập mã trên màn hình Quên mật khẩu. " +
            $"Nếu đã yêu cầu gửi lại, hãy dùng mã trong thư mới nhất.\n\n" +
            $"Vui lòng không chia sẻ mã này với bất kỳ ai, kể cả người tự xưng là cán bộ hỗ trợ.\n\n" +
            $"Nếu bạn không yêu cầu đặt lại mật khẩu, hãy bỏ qua thư này. Mật khẩu của bạn vẫn giữ nguyên.";

        return SendAsync(toEmail, subject, body, ct);
    }

    public Task SendPasswordChangedNoticeAsync(string toEmail, CancellationToken ct)
    {
        var subject = "Thông báo đặt lại mật khẩu thành công | Cổng Lao động Sinh viên";
        var body =
            "Chào bạn,\n\n" +
            "Mật khẩu tài khoản Cổng Lao động Sinh viên của bạn vừa được đặt lại thành công. " +
            "Các phiên đăng nhập trước đó đã kết thúc.\n\n" +
            "Nếu bạn không thực hiện thao tác này, vui lòng liên hệ ngay cán bộ phụ trách để được hỗ trợ.";

        return SendAsync(toEmail, subject, body, ct);
    }

    private async Task SendAsync(string toEmail, string subject, string plainTextBody, CancellationToken ct)
    {
        var config = options.Value;
        if (!config.IsConfigured)
            throw new InvalidOperationException("SMTP is not configured.");

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(config.FromName, config.FromAddress));
        message.To.Add(MailboxAddress.Parse(toEmail));
        message.Subject = subject;
        message.Body = new TextPart("plain") { Text = plainTextBody };

        using var client = new SmtpClient
        {
            Timeout = Math.Clamp(config.TimeoutSeconds, 3, 60) * 1000
        };

        var security = config.UseSsl
            ? SecureSocketOptions.SslOnConnect
            : config.UseStartTls
                ? SecureSocketOptions.StartTls
                : SecureSocketOptions.None;

        try
        {
            await client.ConnectAsync(config.Host, config.Port, security, ct);
            if (!string.IsNullOrWhiteSpace(config.Username))
                await client.AuthenticateAsync(config.Username, config.Password ?? "", ct);
            await client.SendAsync(message, ct);
            await client.DisconnectAsync(true, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Never log recipient address, OTP, password, or SMTP secrets.
            logger.LogWarning("SMTP delivery failed with {ErrorType}.", ex.GetType().Name);
            throw;
        }
    }
}
