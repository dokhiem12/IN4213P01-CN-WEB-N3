using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using StudentLabor.Application;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Domain;
namespace StudentLabor.Infrastructure.Authentication;

public sealed class LoginAttemptGuard : ILoginAttemptGuard
{
    private const int MaxFailures = 5;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(1);
    private readonly ConcurrentDictionary<string, AttemptState> attempts = new(StringComparer.Ordinal);

    public void EnsureAllowed(string username, DateTimeOffset now)
    {
        if (!attempts.TryGetValue(username, out var state)) return;
        lock (state)
        {
            if (state.LockedUntil is { } until && until > now)
            {
                var retryAfterSeconds = Math.Max(1, (int)Math.Ceiling((until - now).TotalSeconds));
                throw new AppException("TOO_MANY_LOGIN_ATTEMPTS",
                    $"Bạn đã nhập sai mật khẩu quá nhiều lần. Vui lòng thử lại sau {retryAfterSeconds} giây.",
                    429, retryAfterSeconds: retryAfterSeconds);
            }
        }
    }

    public void RecordFailure(string username, DateTimeOffset now)
    {
        var state = attempts.GetOrAdd(username, _ => new AttemptState(now));
        lock (state)
        {
            if (state.LockedUntil is { } until && until <= now)
            {
                state.LockedUntil = null;
                state.Failures = 0;
                state.WindowStart = now;
            }
            if (now - state.WindowStart >= Window)
            {
                state.WindowStart = now;
                state.Failures = 0;
            }
            state.Failures++;
            if (state.Failures >= MaxFailures)
                state.LockedUntil = now + Cooldown;
        }
    }

    public void RecordSuccess(string username) => attempts.TryRemove(username, out _);

    private sealed class AttemptState(DateTimeOffset windowStart)
    {
        public DateTimeOffset WindowStart { get; set; } = windowStart;
        public int Failures { get; set; }
        public DateTimeOffset? LockedUntil { get; set; }
    }
}

public sealed class JwtOptions
{
    public string SigningKey { get; set; } = "";
    public string Issuer { get; set; } = "StudentLaborDemo";
    public string Audience { get; set; } = "StudentLaborWeb";
    public int Minutes { get; set; } = 30;
    public int MaxSessionHours { get; set; } = 8;
}
public sealed class PasswordAdapter : IPasswordAdapter
{
    private readonly PasswordHasher<UserAccount> hasher = new();
    private readonly UserAccount dummy = new() { Username = "dummy", PasswordHash = "" };
    private readonly string dummyHash;
    public PasswordAdapter() => dummyHash = hasher.HashPassword(dummy, Guid.NewGuid().ToString());
    public string Hash(UserAccount account, string password) => hasher.HashPassword(account, password);
    public bool Verify(UserAccount? account, string password) =>
        hasher.VerifyHashedPassword(account ?? dummy, account?.PasswordHash ?? dummyHash, password)
        != PasswordVerificationResult.Failed && account is not null;
}
public sealed class TokenIssuer(IOptions<JwtOptions> options, TimeProvider clock) : ITokenIssuer, ISessionRenewer
{
    public LoginDto Issue(UserAccount account, string? fullName = null)
    {
        var now = clock.GetUtcNow();
        var expiry = now.AddMinutes(options.Value.Minutes);
        return new(Write(account.Id, account.Role, account.SessionVersion, now, now, expiry), expiry,
            new(account.Id, account.Username, account.Role, fullName));
    }

    public RenewedSession? TryRenew(Guid userId, UserRole role, int sessionVersion,
        DateTimeOffset signedInAt, DateTimeOffset expiresAt)
    {
        var config = options.Value;
        var now = clock.GetUtcNow();
        if (expiresAt - now > TimeSpan.FromMinutes(config.Minutes) / 2) return null;
        var expiry = now.AddMinutes(config.Minutes);
        var limit = signedInAt.AddHours(config.MaxSessionHours);
        if (expiry > limit) expiry = limit;
        return expiry <= expiresAt || expiry <= now
            ? null
            : new(Write(userId, role, sessionVersion, signedInAt, now, expiry), expiry);
    }

    private string Write(Guid userId, UserRole role, int sessionVersion,
        DateTimeOffset signedInAt, DateTimeOffset now, DateTimeOffset expiry)
    {
        var config = options.Value;
        var token = new JwtSecurityToken(config.Issuer, config.Audience,
            [new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
             new Claim("session_version", sessionVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)),
             new Claim(JwtRegisteredClaimNames.AuthTime,
                 signedInAt.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture), ClaimValueTypes.Integer64),
             new Claim(ClaimTypes.Role, role.ToString())],
            now.UtcDateTime, expiry.UtcDateTime,
            new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config.SigningKey)), SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
