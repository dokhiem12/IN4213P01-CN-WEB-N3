using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using MimeKit;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

/// <summary>Runs the real SMTP sender. Nothing replaces IEmailSender here.</summary>
[Trait("Category", "Postgres")]
public sealed class SmtpDeliveryTests
{
    private const string StudentCode = "DEMO003", Username = "demo.student.c";

    [Fact]
    public async Task OtpTravelsOverSmtpAndResetsThePassword()
    {
        await using var mailbox = new LoopbackSmtpServer();
        await using var app = await App.StartAsync(new()
        {
            ["Smtp:Host"] = "127.0.0.1", ["Smtp:Port"] = mailbox.Port.ToString(), ["Smtp:UseStartTls"] = "false",
            ["Smtp:FromAddress"] = "portal@example.edu", ["Smtp:Username"] = "portal", ["Smtp:Password"] = "smtp-test-only"
        }, "sv003@example.edu");

        Assert.Equal(HttpStatusCode.Accepted, await app.PostAsync("request", new { studentCode = StudentCode }));
        var otpMail = Assert.Single(mailbox.Messages);
        Assert.Equal("sv003@example.edu", Assert.Single(otpMail.To.Mailboxes).Address);
        Assert.Equal("portal@example.edu", Assert.Single(otpMail.From.Mailboxes).Address);
        Assert.Contains("Mã xác thực đặt lại mật khẩu", otpMail.Subject);
        var digits = Regex.Match(otpMail.TextBody!, @"là: (\d{3}) (\d{3})");
        Assert.True(digits.Success);
        // The server only saw the credentials it was configured with.
        Assert.Equal("\0portal\0smtp-test-only", mailbox.Credentials);

        using var verified = await app.Client.PostAsJsonAsync("/api/auth/password-recovery/email/verify",
            new { studentCode = StudentCode, otp = digits.Groups[1].Value + digits.Groups[2].Value });
        Assert.Equal(HttpStatusCode.OK, verified.StatusCode);
        var resetToken = (await verified.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("resetToken").GetString();
        const string newPassword = "Mat-khau-moi-DEMO-3";
        Assert.Equal(HttpStatusCode.NoContent, await app.PostAsync("complete", new { resetToken, newPassword }));
        Assert.Contains("đặt lại mật khẩu thành công", mailbox.Messages[1].Subject);
        using var login = await app.Client.PostAsJsonAsync("/api/auth/login", new { username = Username, password = newPassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task ServerWithoutEncryptionIsRefusedWhenStartTlsIsRequired()
    {
        await using var mailbox = new LoopbackSmtpServer();
        await using var app = await App.StartAsync(new()
        {
            ["Smtp:Host"] = "127.0.0.1", ["Smtp:Port"] = mailbox.Port.ToString(), ["Smtp:UseStartTls"] = "true",
            ["Smtp:FromAddress"] = "portal@example.edu", ["Smtp:Username"] = "portal", ["Smtp:Password"] = "smtp-test-only"
        }, "sv003@example.edu");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, await app.PostAsync("request", new { studentCode = StudentCode }));
        Assert.Empty(mailbox.Messages);
        Assert.Null(mailbox.Credentials);
    }

    /// <summary>Opt-in: sends one OTP email through the configured provider. Run scripts/test-live-email.ps1.</summary>
    [LiveEmailFact, Trait("Suite", "LiveEmail")]
    public async Task ConfiguredProviderAcceptsTheOtpEmail()
    {
        string Env(string name) => Environment.GetEnvironmentVariable(name) ?? "";
        var recipient = Env("LIVE_EMAIL_TO");
        await using var app = await App.StartAsync(new()
        {
            ["Smtp:Host"] = Env("Smtp__Host"), ["Smtp:Port"] = Env("Smtp__Port"), ["Smtp:UseStartTls"] = Env("Smtp__UseStartTls"),
            ["Smtp:FromAddress"] = Env("Smtp__FromAddress"), ["Smtp:FromName"] = "Cổng Lao động Sinh viên (DEMO)",
            ["Smtp:Username"] = Env("Smtp__Username"), ["Smtp:Password"] = Env("Smtp__Password")
        }, recipient);

        // 202 with a stored code means the provider accepted the message; a delivery failure answers 503.
        Assert.Equal(HttpStatusCode.Accepted, await app.PostAsync("request", new { studentCode = StudentCode }));
        Assert.Equal(1, await app.Database.Use<LaborDbContext, int>(db => db.EmailPasswordResetOtps.CountAsync(x => x.SendCount == 1)));
    }

    private sealed class App : IAsyncDisposable
    {
        public PostgresTestDatabase Database { get; } = new();
        public HttpClient Client { get; private set; } = null!;
        private ApiTestFactory factory = null!;

        public static async Task<App> StartAsync(Dictionary<string, string> smtp, string studentEmail)
        {
            var app = new App();
            await app.Database.InitializeAsync();
            app.Database.Configuration["Smtp:Enabled"] = "true";
            app.Database.Configuration["PasswordRecovery:AllowedEmailDomains:0"] = studentEmail.Split('@')[1];
            foreach (var (key, value) in smtp) app.Database.Configuration[key] = value;
            app.factory = new(app.Database);
            app.Client = app.factory.CreateClient();
            await app.Database.Use<LaborDbContext, int>(async db =>
            {
                var student = await db.Students.SingleAsync(x => x.StudentCode == StudentCode);
                student.SchoolEmail = studentEmail;
                student.SchoolEmailVerifiedAt = app.Database.Clock.GetUtcNow();
                student.SchoolEmailVerifiedBy = app.Database.AdminId;
                return await db.SaveChangesAsync();
            });
            return app;
        }

        public async Task<HttpStatusCode> PostAsync(string step, object body)
        {
            using var response = await Client.PostAsJsonAsync("/api/auth/password-recovery/email/" + step, body);
            return response.StatusCode;
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await factory.DisposeAsync();
            await Database.DisposeAsync();
        }
    }
}

/// <summary>A tiny SMTP server on a real local socket that keeps what it receives.</summary>
internal sealed class LoopbackSmtpServer : IAsyncDisposable
{
    private readonly TcpListener listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource stop = new();
    private readonly Task loop;

    public LoopbackSmtpServer()
    {
        listener.Start();
        loop = RunAsync();
    }

    public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;
    public List<MimeMessage> Messages { get; } = [];
    public string? Credentials { get; private set; }

    private async Task RunAsync()
    {
        try
        {
            while (true)
            {
                using var client = await listener.AcceptTcpClientAsync(stop.Token);
                try { await ServeAsync(client.GetStream()); }
                catch (IOException) { /* The client left, for example because encryption is missing. */ }
            }
        }
        catch (OperationCanceledException) { }
    }

    private async Task ServeAsync(NetworkStream stream)
    {
        using var reader = new StreamReader(stream, Encoding.Latin1);
        await using var writer = new StreamWriter(stream, Encoding.Latin1) { NewLine = "\r\n", AutoFlush = true };
        await writer.WriteLineAsync("220 loopback");
        while (await reader.ReadLineAsync(stop.Token) is { } line)
        {
            var command = line.Split(' ')[0].ToUpperInvariant();
            if (command == "EHLO")
            {
                await writer.WriteLineAsync("250-loopback");
                await writer.WriteLineAsync("250 AUTH PLAIN");
            }
            else if (command == "AUTH")
            {
                Credentials = Encoding.UTF8.GetString(Convert.FromBase64String(line.Split(' ')[2]));
                await writer.WriteLineAsync("235 ok");
            }
            else if (command == "DATA")
            {
                await writer.WriteLineAsync("354 go");
                var content = new StringBuilder();
                while (await reader.ReadLineAsync(stop.Token) is { } row && row != ".")
                    content.Append(row.StartsWith("..", StringComparison.Ordinal) ? row[1..] : row).Append("\r\n");
                Messages.Add(await MimeMessage.LoadAsync(new MemoryStream(Encoding.Latin1.GetBytes(content.ToString()))));
                await writer.WriteLineAsync("250 stored");
            }
            else if (command == "QUIT")
            {
                await writer.WriteLineAsync("221 bye");
                return;
            }
            else await writer.WriteLineAsync("250 ok");
        }
    }

    public async ValueTask DisposeAsync()
    {
        await stop.CancelAsync();
        listener.Stop();
        await loop;
        stop.Dispose();
    }
}

public sealed class LiveEmailFactAttribute : FactAttribute
{
    public LiveEmailFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("RUN_LIVE_EMAIL") != "1")
            Skip = "Opt in with scripts/test-live-email.ps1. Sends one real email through the configured SMTP account.";
    }
}
