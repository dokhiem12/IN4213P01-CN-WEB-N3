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

    [Fact]
    public async Task AdminStudentsListFiltersByFacultyClassSearchAndReturnsTotalCount()
    {
        var facA = "Khoa Lọc A " + Guid.NewGuid().ToString("N")[..6];
        var facB = "Khoa Lọc B " + Guid.NewGuid().ToString("N")[..6];
        var fARes = await Send(HttpMethod.Post, "/api/admin/catalog/faculties", body: new CreateFacultyInput(facA));
        fARes.EnsureSuccessStatusCode();
        var fA = (await fARes.Content.ReadFromJsonAsync<AcademicFacultyDto>(JsonOptions))!;

        var fBRes = await Send(HttpMethod.Post, "/api/admin/catalog/faculties", body: new CreateFacultyInput(facB));
        fBRes.EnsureSuccessStatusCode();
        var fB = (await fBRes.Content.ReadFromJsonAsync<AcademicFacultyDto>(JsonOptions))!;

        (await Send(HttpMethod.Post, "/api/admin/catalog/classes", body: new CreateClassInput(fA.Id, "FLTA01"))).EnsureSuccessStatusCode();
        (await Send(HttpMethod.Post, "/api/admin/catalog/classes", body: new CreateClassInput(fA.Id, "FLTA02"))).EnsureSuccessStatusCode();
        (await Send(HttpMethod.Post, "/api/admin/catalog/classes", body: new CreateClassInput(fB.Id, "FLTB01"))).EnsureSuccessStatusCode();

        // Create 3 students in facA (2 in FLTA01, 1 in FLTA02) and 1 in facB (FLTB01).
        var prefix = "FLT" + Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
        async Task CreateSv(string code, string name, string cls, string fac)
        {
            var res = await Send(HttpMethod.Post, "/api/admin/students", body: new StudentInput(
                code, name, cls, fac, code.ToLowerInvariant(), "test-only-password"));
            res.EnsureSuccessStatusCode();
        }
        await CreateSv(prefix + "01", "Nguyễn Văn An", "FLTA01", facA);
        await CreateSv(prefix + "02", "Trần Thị Bình", "FLTA01", facA);
        await CreateSv(prefix + "03", "Nguyễn Văn Cường", "FLTA02", facA);
        await CreateSv(prefix + "04", "Nguyễn Văn An", "FLTB01", facB);

        async Task<StudentLabor.Application.Page<StudentDto>> GetList(string qs)
        {
            var res = await Send(HttpMethod.Get, "/api/admin/students" + qs);
            res.EnsureSuccessStatusCode();
            return (await res.Content.ReadFromJsonAsync<StudentLabor.Application.Page<StudentDto>>(JsonOptions))!;
        }

        // 1. Faculty-only (case-insensitive)
        var byFac = await GetList("?faculty=" + Uri.EscapeDataString(facA.ToLowerInvariant()));
        Assert.Equal(3, byFac.TotalCount);
        Assert.Equal(3, byFac.Items.Count);
        Assert.All(byFac.Items, s => Assert.Equal(facA, s.Faculty));

        // 2. Class-only (case-insensitive)
        var byClass = await GetList("?className=flta01");
        Assert.Equal(2, byClass.TotalCount);
        Assert.All(byClass.Items, s => Assert.Equal("FLTA01", s.ClassName));

        // 3. Combined search + faculty + className (AND)
        var combined = await GetList(
            "?search=" + Uri.EscapeDataString("Nguyễn Văn") +
            "&faculty=" + Uri.EscapeDataString(facA) +
            "&className=FLTA01");
        Assert.Equal(1, combined.TotalCount);
        var only = Assert.Single(combined.Items);
        Assert.Equal(prefix + "01", only.StudentCode);

        // 4. Legacy / non-catalog filter value returns 200 with 0 results (never 400)
        var legacy = await GetList("?faculty=" + Uri.EscapeDataString("Khoa Cũ Không Có") + "&className=LOPCU99");
        Assert.Equal(0, legacy.TotalCount);
        Assert.Empty(legacy.Items);

        // 5. Overly long faculty or className returns 400 BadRequest
        var tooLongFac = await Send(HttpMethod.Get, "/api/admin/students?faculty=" + new string('A', 121));
        Assert.Equal(HttpStatusCode.BadRequest, tooLongFac.StatusCode);
        var tooLongCls = await Send(HttpMethod.Get, "/api/admin/students?className=" + new string('B', 101));
        Assert.Equal(HttpStatusCode.BadRequest, tooLongCls.StatusCode);
    }

    [Fact]
    public async Task CatalogHardDeleteAndDeactivateLifecycleRespectsReferencesAndHistory()
    {
        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var facName = $"Khoa Quản Trị {suffix}";
        var fRes = await Send(HttpMethod.Post, "/api/admin/catalog/faculties", body: new CreateFacultyInput(facName));
        fRes.EnsureSuccessStatusCode();
        var faculty = (await fRes.Content.ReadFromJsonAsync<AcademicFacultyDto>(JsonOptions))!;
        Assert.True(faculty.CanDelete);

        var unusedClsRes = await Send(HttpMethod.Post, "/api/admin/catalog/classes",
            body: new CreateClassInput(faculty.Id, $"TMP{suffix}"));
        unusedClsRes.EnsureSuccessStatusCode();
        var unusedCls = (await unusedClsRes.Content.ReadFromJsonAsync<AcademicClassDto>(JsonOptions))!;
        Assert.True(unusedCls.CanDelete);

        var usedClsRes = await Send(HttpMethod.Post, "/api/admin/catalog/classes",
            body: new CreateClassInput(faculty.Id, $"USE{suffix}"));
        usedClsRes.EnsureSuccessStatusCode();
        var usedCls = (await usedClsRes.Content.ReadFromJsonAsync<AcademicClassDto>(JsonOptions))!;

        // Faculty cannot be deleted while it has child classes.
        var delFacWithChildren = await Send(HttpMethod.Delete, $"/api/admin/catalog/faculties/{faculty.Id}");
        Assert.Equal(HttpStatusCode.Conflict, delFacWithChildren.StatusCode);

        // Unused class deletes cleanly with 204.
        var delUnusedCls = await Send(HttpMethod.Delete, $"/api/admin/catalog/classes/{unusedCls.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delUnusedCls.StatusCode);

        // Attach a student to usedCls -> hard delete must fail 409.
        var svCode = $"CATDEL{suffix}";
        var svRes = await Send(HttpMethod.Post, "/api/admin/students", body: new StudentInput(
            svCode, "SV Tham Chiếu PG", usedCls.Name, facName, svCode.ToLowerInvariant(), "test-only-password"));
        svRes.EnsureSuccessStatusCode();
        var createdSv = (await svRes.Content.ReadFromJsonAsync<StudentDto>(JsonOptions))!;

        var delUsedCls = await Send(HttpMethod.Delete, $"/api/admin/catalog/classes/{usedCls.Id}");
        Assert.Equal(HttpStatusCode.Conflict, delUsedCls.StatusCode);

        // Deactivate usedCls -> excluded from active list, visible when includeInactive=true.
        var deactivateClsRes = await Send(HttpMethod.Put, $"/api/admin/catalog/classes/{usedCls.Id}/status",
            body: new SetCatalogStatusInput(false));
        deactivateClsRes.EnsureSuccessStatusCode();
        var deactivatedCls = (await deactivateClsRes.Content.ReadFromJsonAsync<AcademicClassDto>(JsonOptions))!;
        Assert.False(deactivatedCls.IsActive);
        Assert.False(deactivatedCls.CanDelete);
        Assert.True(deactivatedCls.UsageCount >= 1);

        var activeClasses = (await (await Send(HttpMethod.Get, $"/api/admin/catalog/classes?facultyId={faculty.Id}"))
            .Content.ReadFromJsonAsync<List<AcademicClassDto>>(JsonOptions))!;
        Assert.DoesNotContain(activeClasses, x => x.Id == usedCls.Id);

        var allClasses = (await (await Send(HttpMethod.Get, $"/api/admin/catalog/classes?facultyId={faculty.Id}&includeInactive=true"))
            .Content.ReadFromJsonAsync<List<AcademicClassDto>>(JsonOptions))!;
        Assert.Contains(allClasses, x => x.Id == usedCls.Id && !x.IsActive);

        // Recreating duplicate name of inactive class fails 409 with reactivation guidance.
        var dupRes = await Send(HttpMethod.Post, "/api/admin/catalog/classes",
            body: new CreateClassInput(faculty.Id, usedCls.Name.ToLowerInvariant()));
        Assert.Equal(HttpStatusCode.Conflict, dupRes.StatusCode);
        Assert.Contains("Kích hoạt lại", await dupRes.Content.ReadAsStringAsync());

        // Student in deactivated class can still update phone/name without being blocked; new student in same class fails 400.
        var editSvRes = await Send(HttpMethod.Put, $"/api/admin/students/{createdSv.Id}",
            body: new StudentUpdate("SV Tham Chiếu PG (Đổi SĐT)", usedCls.Name, facName, Phone: "0912345678"));
        editSvRes.EnsureSuccessStatusCode();
        var editedSv = (await editSvRes.Content.ReadFromJsonAsync<StudentDto>(JsonOptions))!;
        Assert.Equal("0912345678", editedSv.Phone);

        var blockedNewSv = await Send(HttpMethod.Post, "/api/admin/students", body: new StudentInput(
            $"CATBLK{suffix}", "SV Bị Chặn", usedCls.Name, facName, $"catblk{suffix.ToLowerInvariant()}", "test-only-password"));
        Assert.Equal(HttpStatusCode.BadRequest, blockedNewSv.StatusCode);

        // Mismatch report does NOT flag the deactivated catalog class.
        var mismatches = (await (await Send(HttpMethod.Get, "/api/admin/catalog/mismatches"))
            .Content.ReadFromJsonAsync<List<CatalogMismatchDto>>(JsonOptions))!;
        Assert.DoesNotContain(mismatches, x => x.Faculty == facName && x.ClassName == usedCls.Name);

        // Deactivate parent faculty -> reactivating class under inactive faculty fails 409.
        (await Send(HttpMethod.Put, $"/api/admin/catalog/faculties/{faculty.Id}/status",
            body: new SetCatalogStatusInput(false))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict,
            (await Send(HttpMethod.Put, $"/api/admin/catalog/classes/{usedCls.Id}/status",
                body: new SetCatalogStatusInput(true))).StatusCode);

        // Reactivate faculty then class -> succeeds.
        (await Send(HttpMethod.Put, $"/api/admin/catalog/faculties/{faculty.Id}/status",
            body: new SetCatalogStatusInput(true))).EnsureSuccessStatusCode();
        (await Send(HttpMethod.Put, $"/api/admin/catalog/classes/{usedCls.Id}/status",
            body: new SetCatalogStatusInput(true))).EnsureSuccessStatusCode();

        // Unused faculty can be hard-deleted with 204.
        var emptyFacRes = await Send(HttpMethod.Post, "/api/admin/catalog/faculties",
            body: new CreateFacultyInput($"Khoa Trống {suffix}"));
        emptyFacRes.EnsureSuccessStatusCode();
        var emptyFac = (await emptyFacRes.Content.ReadFromJsonAsync<AcademicFacultyDto>(JsonOptions))!;
        Assert.Equal(HttpStatusCode.NoContent,
            (await Send(HttpMethod.Delete, $"/api/admin/catalog/faculties/{emptyFac.Id}")).StatusCode);
    }
}
