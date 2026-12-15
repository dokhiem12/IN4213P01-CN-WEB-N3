using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Domain;
namespace StudentLabor.Infrastructure.Authentication;

public sealed class JwtOptions
{
    public string SigningKey { get; set; } = "";
    public string Issuer { get; set; } = "StudentLaborDemo";
    public string Audience { get; set; } = "StudentLaborWeb";
    public int Minutes { get; set; } = 30;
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
public sealed class TokenIssuer(IOptions<JwtOptions> options, TimeProvider clock) : ITokenIssuer
{
    public LoginDto Issue(UserAccount account)
    {
        var config = options.Value;
        var now = clock.GetUtcNow();
        var expiry = now.AddMinutes(config.Minutes);
        var token = new JwtSecurityToken(config.Issuer, config.Audience,
            [new Claim(JwtRegisteredClaimNames.Sub, account.Id.ToString()),
             new Claim("session_version", account.SessionVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)),
             new Claim(ClaimTypes.Role, account.Role.ToString())],
            now.UtcDateTime, expiry.UtcDateTime,
            new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config.SigningKey)), SecurityAlgorithms.HmacSha256));
        return new(new JwtSecurityTokenHandler().WriteToken(token), expiry, new(account.Id, account.Username, account.Role));
    }
}
