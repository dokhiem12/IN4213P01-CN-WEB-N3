using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class SignupTests(ApiTestFixture fixture) : IClassFixture<ApiTestFixture>
{
    private const string Register = "/api/auth/register";
    private const string Pending = "/api/admin/signups";
    private static SignupInput Input(string code) =>
        new(code, "Sinh viên DEMO", "TEST", "DEMO", code + "@example.edu", "test-only-password");

    private async Task<HttpResponseMessage> Review(HttpMethod method, string path, string user = "demo.admin")
    {
        var session = await fixture.LoginAsync(user);
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new("Bearer", session.AccessToken);
        return await fixture.Client.SendAsync(request);
    }

    [Fact]
    public async Task StudentMustBeReviewedOnceBeforeLogin()
    {
        var input = Input("SVDEMO99");
        var credentials = new { username = input.StudentCode, password = input.Password };
        var requests = await Task.WhenAll(fixture.Client.PostAsJsonAsync(Register, input),
            fixture.Client.PostAsJsonAsync(Register, input with { StudentCode = " svdemo99 " }));
        Assert.Single(requests, x => x.StatusCode == HttpStatusCode.Accepted);
        Assert.Single(requests, x => x.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(HttpStatusCode.Unauthorized, (await fixture.Client.PostAsJsonAsync("/api/auth/login", credentials)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await fixture.Client.GetAsync(Pending)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Review(HttpMethod.Get, Pending, "demo.student.a")).StatusCode);
        using var list = await Review(HttpMethod.Get, Pending);
        var raw = await list.Content.ReadAsStringAsync();
        Assert.DoesNotContain("password", raw, StringComparison.OrdinalIgnoreCase);
        var row = (await list.Content.ReadFromJsonAsync<Page<SignupDto>>())!.Items.Single(x => x.StudentCode == input.StudentCode);
        Assert.Equal("svdemo99@example.edu", row.Email);
        var approve = $"{Pending}/{row.Id}/approve";
        Assert.Equal(HttpStatusCode.Forbidden, (await Review(HttpMethod.Post, approve, "demo.student.a")).StatusCode);
        var decisions = await Task.WhenAll(Review(HttpMethod.Post, approve), Review(HttpMethod.Post, approve));
        Assert.Single(decisions, x => x.StatusCode == HttpStatusCode.NoContent);
        Assert.Single(decisions, x => x.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.NotFound);
        using var login = await fixture.Client.PostAsJsonAsync("/api/auth/login", credentials);
        login.EnsureSuccessStatusCode();
        var result = await login.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Student", result.GetProperty("account").GetProperty("role").GetString());
        Assert.Equal(1, await fixture.Database.Use<LaborDbContext, int>(db => db.Students.CountAsync(x => x.StudentCode == input.StudentCode)));
        Assert.Equal(HttpStatusCode.Conflict, (await fixture.Client.PostAsJsonAsync(Register, input)).StatusCode);
    }

    [Fact]
    public async Task RejectionRemovesRequestWithoutCreatingCredentialsAndAllowsRetry()
    {
        var input = Input("SVDEMO98");
        Assert.Equal(HttpStatusCode.Accepted, (await fixture.Client.PostAsJsonAsync(Register, input)).StatusCode);
        var signup = await fixture.Database.Use<LaborDbContext, StudentLabor.Domain.StudentSignup>(
            db => db.Signups.SingleAsync(x => x.StudentCode == input.StudentCode));
        Assert.NotEqual(input.Password, signup.PasswordHash);
        var reject = $"{Pending}/{signup.Id}/reject";
        Assert.Equal(HttpStatusCode.Forbidden, (await Review(HttpMethod.Post, reject, "demo.student.a")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Review(HttpMethod.Post, reject)).StatusCode);
        Assert.False(await fixture.Database.Use<LaborDbContext, bool>(db => db.Users.AnyAsync(x => x.Id == signup.Id)));
        Assert.Equal(HttpStatusCode.Accepted, (await fixture.Client.PostAsJsonAsync(Register, input)).StatusCode);
    }

    [Fact]
    public async Task CannotChooseRoleOrBypassValidation()
    {
        var response = await fixture.Client.PostAsJsonAsync(Register, new { role = "Admin", studentCode = "TEST",
            fullName = "TEST", className = "TEST", faculty = "TEST", email = "test@example.edu", password = "test-only-password" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await Assert.ThrowsAsync<AppException>(() => fixture.Database.Use<SignupService, bool>(async service =>
        {
            await service.RegisterAsync(Input("NOT VALID") with { Email = "test", Password = "short" }, default);
            return true;
        }));
        Assert.Equal(400, error.Status);
        Assert.Equal(3, error.FieldErrors!.Count);
    }
}
