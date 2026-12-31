namespace StudentLabor.Domain;

public static class PasswordRules
{
    public const int MinLength = 6;
    public const int MaxLength = 256;

    private static readonly HashSet<string> CommonWeakPasswords = new(StringComparer.OrdinalIgnoreCase)
    {
        "123456", "1234567", "12345678", "123456789", "1234567890",
        "password", "password1", "qwerty", "qwerty123", "abc123",
        "111111", "000000", "admin123", "sinhvien"
    };

    public static string? Validate(string? password, string? studentCode = null, string? username = null)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length is < MinLength or > MaxLength)
            return $"Mật khẩu phải có từ {MinLength} đến {MaxLength} ký tự và không được toàn khoảng trắng.";

        var trimmed = password.Trim();
        if (CommonWeakPasswords.Contains(trimmed))
            return "Mật khẩu quá phổ biến, vui lòng chọn mật khẩu khó đoán hơn.";

        if (!string.IsNullOrWhiteSpace(studentCode) &&
            string.Equals(trimmed, studentCode.Trim(), StringComparison.OrdinalIgnoreCase))
            return "Mật khẩu không được trùng mã sinh viên.";

        if (!string.IsNullOrWhiteSpace(username) &&
            string.Equals(trimmed, username.Trim(), StringComparison.OrdinalIgnoreCase))
            return "Mật khẩu không được trùng tên đăng nhập.";

        return null;
    }
}

public sealed class EmailPasswordResetOtp
{
    public const int OtpLength = 6;
    public const int MaxFailedAttempts = 5;
    public const int MaxSendsPerWindow = 5;
    public static readonly TimeSpan OtpTtl = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan SendWindow = TimeSpan.FromHours(1);
    public static readonly TimeSpan ResetTokenTtl = TimeSpan.FromMinutes(5);

    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid StudentId { get; init; }
    public string? TargetEmail { get; private set; }
    public string? OtpHash { get; private set; }
    public DateTimeOffset? OtpExpiresAt { get; private set; }
    public int FailedAttempts { get; private set; }
    public DateTimeOffset? LastSentAt { get; private set; }
    public int SendCount { get; private set; }
    public DateTimeOffset? SendWindowStartedAt { get; private set; }
    public DateTimeOffset? VerifiedAt { get; private set; }
    public string? ResetTokenHash { get; private set; }
    public DateTimeOffset? ResetTokenExpiresAt { get; private set; }
    public DateTimeOffset? UsedAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    public int Version { get; private set; }

    public bool CanSendAt(DateTimeOffset now)
    {
        if (LastSentAt is { } lastSent && now - lastSent < ResendCooldown)
            return false;
        if (SendWindowStartedAt is { } windowStart && now - windowStart < SendWindow && SendCount >= MaxSendsPerWindow)
            return false;
        return true;
    }

    public bool IsOtpActive(DateTimeOffset now) =>
        OtpHash is not null &&
        OtpExpiresAt > now &&
        UsedAt is null &&
        RevokedAt is null &&
        FailedAttempts < MaxFailedAttempts;

    public bool IsResetTokenActive(DateTimeOffset now) =>
        ResetTokenHash is not null &&
        ResetTokenExpiresAt > now &&
        UsedAt is null &&
        RevokedAt is null;

    public void ActivateOtp(string targetEmail, string otpHash, DateTimeOffset now)
    {
        if (SendWindowStartedAt is null || now - SendWindowStartedAt.Value >= SendWindow)
        {
            SendWindowStartedAt = now;
            SendCount = 1;
        }
        else
        {
            SendCount++;
        }

        TargetEmail = targetEmail;
        OtpHash = otpHash;
        OtpExpiresAt = now.Add(OtpTtl);
        FailedAttempts = 0;
        LastSentAt = now;
        VerifiedAt = null;
        ResetTokenHash = null;
        ResetTokenExpiresAt = null;
        UsedAt = null;
        RevokedAt = null;
        Version++;
    }

    public void RecordFailedAttempt(DateTimeOffset now)
    {
        FailedAttempts++;
        if (FailedAttempts >= MaxFailedAttempts)
        {
            RevokedAt = now;
            OtpHash = null;
        }
        Version++;
    }

    public void MarkVerified(string resetTokenHash, DateTimeOffset now)
    {
        OtpHash = null;
        VerifiedAt = now;
        ResetTokenHash = resetTokenHash;
        ResetTokenExpiresAt = now.Add(ResetTokenTtl);
        UsedAt = null;
        RevokedAt = null;
        Version++;
    }

    public void MarkUsed(DateTimeOffset now)
    {
        OtpHash = null;
        ResetTokenHash = null;
        UsedAt = now;
        Version++;
    }

    public void Revoke(DateTimeOffset now)
    {
        if (OtpHash is null && ResetTokenHash is null && (RevokedAt is not null || UsedAt is not null))
            return;

        OtpHash = null;
        ResetTokenHash = null;
        RevokedAt = now;
        Version++;
    }
}
