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
}
