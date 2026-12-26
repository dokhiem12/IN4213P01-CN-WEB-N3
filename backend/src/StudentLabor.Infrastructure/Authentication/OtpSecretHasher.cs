using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using StudentLabor.Application.Features.Identity;

namespace StudentLabor.Infrastructure.Authentication;

public sealed class PasswordRecoveryOptions
{
    public string? OtpSigningKey { get; set; }
    public string[] AllowedEmailDomains { get; set; } = [];
}

public sealed class OtpSecretHasher : IOtpSecretHasher
{
    private const string OtpKeyLabel = "email-otp-recovery-v1";
    private const string ResetTokenKeyLabel = "email-reset-token-v1";
    private readonly byte[] otpKey;
    private readonly byte[] resetTokenKey;

    public OtpSecretHasher(IOptions<JwtOptions> jwtOptions, IOptions<PasswordRecoveryOptions> recoveryOptions)
        : this(jwtOptions.Value.SigningKey, recoveryOptions.Value.OtpSigningKey)
    {
    }

    public OtpSecretHasher(string jwtSigningKey, string? customOtpSigningKey = null)
    {
        byte[] rootKey;
        if (!string.IsNullOrWhiteSpace(customOtpSigningKey))
        {
            rootKey = Encoding.UTF8.GetBytes(customOtpSigningKey);
            if (rootKey.Length < 32)
                throw new InvalidOperationException("PasswordRecovery:OtpSigningKey must contain at least 32 UTF-8 bytes.");
        }
        else
        {
            rootKey = Encoding.UTF8.GetBytes(jwtSigningKey ?? "");
            if (rootKey.Length < 32)
                throw new InvalidOperationException("Jwt:SigningKey must contain at least 32 UTF-8 bytes.");
        }

        otpKey = HMACSHA256.HashData(rootKey, Encoding.UTF8.GetBytes(OtpKeyLabel));
        resetTokenKey = HMACSHA256.HashData(rootKey, Encoding.UTF8.GetBytes(ResetTokenKeyLabel));
    }

    public string HashOtp(Guid studentId, Guid otpRecordId, int version, string otp)
    {
        var payload = $"{studentId:N}:{otpRecordId:N}:{version}:{otp}";
        return Convert.ToHexStringLower(HMACSHA256.HashData(otpKey, Encoding.UTF8.GetBytes(payload)));
    }

    public bool VerifyOtp(Guid studentId, Guid otpRecordId, int version, string otp, string expectedHash)
    {
        if (expectedHash.Length != 64) return false;
        var computed = HashOtp(studentId, otpRecordId, version, otp);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(computed),
            Encoding.ASCII.GetBytes(expectedHash));
    }

    public string HashResetToken(string resetToken) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(resetTokenKey, Encoding.UTF8.GetBytes(resetToken)));
}
