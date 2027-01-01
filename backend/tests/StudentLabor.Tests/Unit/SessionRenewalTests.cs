using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.Options;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.Authentication;
using Xunit;

namespace StudentLabor.Tests.Unit;

public sealed class SessionRenewalTests
{
    private static readonly DateTimeOffset SignedIn = new(2030, 1, 1, 8, 0, 0, TimeSpan.Zero);
    private static readonly Guid UserId = Guid.NewGuid();
    private readonly ControlledClock clock = new() { Now = SignedIn };
    private readonly TokenIssuer issuer;

    public SessionRenewalTests() => issuer = new(Options.Create(new JwtOptions
    {
        SigningKey = new string('k', 32), Minutes = 30, MaxSessionHours = 8
    }), clock);

    [Theory]
    [InlineData(14, false)]
    [InlineData(16, true)]
    public void RenewsOnlyAfterHalfOfTheLifetime(int minutesLater, bool renews)
    {
        clock.Now = SignedIn.AddMinutes(minutesLater);
        var renewed = issuer.TryRenew(UserId, UserRole.Student, 3, SignedIn, SignedIn.AddMinutes(30));
        Assert.Equal(renews, renewed is not null);
        if (renewed is null) return;

        Assert.Equal(clock.Now.AddMinutes(30), renewed.ExpiresAt);
        var claims = new JwtSecurityTokenHandler().ReadJwtToken(renewed.AccessToken).Claims.ToList();
        Assert.Equal(UserId.ToString(), claims.Single(x => x.Type == "sub").Value);
        Assert.Equal("3", claims.Single(x => x.Type == "session_version").Value);
        // The sign-in time is carried over, otherwise the maximum length would never be reached.
        Assert.Equal(SignedIn.ToUnixTimeSeconds().ToString(), claims.Single(x => x.Type == "auth_time").Value);
    }

    [Fact]
    public void NeverOutlivesTheMaximumSessionLength()
    {
        var limit = SignedIn.AddHours(8);
        clock.Now = limit.AddMinutes(-20);
        var last = issuer.TryRenew(UserId, UserRole.Admin, 0, SignedIn, limit.AddMinutes(-10));
        Assert.Equal(limit, last!.ExpiresAt);

        clock.Now = limit.AddMinutes(-5);
        Assert.Null(issuer.TryRenew(UserId, UserRole.Admin, 0, SignedIn, limit));
    }
}
