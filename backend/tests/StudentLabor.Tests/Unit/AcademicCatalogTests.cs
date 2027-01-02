using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Catalog;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Domain;
using Xunit;

namespace StudentLabor.Tests.Unit;

public sealed class AcademicCatalogTests
{
    [Fact]
    public async Task CreateFacultyAndClassRejectsCaseInsensitiveDuplicatesAndFiltersByFaculty()
    {
        var scenario = new ApplicationScenario();
        var cntt = await scenario.Catalog.CreateFacultyAsync(new("Công nghệ thông tin"), default);
        var kinhTe = await scenario.Catalog.CreateFacultyAsync(new("Kinh tế"), default);

        var dupFaculty = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Catalog.CreateFacultyAsync(new("công nghệ thông tin"), default));
        Assert.Equal("FACULTY_EXISTS", dupFaculty.Code);
        Assert.Equal(409, dupFaculty.Status);

        var c1 = await scenario.Catalog.CreateClassAsync(new(cntt.Id, "DHCNTT23A"), default);
        await scenario.Catalog.CreateClassAsync(new(kinhTe.Id, "DHKT23A"), default);

        var dupClass = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Catalog.CreateClassAsync(new(cntt.Id, "dhcntt23a"), default));
        Assert.Equal("CLASS_EXISTS", dupClass.Code);
        Assert.Equal(409, dupClass.Status);

        var cnttClasses = await scenario.Catalog.ListClassesAsync(cntt.Id, default);
        var only = Assert.Single(cnttClasses);
        Assert.Equal(c1.Id, only.Id);
        Assert.Equal("DHCNTT23A", only.Name);
    }

    [Fact]
    public async Task StudentAndActivityValidationEnforcesValidFacultyClassPairAndCanonicalizesNames()
    {
        var scenario = new ApplicationScenario();
        var cntt = await scenario.Catalog.CreateFacultyAsync(new("Công nghệ thông tin"), default);
        var kinhTe = await scenario.Catalog.CreateFacultyAsync(new("Kinh tế"), default);
        await scenario.Catalog.CreateClassAsync(new(cntt.Id, "DHCNTT23A"), default);
        await scenario.Catalog.CreateClassAsync(new(kinhTe.Id, "DHKT23A"), default);

        // Wrong pair (Kinh tế class under CNTT faculty) is rejected on student update.
        var badStudent = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Identity.UpdateAsync(scenario.Store.Student.Id,
                new("Sinh viên A", "DHKT23A", "Công nghệ thông tin"), default));
        Assert.Equal("VALIDATION_ERROR", badStudent.Code);
        Assert.Contains("className", badStudent.FieldErrors!.Keys);

        // Valid pair with different casing is canonicalized.
        var updated = await scenario.Identity.UpdateAsync(scenario.Store.Student.Id,
            new("Sinh viên A", "dhcntt23a", "công nghệ thông tin"), default);
        Assert.Equal("Công nghệ thông tin", updated.Faculty);
        Assert.Equal("DHCNTT23A", updated.ClassName);

        // Activity specifying EligibleClassName without EligibleFaculty is rejected.
        var start = scenario.Clock.GetUtcNow().AddDays(2);
        var classWithoutFaculty = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Activities.CreateAsync(Guid.NewGuid(), new ActivityInput(
                "Đợt DEMO", "Mô tả", "Khu A", start, start.AddHours(2), 2, 10,
                EligibleClassName: "DHCNTT23A"), default));
        Assert.Equal("VALIDATION_ERROR", classWithoutFaculty.Code);
        Assert.Contains("eligibleFaculty", classWithoutFaculty.FieldErrors!.Keys);

        // Activity specifying mismatched faculty/class pair is rejected.
        var mismatchedActivity = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Activities.CreateAsync(Guid.NewGuid(), new ActivityInput(
                "Đợt DEMO", "Mô tả", "Khu A", start, start.AddHours(2), 2, 10,
                EligibleFaculty: "Công nghệ thông tin", EligibleClassName: "DHKT23A"), default));
        Assert.Equal("VALIDATION_ERROR", mismatchedActivity.Code);
        Assert.Contains("eligibleClassName", mismatchedActivity.FieldErrors!.Keys);

        // Valid activity pair succeeds with canonical names.
        var created = await scenario.Activities.CreateAsync(Guid.NewGuid(), new ActivityInput(
            "Đợt DEMO", "Mô tả", "Khu A", start, start.AddHours(2), 2, 10,
            EligibleFaculty: "công nghệ thông tin", EligibleClassName: "dhcntt23a"), default);
        Assert.Equal("Công nghệ thông tin", created.EligibleFaculty);
        Assert.Equal("DHCNTT23A", created.EligibleClassName);
    }

    [Fact]
    public async Task MismatchReportListsSimilarLegacyNamesSeparatelyWithoutAutoMerging()
    {
        var scenario = new ApplicationScenario();
        var cntt = await scenario.Catalog.CreateFacultyAsync(new("Công nghệ thông tin"), default);
        await scenario.Catalog.CreateClassAsync(new(cntt.Id, "DHCNTT23A"), default);

        // Legacy students with near-identical names (trailing space, hyphen) stay untouched and reported separately.
        scenario.Store.ExtraStudents.Add(new Student
        {
            UserId = Guid.NewGuid(), StudentCode = "OLD1", FullName = "SV Cũ 1",
            Faculty = "Công nghệ thông tin", ClassName = "DHCNTT23A "
        });
        scenario.Store.ExtraStudents.Add(new Student
        {
            UserId = Guid.NewGuid(), StudentCode = "OLD2", FullName = "SV Cũ 2",
            Faculty = "Công nghệ thông tin", ClassName = "DHCNTT23-A"
        });
        scenario.Store.ExtraStudents.Add(new Student
        {
            UserId = Guid.NewGuid(), StudentCode = "OLD3", FullName = "SV Cũ 3",
            Faculty = "Khoa Cũ Chưa Có", ClassName = "LOPCU1"
        });

        var mismatches = await scenario.Catalog.GetMismatchesAsync(default);
        Assert.Contains(mismatches, x => x.SourceType == "Student" && x.ClassName == "DHCNTT23A " && x.AffectedCount == 1);
        Assert.Contains(mismatches, x => x.SourceType == "Student" && x.ClassName == "DHCNTT23-A" && x.AffectedCount == 1);
        Assert.Contains(mismatches, x => x.SourceType == "Student" && x.Faculty == "Khoa Cũ Chưa Có" && x.AffectedCount == 1);
        Assert.Equal("DHCNTT23A ", scenario.Store.ExtraStudents[0].ClassName);
        Assert.Equal("DHCNTT23-A", scenario.Store.ExtraStudents[1].ClassName);
    }

    [Fact]
    public async Task ListStudentsFiltersByFacultyClassAndSearchWithTotalCountAndInputValidation()
    {
        var scenario = new ApplicationScenario();
        scenario.Store.ExtraStudents.AddRange([
            new Student { UserId = Guid.NewGuid(), StudentCode = "SV101", FullName = "Nguyễn Văn An", Faculty = "Công nghệ thông tin", ClassName = "DHCNTT23A" },
            new Student { UserId = Guid.NewGuid(), StudentCode = "SV102", FullName = "Trần Thị Bình", Faculty = "Công nghệ thông tin", ClassName = "DHCNTT23A" },
            new Student { UserId = Guid.NewGuid(), StudentCode = "SV103", FullName = "Nguyễn Văn Cường", Faculty = "Công nghệ thông tin", ClassName = "DHCNTT23B" },
            new Student { UserId = Guid.NewGuid(), StudentCode = "SV201", FullName = "Nguyễn Văn An", Faculty = "Kinh tế", ClassName = "DHKT23A" },
            new Student { UserId = Guid.NewGuid(), StudentCode = "SV999", FullName = "SV Cũ", Faculty = "Khoa Cũ", ClassName = "LOPCU" }
        ]);

        // Faculty only (case-insensitive, trimmed)
        var byFac = await scenario.Identity.ListAsync(null, 1, default, faculty: "  công nghệ thông tin  ");
        Assert.Equal(3, byFac.TotalCount);
        Assert.Equal(3, byFac.Items.Count);

        // Class only
        var byCls = await scenario.Identity.ListAsync(null, 1, default, className: "dhcntt23a");
        Assert.Equal(2, byCls.TotalCount);

        // Combined search + faculty + className (AND)
        var combined = await scenario.Identity.ListAsync("Nguyễn Văn", 1, default, "Công nghệ thông tin", "DHCNTT23A");
        Assert.Equal(1, combined.TotalCount);
        Assert.Equal("SV101", Assert.Single(combined.Items).StudentCode);

        // Legacy non-catalog faculty/class filter succeeds without 400
        var legacy = await scenario.Identity.ListAsync(null, 1, default, "Khoa Cũ", "LOPCU");
        Assert.Equal(1, legacy.TotalCount);
        Assert.Equal("SV999", Assert.Single(legacy.Items).StudentCode);

        var unknown = await scenario.Identity.ListAsync(null, 1, default, "Không Tồn Tại");
        Assert.Equal(0, unknown.TotalCount);
        Assert.Empty(unknown.Items);

        // Overly long or control-character filters fail with 400 VALIDATION_ERROR
        var longFac = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Identity.ListAsync(null, 1, default, faculty: new string('A', 121)));
        Assert.Equal("VALIDATION_ERROR", longFac.Code);
        Assert.Contains("faculty", longFac.FieldErrors!.Keys);

        var longCls = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Identity.ListAsync(null, 1, default, className: new string('B', 101)));
        Assert.Equal("VALIDATION_ERROR", longCls.Code);
        Assert.Contains("className", longCls.FieldErrors!.Keys);

        var badCtrl = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Identity.ListAsync(null, 1, default, faculty: "CNTT\0"));
        Assert.Equal("VALIDATION_ERROR", badCtrl.Code);
        Assert.Contains("faculty", badCtrl.FieldErrors!.Keys);
    }
}
