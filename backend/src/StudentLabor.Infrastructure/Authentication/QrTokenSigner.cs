using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;

namespace StudentLabor.Infrastructure.Authentication;

public sealed class QrAttendanceOptions
{
    public string? SigningKey { get; set; }
}

public sealed class QrTokenSigner : IQrTokenSigner
{
    public const int DefaultRotateSeconds = 30;
    private const string TokenVersion = "v1";
    private const string DomainSeparationLabel = "qr-attendance-v1";
    private readonly byte[] signingKey;

    public int RotateSeconds => DefaultRotateSeconds;

    public QrTokenSigner(IOptions<JwtOptions> jwtOptions, IOptions<QrAttendanceOptions> qrOptions)
        : this(jwtOptions.Value.SigningKey, qrOptions.Value.SigningKey)
    {
    }

    public QrTokenSigner(string jwtSigningKey, string? qrSigningKey = null)
    {
        if (!string.IsNullOrWhiteSpace(qrSigningKey))
        {
            var customBytes = Encoding.UTF8.GetBytes(qrSigningKey);
            if (customBytes.Length < 32)
                throw new InvalidOperationException("QrAttendance:SigningKey must contain at least 32 UTF-8 bytes.");
            signingKey = customBytes;
            return;
        }

        var jwtBytes = Encoding.UTF8.GetBytes(jwtSigningKey ?? "");
        if (jwtBytes.Length < 32)
            throw new InvalidOperationException("Jwt:SigningKey must contain at least 32 UTF-8 bytes.");
        signingKey = HMACSHA256.HashData(jwtBytes, Encoding.UTF8.GetBytes(DomainSeparationLabel));
    }

    public QrSignedToken Sign(Guid activityId, AttendanceVisitKind mode, Guid adminId, DateTimeOffset now)
    {
        var bucket = BucketFor(now);
        var modeSegment = mode == AttendanceVisitKind.CheckIn ? "in" : "out";
        var payloadText = $"{TokenVersion}.{activityId:N}.{modeSegment}.{adminId:N}.{bucket}";
        var macHex = Convert.ToHexStringLower(ComputeMac(payloadText));
        var expiresAt = DateTimeOffset.FromUnixTimeSeconds((bucket + 1) * DefaultRotateSeconds);
        return new QrSignedToken($"{payloadText}.{macHex}", expiresAt, DefaultRotateSeconds);
    }

    public QrTokenVerificationResult Verify(string token, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(token))
            return new QrTokenVerificationResult(QrTokenStatus.Invalid);

        var parts = token.Split('.');
        if (parts.Length != 6 || parts[0] != TokenVersion)
            return new QrTokenVerificationResult(QrTokenStatus.Invalid);

        if (!Guid.TryParseExact(parts[1], "N", out var activityId))
            return new QrTokenVerificationResult(QrTokenStatus.Invalid);

        AttendanceVisitKind mode;
        if (parts[2] == "in") mode = AttendanceVisitKind.CheckIn;
        else if (parts[2] == "out") mode = AttendanceVisitKind.CheckOut;
        else return new QrTokenVerificationResult(QrTokenStatus.Invalid);

        if (!Guid.TryParseExact(parts[3], "N", out var adminId))
            return new QrTokenVerificationResult(QrTokenStatus.Invalid);

        if (!long.TryParse(parts[4], NumberStyles.None, CultureInfo.InvariantCulture, out var bucket))
            return new QrTokenVerificationResult(QrTokenStatus.Invalid);

        var providedHex = parts[5];
        if (providedHex.Length != 64 || !IsLowerHex(providedHex))
            return new QrTokenVerificationResult(QrTokenStatus.Invalid);

        var providedMac = Convert.FromHexString(providedHex);
        var payloadText = $"{parts[0]}.{parts[1]}.{parts[2]}.{parts[3]}.{parts[4]}";
        var expectedMac = ComputeMac(payloadText);

        if (!CryptographicOperations.FixedTimeEquals(expectedMac, providedMac))
            return new QrTokenVerificationResult(QrTokenStatus.Invalid);

        var currentBucket = BucketFor(now);
        if (bucket != currentBucket && bucket != currentBucket - 1)
            return new QrTokenVerificationResult(QrTokenStatus.Expired);

        return new QrTokenVerificationResult(QrTokenStatus.Valid,
            new QrTokenPayload(activityId, mode, adminId, bucket));
    }

    private byte[] ComputeMac(string payloadText) =>
        HMACSHA256.HashData(signingKey, Encoding.UTF8.GetBytes(payloadText));

    private static long BucketFor(DateTimeOffset now) =>
        (long)Math.Floor(now.ToUnixTimeSeconds() / (double)DefaultRotateSeconds);

    private static bool IsLowerHex(string value)
    {
        foreach (var ch in value)
        {
            if (!((ch is >= '0' and <= '9') || (ch is >= 'a' and <= 'f')))
                return false;
        }
        return true;
    }
}
