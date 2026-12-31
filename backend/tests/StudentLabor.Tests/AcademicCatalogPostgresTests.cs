using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Catalog;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class AcademicCatalogPostgresTests(ApiTestFixture fixture) : IClassFixture<ApiTestFixture>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private async Task<HttpResponseMessage> Send(HttpMethod method, string path, string user = "admin", object? body = null)
    {
        var session = await fixture.LoginAsync(user);
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new("Bearer", session.AccessToken);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await fixture.Client.SendAsync(request);
    }

    [Fact]
    public async Task CatalogApiEnforcesAdminAuthUniquenessPairValidationAndLegacyMismatchReporting()
    {
        // Student cannot access catalog endpoints.
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, "/api/admin/catalog/faculties", "sinhvien1")).StatusCode);

        // Create faculties and classes; case-insensitive duplicates fail with 409.
        var f1Res = await Send(HttpMethod.Post, "/api/admin/catalog/faculties", body: new CreateFacultyInput("Công nghệ thông tin"));
        f1Res.EnsureSuccessStatusCode();
        var f1 = (await f1Res.Content.ReadFromJsonAsync<AcademicFacultyDto>(JsonOptions))!;
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, "/api/admin/catalog/faculties", body: new CreateFacultyInput("công nghệ thông tin"))).StatusCode);

        var f2Res = await Send(HttpMethod.Post, "/api/admin/catalog/faculties", body: new CreateFacultyInput("Kinh tế"));
        f2Res.EnsureSuccessStatusCode();
        var f2 = (await f2Res.Content.ReadFromJsonAsync<AcademicFacultyDto>(JsonOptions))!;

        (await Send(HttpMethod.Post, "/api/admin/catalog/classes", body: new CreateClassInput(f1.Id, "DHCNTT23A"))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, "/api/admin/catalog/classes", body: new CreateClassInput(f1.Id, "dhcntt23a"))).StatusCode);
        (await Send(HttpMethod.Post, "/api/admin/catalog/classes", body: new CreateClassInput(f2.Id, "DHKT23A"))).EnsureSuccessStatusCode();

        // Student creation rejects mismatched pair and accepts valid pair.
        var badStudent = await Send(HttpMethod.Post, "/api/admin/students", body: new StudentInput(
            "CATBAD1", "SV Sai Cặp", "DHKT23A", "Công nghệ thông tin", "cat.bad1", "test-only-password"));
        Assert.Equal(HttpStatusCode.BadRequest, badStudent.StatusCode);

        var okStudent = await Send(HttpMethod.Post, "/api/admin/students", body: new StudentInput(
            "CATOK1", "SV Đúng Cặp", "dhcntt23a", "công nghệ thông tin", "cat.ok1", "test-only-password"));
        okStudent.EnsureSuccessStatusCode();
        var createdStudent = (await okStudent.Content.ReadFromJsonAsync<StudentDto>(JsonOptions))!;
        Assert.Equal("Công nghệ thông tin", createdStudent.Faculty);
        Assert.Equal("DHCNTT23A", createdStudent.ClassName);

        // Insert legacy student rows directly with similar names (never auto-merged).
        await fixture.Database.Use<LaborDbContext, int>(async db =>
        {
            var u1 = new UserAccount { Username = "legacy.space", PasswordHash = "x", Role = UserRole.Student, CreatedAt = fixture.Database.Clock.GetUtcNow() };
            var u2 = new UserAccount { Username = "legacy.hyphen", PasswordHash = "x", Role = UserRole.Student, CreatedAt = fixture.Database.Clock.GetUtcNow() };
            db.AddRange(u1, u2,
                new Student { UserId = u1.Id, StudentCode = "LEG01", FullName = "Legacy 1", Faculty = "Công nghệ thông tin", ClassName = "DHCNTT23A " },
                new Student { UserId = u2.Id, StudentCode = "LEG02", FullName = "Legacy 2", Faculty = "Công nghệ thông tin", ClassName = "DHCNTT23-A" });
            return await db.SaveChangesAsync();
        });

        var mismatchRes = await Send(HttpMethod.Get, "/api/admin/catalog/mismatches");
        mismatchRes.EnsureSuccessStatusCode();
        var mismatches = (await mismatchRes.Content.ReadFromJsonAsync<List<CatalogMismatchDto>>(JsonOptions))!;
        Assert.Contains(mismatches, x => x.SourceType == "Student" && x.ClassName == "DHCNTT23A " && x.AffectedCount == 1);
        Assert.Contains(mismatches, x => x.SourceType == "Student" && x.ClassName == "DHCNTT23-A" && x.AffectedCount == 1);
    }
}
