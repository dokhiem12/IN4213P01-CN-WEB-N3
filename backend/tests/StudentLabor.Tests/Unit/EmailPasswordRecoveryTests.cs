using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.Authentication;
using Xunit;

namespace StudentLabor.Tests.Unit;

public sealed class EmailPasswordRecoveryTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 26, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task OTP01_OTP02_EligibleStudentReceivesOtpAndIneligibleReturnsUniformSuccessWithoutSending()
    {
        var sut = new OtpUnitHarness();
        await sut.Service.RequestOtpAsync(new("DEMO001"), default);

        var sent = Assert.Single(sut.EmailSender.SentOtps);
        Assert.Equal("demo001@ctu.edu.vn", sent.ToEmail);
        Assert.Equal(6, sent.Otp.Length);
        Assert.All(sent.Otp, ch => Assert.True(char.IsAsciiDigit(ch)));

        // Unknown code, unverified email, missing email, wrong domain, duplicate email all return cleanly without sending.
        await sut.Service.RequestOtpAsync(new("UNKNOWN999"), default);
        sut.AddStudent("UNVERIFIED", "unverified@ctu.edu.vn", verified: false);
        await sut.Service.RequestOtpAsync(new("UNVERIFIED"), default);
        sut.AddStudent("NOEMAIL", null, verified: false);
        await sut.Service.RequestOtpAsync(new("NOEMAIL"), default);
        sut.AddStudent("WRONGDOM", "student@gmail.com", verified: true);
        await sut.Service.RequestOtpAsync(new("WRONGDOM"), default);
        sut.AddStudent("DUP1", "shared@ctu.edu.vn", verified: true);
        sut.AddStudent("DUP2", "shared@ctu.edu.vn", verified: true);
        await sut.Service.RequestOtpAsync(new("DUP1"), default);

        Assert.Single(sut.EmailSender.SentOtps);
    }

    [Fact]
    public async Task OTP03_ResendRespects60sCooldown5PerHourLimitAndInvalidatesOldOtp()
    {
        var sut = new OtpUnitHarness();
        await sut.Service.RequestOtpAsync(new("DEMO001"), default);
        var firstOtp = sut.EmailSender.SentOtps.Last().Otp;

        // Resend before 60s does not send or replace OTP.
        sut.Clock.Now = sut.Clock.Now.AddSeconds(59);
        await sut.Service.RequestOtpAsync(new("DEMO001"), default);
        Assert.Single(sut.EmailSender.SentOtps);

        // Resend at 60s replaces OTP; old OTP no longer works.
        sut.Clock.Now = sut.Clock.Now.AddSeconds(1);
        await sut.Service.RequestOtpAsync(new("DEMO001"), default);
        Assert.Equal(2, sut.EmailSender.SentOtps.Count);
        var secondOtp = sut.EmailSender.SentOtps.Last().Otp;

        var stale = await Assert.ThrowsAsync<AppException>(() =>
            sut.Service.VerifyOtpAsync(new("DEMO001", firstOtp), default));
        Assert.Equal("INVALID_OTP", stale.Code);

        // Reach 5 sends in 1 hour; 6th send in same hour is silently ignored.
        for (var i = 0; i < 3; i++)
        {
            sut.Clock.Now = sut.Clock.Now.AddSeconds(61);
            await sut.Service.RequestOtpAsync(new("DEMO001"), default);
        }
        Assert.Equal(5, sut.EmailSender.SentOtps.Count);

        sut.Clock.Now = sut.Clock.Now.AddSeconds(61);
        await sut.Service.RequestOtpAsync(new("DEMO001"), default);
        Assert.Equal(5, sut.EmailSender.SentOtps.Count);

        // Latest OTP still verifies cleanly.
        var latestOtp = sut.EmailSender.SentOtps.Last().Otp;
        var verified = await sut.Service.VerifyOtpAsync(new("DEMO001", latestOtp), default);
        Assert.NotEmpty(verified.ResetToken);
        Assert.NotEqual(secondOtp, latestOtp);
    }

    [Fact]
    public async Task OTP04_OTP05_Max5WrongAttemptsAndExpiryInvalidateOtpAndOtpIsOneTime()
    {
        var sut = new OtpUnitHarness();
        await sut.Service.RequestOtpAsync(new("DEMO001"), default);
        var validOtp = sut.EmailSender.SentOtps.Last().Otp;
        var wrongOtp = validOtp == "000000" ? "111111" : "000000";

        // 5 wrong attempts revoke the OTP.
        for (var i = 0; i < 5; i++)
        {
            var err = await Assert.ThrowsAsync<AppException>(() =>
                sut.Service.VerifyOtpAsync(new("DEMO001", wrongOtp), default));
            Assert.Equal("INVALID_OTP", err.Code);
        }

        // Now even the valid OTP is rejected.
        var afterMax = await Assert.ThrowsAsync<AppException>(() =>
            sut.Service.VerifyOtpAsync(new("DEMO001", validOtp), default));
        Assert.Equal("INVALID_OTP", afterMax.Code);

        // Issue a fresh OTP after cooldown and verify expiry at exact 5-minute mark.
        sut.Clock.Now = sut.Clock.Now.AddSeconds(61);
        await sut.Service.RequestOtpAsync(new("DEMO001"), default);
        var freshOtp = sut.EmailSender.SentOtps.Last().Otp;
        sut.Clock.Now = sut.Clock.Now.AddMinutes(5);
        var expired = await Assert.ThrowsAsync<AppException>(() =>
            sut.Service.VerifyOtpAsync(new("DEMO001", freshOtp), default));
        Assert.Equal("INVALID_OTP", expired.Code);

        // Issue another OTP: wrong student code rejected, valid student verifies once only.
        sut.Clock.Now = sut.Clock.Now.AddSeconds(61);
        sut.AddStudent("DEMO002", "demo002@ctu.edu.vn", verified: true);
        await sut.Service.RequestOtpAsync(new("DEMO001"), default);
        var otp3 = sut.EmailSender.SentOtps.Last().Otp;

        await Assert.ThrowsAsync<AppException>(() => sut.Service.VerifyOtpAsync(new("DEMO002", otp3), default));
        var tokenDto = await sut.Service.VerifyOtpAsync(new("DEMO001", otp3), default);
        Assert.NotEmpty(tokenDto.ResetToken);

        // Reusing already-verified OTP fails.
        await Assert.ThrowsAsync<AppException>(() => sut.Service.VerifyOtpAsync(new("DEMO001", otp3), default));
    }

    [Fact]
    public async Task OTP06_OTP07_PasswordRulesEnforcedAndCompleteIncrementsSessionAndSendsNotice()
    {
        var sut = new OtpUnitHarness();
        await sut.Service.RequestOtpAsync(new("DEMO001"), default);
        var otp = sut.EmailSender.SentOtps.Last().Otp;
        var verified = await sut.Service.VerifyOtpAsync(new("DEMO001", otp), default);

        // Reject 5 chars, 257 chars, weak password, studentCode, username.
        foreach (var bad in new[] { "12345", new string('a', 257), "      ", "123456", "DEMO001", "demo001" })
        {
            var err = await Assert.ThrowsAsync<AppException>(() =>
                sut.Service.CompleteResetAsync(new(verified.ResetToken, bad), default));
            Assert.Equal("VALIDATION_ERROR", err.Code);
            Assert.Contains("newPassword", err.FieldErrors!.Keys);
        }

        // Valid 6-char password succeeds, bumps SessionVersion, sends notice email, and consumes reset token.
        var initialVersion = sut.PrimaryAccount.SessionVersion;
        await sut.Service.CompleteResetAsync(new(verified.ResetToken, "abc987"), default);
        Assert.Equal("hash:abc987", sut.PrimaryAccount.PasswordHash);
        Assert.Equal(initialVersion + 1, sut.PrimaryAccount.SessionVersion);
        Assert.Single(sut.EmailSender.SentNotices, "demo001@ctu.edu.vn");

        // Reusing resetToken fails.
        var reuse = await Assert.ThrowsAsync<AppException>(() =>
            sut.Service.CompleteResetAsync(new(verified.ResetToken, "xyz987"), default));
        Assert.Equal("INVALID_RESET_TOKEN", reuse.Code);
    }

    [Fact]
    public async Task OTP09_OTP10_SmtpFailurePreservesExistingOtpAndRevocationInvalidatesActiveOtp()
    {
        var sut = new OtpUnitHarness();
        await sut.Service.RequestOtpAsync(new("DEMO001"), default);
        var firstOtp = sut.EmailSender.SentOtps.Last().Otp;

        // SMTP failure on resend returns 503 and preserves firstOtp.
        sut.Clock.Now = sut.Clock.Now.AddSeconds(61);
        sut.EmailSender.FailOtpSend = true;
        var smtpError = await Assert.ThrowsAsync<AppException>(() =>
            sut.Service.RequestOtpAsync(new("DEMO001"), default));
        Assert.Equal(503, smtpError.Status);
        Assert.Equal("EMAIL_SERVICE_UNAVAILABLE", smtpError.Code);

        // First OTP is still valid!
        sut.EmailSender.FailOtpSend = false;
        var verified = await sut.Service.VerifyOtpAsync(new("DEMO001", firstOtp), default);
        Assert.NotEmpty(verified.ResetToken);

        // Revoking (as done on email edit / password change / Admin N02 issue) invalidates resetToken.
        await sut.Repo.RevokeActiveForStudentAsync(sut.PrimaryStudent.Id, sut.Clock.Now, default);
        var revoked = await Assert.ThrowsAsync<AppException>(() =>
            sut.Service.CompleteResetAsync(new(verified.ResetToken, "newpass6"), default));
        Assert.Equal("INVALID_RESET_TOKEN", revoked.Code);
    }

    [Fact]
    public async Task OTP10_UnconfiguredEmailReturns503RegardlessOfStudentCode()
    {
        var sut = new OtpUnitHarness();
        sut.EmailSender.IsConfigured = false;

        var err1 = await Assert.ThrowsAsync<AppException>(() =>
            sut.Service.RequestOtpAsync(new("DEMO001"), default));
        var err2 = await Assert.ThrowsAsync<AppException>(() =>
            sut.Service.RequestOtpAsync(new("NONEXISTENT"), default));
        Assert.Equal(503, err1.Status);
        Assert.Equal(503, err2.Status);
    }

    [Fact]
    public async Task OTP11_ActiveAdminN02CodeBlocksPublicEmailOtpAndNoticeFailureDoesNotFailComplete()
    {
        var sut = new OtpUnitHarness();
        sut.Repo.ActiveAdminResetStudents.Add(sut.PrimaryStudent.Id);

        // Public email OTP request must not send or disturb active Admin N02 code.
        await sut.Service.RequestOtpAsync(new("DEMO001"), default);
        Assert.Empty(sut.EmailSender.SentOtps);

        // Once Admin code is cleared, OTP works and notice email failure does not fail CompleteResetAsync.
        sut.Repo.ActiveAdminResetStudents.Remove(sut.PrimaryStudent.Id);
        await sut.Service.RequestOtpAsync(new("DEMO001"), default);
        var otp = sut.EmailSender.SentOtps.Last().Otp;
        var verified = await sut.Service.VerifyOtpAsync(new("DEMO001", otp), default);

        sut.EmailSender.FailNoticeSend = true;
        await sut.Service.CompleteResetAsync(new(verified.ResetToken, "valid66"), default);
        Assert.Equal("hash:valid66", sut.PrimaryAccount.PasswordHash);
    }

    private sealed class OtpUnitHarness
    {
        public ControlledClock Clock { get; } = new() { Now = BaseTime };
        public FakeEmailSender EmailSender { get; } = new();
        public FakeOtpRepo Repo { get; } = new();
        public Student PrimaryStudent { get; }
        public UserAccount PrimaryAccount { get; }
        public EmailPasswordRecoveryService Service { get; }

        public OtpUnitHarness()
        {
            (PrimaryStudent, PrimaryAccount) = AddStudent("DEMO001", "demo001@ctu.edu.vn", verified: true);
            var hasher = new OtpSecretHasher("unit-test-jwt-signing-key-with-at-least-32-bytes");
            Service = new EmailPasswordRecoveryService(
                Repo,
                new FakePasswordAdapter(),
                hasher,
                EmailSender,
                new PassThroughTransaction(),
                Clock,
                new PasswordRecoverySettings(["ctu.edu.vn"]));
        }

        public (Student Student, UserAccount Account) AddStudent(string code, string? email, bool verified)
        {
            var account = new UserAccount
            {
                Username = code.ToLowerInvariant(),
                PasswordHash = "hash:initial-pass",
                Role = UserRole.Student,
                SessionVersion = 1,
                CreatedAt = BaseTime.AddDays(-10)
            };
            var student = new Student
            {
                UserId = account.Id,
                StudentCode = code,
                FullName = "Sinh viên " + code,
                ClassName = "CNTT1",
                Faculty = "CNTT",
                SchoolEmail = email,
                SchoolEmailVerifiedAt = verified ? BaseTime.AddDays(-1) : null,
                SchoolEmailVerifiedBy = verified ? Guid.NewGuid() : null,
                CreatedAt = BaseTime.AddDays(-10),
                UpdatedAt = BaseTime.AddDays(-1)
            };
            Repo.Students.Add((student, account));
            return (student, account);
        }
    }

    private sealed class PassThroughTransaction : ITransaction
    {
        public Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct) => operation(ct);
    }

    private sealed class FakePasswordAdapter : IPasswordAdapter
    {
        public string Hash(UserAccount account, string password) => "hash:" + password;
        public bool Verify(UserAccount? account, string password) => account?.PasswordHash == "hash:" + password;
    }

    private sealed class FakeEmailSender : IEmailSender
    {
        public bool IsConfigured { get; set; } = true;
        public bool FailOtpSend { get; set; }
        public bool FailNoticeSend { get; set; }
        public List<(string ToEmail, string Otp)> SentOtps { get; } = [];
        public List<string> SentNotices { get; } = [];

        public Task SendPasswordResetOtpAsync(string toEmail, string otpCode, TimeSpan validFor, CancellationToken ct)
        {
            if (FailOtpSend) throw new InvalidOperationException("Simulated SMTP outage");
            SentOtps.Add((toEmail, otpCode));
            return Task.CompletedTask;
        }

        public Task SendPasswordChangedNoticeAsync(string toEmail, CancellationToken ct)
        {
            if (FailNoticeSend) throw new InvalidOperationException("Simulated notice failure");
            SentNotices.Add(toEmail);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeOtpRepo : IEmailOtpRepository
    {
        public List<(Student Student, UserAccount Account)> Students { get; } = [];
        public Dictionary<Guid, EmailPasswordResetOtp> Otps { get; } = [];
        public HashSet<Guid> ActiveAdminResetStudents { get; } = [];

        public Task<StudentRecoveryTarget?> FindStudentForRecoveryAsync(string studentCode, DateTimeOffset now, CancellationToken ct) =>
            LockStudentForRecoveryAsync(studentCode, now, ct);

        public Task<StudentRecoveryTarget?> LockStudentForRecoveryAsync(string studentCode, DateTimeOffset now, CancellationToken ct)
        {
            var pair = Students.SingleOrDefault(x => x.Student.StudentCode == studentCode);
            if (pair.Student is null) return Task.FromResult<StudentRecoveryTarget?>(null);
            return Task.FromResult<StudentRecoveryTarget?>(Build(pair.Student, pair.Account));
        }

        public Task<StudentRecoveryTarget?> LockStudentByResetTokenHashAsync(string resetTokenHash, DateTimeOffset now, CancellationToken ct)
        {
            var otp = Otps.Values.SingleOrDefault(x => x.ResetTokenHash == resetTokenHash);
            if (otp is null) return Task.FromResult<StudentRecoveryTarget?>(null);
            var pair = Students.Single(x => x.Student.Id == otp.StudentId);
            return Task.FromResult<StudentRecoveryTarget?>(Build(pair.Student, pair.Account));
        }

        public Task<bool> IsSchoolEmailUniqueAsync(string schoolEmail, Guid excludeStudentId, CancellationToken ct) =>
            Task.FromResult(!Students.Any(x => x.Student.Id != excludeStudentId &&
                string.Equals(x.Student.SchoolEmail, schoolEmail, StringComparison.OrdinalIgnoreCase)));

        public Task AddOtpAsync(EmailPasswordResetOtp otp, CancellationToken ct)
        {
            Otps[otp.StudentId] = otp;
            return Task.CompletedTask;
        }

        public Task RevokeActiveForStudentAsync(Guid studentId, DateTimeOffset now, CancellationToken ct)
        {
            if (Otps.TryGetValue(studentId, out var otp)) otp.Revoke(now);
            return Task.CompletedTask;
        }

        public Task RemoveAdminResetRequestAsync(Guid studentId, CancellationToken ct)
        {
            ActiveAdminResetStudents.Remove(studentId);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken ct) => Task.CompletedTask;

        private StudentRecoveryTarget Build(Student student, UserAccount account)
        {
            var unique = !string.IsNullOrWhiteSpace(student.SchoolEmail) &&
                Students.Count(x => string.Equals(x.Student.SchoolEmail, student.SchoolEmail, StringComparison.OrdinalIgnoreCase)) == 1;
            Otps.TryGetValue(student.Id, out var otp);
            return new StudentRecoveryTarget(student, account, unique, ActiveAdminResetStudents.Contains(student.Id), otp);
        }
    }
}
