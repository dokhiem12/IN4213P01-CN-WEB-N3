using StudentLabor.Application;
using StudentLabor.Infrastructure.Authentication;
using Xunit;

namespace StudentLabor.Tests.Unit;

public sealed class LoginAttemptGuardTests
{
    [Fact]
    public void SharedIpFortyAccountsSucceedWhileRepeatedFailuresLockOnlyTargetAccount()
    {
        var guard = new LoginAttemptGuard();
        var now = new DateTimeOffset(2026, 12, 24, 15, 0, 0, TimeSpan.Zero);

        for (var i = 1; i <= 40; i++)
        {
            var user = $"demo.student.{i}";
            guard.EnsureAllowed(user, now);
            guard.RecordSuccess(user);
        }

        for (var attempt = 0; attempt < 5; attempt++)
        {
            guard.EnsureAllowed("demo.student.1", now);
            guard.RecordFailure("demo.student.1", now);
        }

        var locked = Assert.Throws<AppException>(() => guard.EnsureAllowed("demo.student.1", now));
        Assert.Equal("TOO_MANY_LOGIN_ATTEMPTS", locked.Code);
        Assert.Equal(429, locked.Status);
        Assert.Equal(60, locked.RetryAfterSeconds);

        var laterLocked = Assert.Throws<AppException>(() => guard.EnsureAllowed("demo.student.1", now.AddSeconds(25)));
        Assert.Equal(35, laterLocked.RetryAfterSeconds);

        // Other accounts remain unaffected.
        guard.EnsureAllowed("demo.student.2", now);

        // After cooldown elapses, the target account can attempt login again.
        guard.EnsureAllowed("demo.student.1", now.AddMinutes(1).AddSeconds(1));
    }

    [Fact]
    public void SuccessfulLoginResetsConsecutiveFailures()
    {
        var guard = new LoginAttemptGuard();
        var now = new DateTimeOffset(2026, 12, 24, 15, 0, 0, TimeSpan.Zero);

        for (var i = 0; i < 4; i++)
            guard.RecordFailure("demo.student.1", now);

        guard.RecordSuccess("demo.student.1");

        for (var i = 0; i < 4; i++)
        {
            guard.EnsureAllowed("demo.student.1", now);
            guard.RecordFailure("demo.student.1", now);
        }

        guard.EnsureAllowed("demo.student.1", now);
    }
}
