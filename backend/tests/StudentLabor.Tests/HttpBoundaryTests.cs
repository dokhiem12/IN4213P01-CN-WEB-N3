using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class HttpBoundaryTests(ApiTestFixture fixture) : IClassFixture<ApiTestFixture>
{
    [Theory]
    [InlineData("studentCode", "CHANGED-DEMO")]
    [InlineData("role", "Admin")]
    [InlineData("userId", "00000000-0000-0000-0000-000000000001")]
    [InlineData("totalRecognizedSessions", 999)]
    public async Task T03_AdminCannotInjectImmutableStudentFields(string field, object value)
    {
        var student = await fixture.Database.CreateStudent();
        var before = await fixture.Database.Use<IdentityService, StudentDto>(service => service.FindAsync(student.Id, default));
        var values = new Dictionary<string, object>
        {
            ["fullName"] = "CHANGED TEST DEMO", ["className"] = "CHANGED", ["faculty"] = "CHANGED", [field] = value
        };
        using var request = await Authenticated(HttpMethod.Put, $"/api/admin/students/{student.Id}", "demo.admin", values);
        using var response = await fixture.Client.SendAsync(request);
        await AssertProblem(response, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        Assert.Equal(before, await fixture.Database.Use<IdentityService, StudentDto>(service => service.FindAsync(student.Id, default)));
    }

    [Fact]
    public async Task T02_StudentCannotWriteAdminData()
    {
        var before = await fixture.Database.Use<LaborDbContext, int>(db => db.Students.CountAsync());
        using var request = await Authenticated(HttpMethod.Post, "/api/admin/students", "demo.student.a", new
        {
            studentCode = "HTTPTESTDEMO", fullName = "HTTP TEST DEMO", className = "DEMO", faculty = "DEMO",
            username = "http.test.demo", initialPassword = "test-only-password"
        });
        using var response = await fixture.Client.SendAsync(request);
        await AssertProblem(response, HttpStatusCode.Forbidden, "FORBIDDEN");
        Assert.Equal(before, await fixture.Database.Use<LaborDbContext, int>(db => db.Students.CountAsync()));
    }

    [Theory]
    [InlineData("POST", "certificates/00000000-0000-0000-0000-000000000001/collect")]
    [InlineData("GET", "certificates?filter=AwaitingCertificate")]
    [InlineData("POST", "students/{student}/certificate")]
    [InlineData("PUT", "students/{student}/labor-reduction")]
    [InlineData("POST", "activities/00000000-0000-0000-0000-000000000001/weather")]
    [InlineData("POST", "activities/00000000-0000-0000-0000-000000000001/work-areas/inspect")]
    [InlineData("DELETE", "activities/00000000-0000-0000-0000-000000000001/weather")]
    [InlineData("PUT", "activities/00000000-0000-0000-0000-000000000001/registrations/00000000-0000-0000-0000-000000000002/area-leader")]
    [InlineData("GET", "activities/00000000-0000-0000-0000-000000000001/registrations?late=true")]
    [InlineData("GET", "certificates/00000000-0000-0000-0000-000000000001")]
    [InlineData("POST", "certificates/00000000-0000-0000-0000-000000000001/revoke")]
    [InlineData("GET", "students/{student}/labor-reduction/history")]
    [InlineData("DELETE", "students/{student}/labor-reduction")]
    public async Task StudentCannotUseCompletionOrFieldOperations(string method, string route)
    {
        var student = await fixture.Database.CreateStudent();
        using var request = await Authenticated(new HttpMethod(method),
            "/api/admin/" + route.Replace("{student}", student.Id.ToString()), "demo.student.a",
            new { requiredSessions = 1, evidenceReference = "DEMO", condition = "HeavyRain", workArea = "DEMO" });
        using var response = await fixture.Client.SendAsync(request);
        await AssertProblem(response, HttpStatusCode.Forbidden, "FORBIDDEN");
        Assert.Equal(0, await fixture.Database.Use<LaborDbContext, int>(db => db.Reductions.CountAsync(x => x.StudentId == student.Id)));
    }

    [Fact]
    public async Task StudentReadsOwnCompletionProgress()
    {
        using var request = await Authenticated(HttpMethod.Get, "/api/students/me/completion", "demo.student.a", new { });
        using var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(18, body.RootElement.GetProperty("requiredSessions").GetInt32());
        Assert.Equal("InProgress", body.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task T02_ExpiredSignedTokenCannotWrite()
    {
        var config = fixture.Database.Configuration;
        var now = DateTime.UtcNow;
        var token = new JwtSecurityToken("tests", "tests",
            [new Claim("sub", fixture.Database.AdminId.ToString()), new Claim(ClaimTypes.Role, "Admin")],
            now.AddMinutes(-10), now.AddMinutes(-2), new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:SigningKey"]!)), SecurityAlgorithms.HmacSha256));
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/admin/activities")
        {
            Content = JsonContent.Create(new { title = "EXPIRED JWT TEST DEMO" })
        };
        request.Headers.Authorization = new("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
        var before = await fixture.Database.Use<LaborDbContext, int>(db => db.Activities.CountAsync());
        using var response = await fixture.Client.SendAsync(request);
        await AssertProblem(response, HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        Assert.Equal(before, await fixture.Database.Use<LaborDbContext, int>(db => db.Activities.CountAsync()));
    }

    [Fact]
    public async Task T05_ClientCannotSetActivityStatusDuringCreate()
    {
        var now = fixture.Database.Clock.GetUtcNow().AddDays(5);
        using var request = await Authenticated(HttpMethod.Post, "/api/admin/activities", "demo.admin", new
        {
            title = "HTTP TEST DEMO", description = "TEST DEMO", location = "DEMO", startAt = now,
            endAt = now.AddHours(2), creditSessions = 2, capacity = 1, status = "Open"
        });
        var before = await fixture.Database.Use<LaborDbContext, int>(db => db.Activities.CountAsync());
        using var response = await fixture.Client.SendAsync(request);
        await AssertProblem(response, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        Assert.Equal(before, await fixture.Database.Use<LaborDbContext, int>(db => db.Activities.CountAsync()));
    }

    private async Task<HttpRequestMessage> Authenticated(HttpMethod method, string path, string username, object body)
    {
        var login = await fixture.LoginAsync(username);
        var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", login!.AccessToken);
        return request;
    }

    private static async Task AssertProblem(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(code, problem.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(problem.RootElement.GetProperty("traceId").GetString()));
        Assert.DoesNotContain("stackTrace", problem.RootElement.GetRawText(), StringComparison.OrdinalIgnoreCase);
    }
}
