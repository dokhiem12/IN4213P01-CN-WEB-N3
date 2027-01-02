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

    [Fact]
    public async Task DeleteFacultyAndClassSucceedsWhenUnusedAndRejectsWith409WhenReferenced()
    {
        var scenario = new ApplicationScenario();
        var fac = await scenario.Catalog.CreateFacultyAsync(new("Khoa Xóa Thử"), default);
        var clsUnused = await scenario.Catalog.CreateClassAsync(new(fac.Id, "LOPTRONG"), default);
        var clsStudent = await scenario.Catalog.CreateClassAsync(new(fac.Id, "LOPSV"), default);
        var clsPriority = await scenario.Catalog.CreateClassAsync(new(fac.Id, "LOPUUTIEN"), default);
        var clsRequest = await scenario.Catalog.CreateClassAsync(new(fac.Id, "LOPYEUCAU"), default);
        var clsNotice = await scenario.Catalog.CreateClassAsync(new(fac.Id, "LOPTHONGBAO"), default);

        // Faculty with child classes cannot be deleted.
        var facHasChildren = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Catalog.DeleteFacultyAsync(fac.Id, default));
        Assert.Equal(409, facHasChildren.Status);
        Assert.Equal("FACULTY_IN_USE", facHasChildren.Code);
        Assert.Contains("lớp trực thuộc", facHasChildren.Message);

        // Unused class can be deleted cleanly.
        var deletedLabel = await scenario.Catalog.DeleteClassAsync(clsUnused.Id, default);
        Assert.Equal("LOPTRONG · Khoa Xóa Thử", deletedLabel);
        Assert.DoesNotContain(scenario.Store.AcademicClasses, x => x.Id == clsUnused.Id);

        // Referenced by student -> 409 CLASS_IN_USE.
        scenario.Store.ExtraStudents.Add(new Student
        {
            UserId = Guid.NewGuid(), StudentCode = "REF01", FullName = "SV Tham Chiếu",
            Faculty = "Khoa Xóa Thử", ClassName = "LOPSV"
        });
        var studentRefErr = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Catalog.DeleteClassAsync(clsStudent.Id, default));
        Assert.Equal(409, studentRefErr.Status);
        Assert.Equal("CLASS_IN_USE", studentRefErr.Code);
        Assert.Contains("1 sinh viên", studentRefErr.Message);

        // Referenced by activity PriorityClassName -> 409 CLASS_IN_USE.
        scenario.Store.ExtraActivities.Add(new LaborActivity
        {
            Title = "Đợt ưu tiên", Description = "Mô tả", Location = "Sân A",
            StartAt = scenario.Clock.GetUtcNow().AddDays(2), EndAt = scenario.Clock.GetUtcNow().AddDays(2).AddHours(2),
            Capacity = 10, CreditSessions = 1, PriorityClassName = "LOPUUTIEN"
        });
        var prioRefErr = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Catalog.DeleteClassAsync(clsPriority.Id, default));
        Assert.Equal(409, prioRefErr.Status);
        Assert.Equal("CLASS_IN_USE", prioRefErr.Code);
        Assert.Contains("1 đợt lao động", prioRefErr.Message);

        // Referenced by ClassRegistrationRequest -> 409 CLASS_IN_USE.
        scenario.Store.ClassRequests.Add(new ClassRegistrationRequest
        {
            RepresentativeStudentId = Guid.NewGuid(),
            Faculty = "Khoa Xóa Thử",
            ClassName = "LOPYEUCAU",
            Title = "Yêu cầu lớp",
            PreferredDate = new DateOnly(2030, 5, 1),
            PreferredSession = ClassRequestSession.Morning
        });
        var reqRefErr = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Catalog.DeleteClassAsync(clsRequest.Id, default));
        Assert.Equal(409, reqRefErr.Status);
        Assert.Equal("CLASS_IN_USE", reqRefErr.Code);
        Assert.Contains("1 yêu cầu theo lớp", reqRefErr.Message);

        // Referenced by ActivityAnnouncement -> 409 CLASS_IN_USE.
        scenario.Store.Announcements.Add(new ActivityAnnouncement
        {
            ActivityId = scenario.Store.Activity.Id,
            Kind = AnnouncementKind.Invitation,
            Faculty = "Khoa Xóa Thử",
            ClassName = "LOPTHONGBAO",
            RecipientCount = 5,
            SentBy = Guid.NewGuid(),
            SentAt = scenario.Clock.GetUtcNow()
        });
        var annRefErr = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Catalog.DeleteClassAsync(clsNotice.Id, default));
        Assert.Equal(409, annRefErr.Status);
        Assert.Equal("CLASS_IN_USE", annRefErr.Code);
        Assert.Contains("1 thông báo đợt", annRefErr.Message);

        // Completely unused faculty can be deleted cleanly.
        var emptyFac = await scenario.Catalog.CreateFacultyAsync(new("Khoa Trống Hoàn Toàn"), default);
        var deletedFacName = await scenario.Catalog.DeleteFacultyAsync(emptyFac.Id, default);
        Assert.Equal("Khoa Trống Hoàn Toàn", deletedFacName);
        Assert.DoesNotContain(scenario.Store.Faculties, x => x.Id == emptyFac.Id);
    }

    [Fact]
    public async Task DeactivateAndReactivatePreservesUnchangedEditsBlocksNewAssignmentsAndAvoidsFalseMismatches()
    {
        var scenario = new ApplicationScenario();
        var fac = await scenario.Catalog.CreateFacultyAsync(new("Khoa Lưu Trữ"), default);
        var cls1 = await scenario.Catalog.CreateClassAsync(new(fac.Id, "DHARCH01"), default);
        var cls2 = await scenario.Catalog.CreateClassAsync(new(fac.Id, "DHARCH02"), default);

        // Move unit student to (Khoa Lưu Trữ, DHARCH01) while active.
        await scenario.Identity.UpdateAsync(scenario.Store.Student.Id,
            new("Sinh viên Lưu Trữ", "DHARCH01", "Khoa Lưu Trữ"), default);

        // Create activity targeting (Khoa Lưu Trữ, DHARCH01) while active.
        var start = scenario.Clock.GetUtcNow().AddDays(3);
        var act = await scenario.Activities.CreateAsync(Guid.NewGuid(), new ActivityInput(
            "Đợt Lưu Trữ", "Mô tả ban đầu", "Khu A", start, start.AddHours(2), 1, 10,
            EligibleFaculty: "Khoa Lưu Trữ", EligibleClassName: "DHARCH01"), default);

        // Deactivate cls1.
        var deactivatedCls = await scenario.Catalog.SetClassStatusAsync(cls1.Id, false, default);
        Assert.False(deactivatedCls.IsActive);
        Assert.DoesNotContain(await scenario.Catalog.ListClassesAsync(fac.Id, includeInactive: false, default), x => x.Id == cls1.Id);
        Assert.Contains(await scenario.Catalog.ListClassesAsync(fac.Id, includeInactive: true, default), x => x.Id == cls1.Id && !x.IsActive);

        // Duplicate creation against inactive class returns 409 with reactivation guidance.
        var dupInactiveCls = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Catalog.CreateClassAsync(new(fac.Id, "dharch01"), default));
        Assert.Equal(409, dupInactiveCls.Status);
        Assert.Equal("CLASS_EXISTS", dupInactiveCls.Code);
        Assert.Contains("Kích hoạt lại", dupInactiveCls.Message);

        // Unrelated edit on student keeping deactivated (Khoa Lưu Trữ, DHARCH01) succeeds.
        var editedStudent = await scenario.Identity.UpdateAsync(scenario.Store.Student.Id,
            new("Sinh viên Lưu Trữ (đã đổi tên)", "DHARCH01", "Khoa Lưu Trữ", Phone: "0901234567"), default);
        Assert.Equal("0901234567", editedStudent.Phone);
        Assert.Equal("DHARCH01", editedStudent.ClassName);

        // Unrelated edit on activity keeping deactivated audience succeeds.
        var editedAct = await scenario.Activities.UpdateAsync(act.Id, new ActivityInput(
            "Đợt Lưu Trữ (đã cập nhật)", "Mô tả mới", "Khu B", start, start.AddHours(2), 1, 15,
            EligibleFaculty: "Khoa Lưu Trữ", EligibleClassName: "DHARCH01"), default);
        Assert.Equal("Khu B", editedAct.Location);
        Assert.Equal("DHARCH01", editedAct.EligibleClassName);

        // Creating a NEW student or NEW activity in deactivated class fails 400.
        var newStudentErr = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Identity.CreateAsync(new StudentInput(
                "ARCHNEW1", "SV Mới", "DHARCH01", "Khoa Lưu Trữ", "arch.new1", "SafePass123"), default));
        Assert.Equal("VALIDATION_ERROR", newStudentErr.Code);

        var newActErr = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Activities.CreateAsync(Guid.NewGuid(), new ActivityInput(
                "Đợt Mới", "Mô tả", "Khu A", start, start.AddHours(2), 1, 10,
                EligibleFaculty: "Khoa Lưu Trữ", EligibleClassName: "DHARCH01"), default));
        Assert.Equal("VALIDATION_ERROR", newActErr.Code);

        // Deactivated catalog item is NOT flagged as a legacy mismatch.
        var mismatches = await scenario.Catalog.GetMismatchesAsync(default);
        Assert.DoesNotContain(mismatches, x => x.Faculty == "Khoa Lưu Trữ" || x.ClassName == "DHARCH01");

        // Deactivate parent faculty: hides cls2 without overwriting cls2.IsActive; blocks reactivating cls1.
        await scenario.Catalog.SetFacultyStatusAsync(fac.Id, false, default);
        Assert.Empty(await scenario.Catalog.ListClassesAsync(fac.Id, includeInactive: false, default));
        var dupInactiveFac = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Catalog.CreateFacultyAsync(new("khoa lưu trữ"), default));
        Assert.Equal(409, dupInactiveFac.Status);
        Assert.Contains("Kích hoạt lại", dupInactiveFac.Message);

        var reactivateUnderInactiveFac = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Catalog.SetClassStatusAsync(cls1.Id, true, default));
        Assert.Equal(409, reactivateUnderInactiveFac.Status);
        Assert.Equal("FACULTY_INACTIVE", reactivateUnderInactiveFac.Code);

        // Reactivating parent faculty restores cls2 automatically while keeping cls1 inactive until explicitly reactivated.
        await scenario.Catalog.SetFacultyStatusAsync(fac.Id, true, default);
        var activeAfterRestore = await scenario.Catalog.ListClassesAsync(fac.Id, includeInactive: false, default);
        var restoredOnly = Assert.Single(activeAfterRestore);
        Assert.Equal(cls2.Id, restoredOnly.Id);

        var reactivatedCls = await scenario.Catalog.SetClassStatusAsync(cls1.Id, true, default);
        Assert.True(reactivatedCls.IsActive);
    }

    [Fact]
    public async Task DeleteStudentSucceedsWhenUnusedAndRejectsWith409WhenReferenced()
    {
        var scenario = new ApplicationScenario();
        var student = scenario.Store.Student;

        // Missing student -> 404.
        var missing = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Identity.DeleteAsync(Guid.NewGuid(), default));
        Assert.Equal(404, missing.Status);
        Assert.Equal("STUDENT_NOT_FOUND", missing.Code);

        // With registration -> 409 STUDENT_IN_USE guiding admin to Khóa tài khoản.
        scenario.Store.Registrations.Add(new LaborRegistration
        {
            ActivityId = scenario.Store.Activity.Id,
            StudentId = student.Id,
            Status = RegistrationStatus.Registered,
            RegisteredAt = scenario.Clock.GetUtcNow()
        });
        var inUse = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Identity.DeleteAsync(student.Id, default));
        Assert.Equal(409, inUse.Status);
        Assert.Equal("STUDENT_IN_USE", inUse.Code);
        Assert.Contains("1 đăng ký lao động", inUse.Message);
        Assert.Contains("Khóa tài khoản", inUse.Message);
        Assert.Empty(scenario.Store.DeletedStudentIds);

        // With zero references -> deletes both student and linked user account.
        scenario.Store.Registrations.Clear();
        var label = await scenario.Identity.DeleteAsync(student.Id, default);
        Assert.Equal($"{student.StudentCode} · {student.FullName}", label);
        Assert.Contains(student.Id, scenario.Store.DeletedStudentIds);
        Assert.Contains(student.UserId, scenario.Store.DeletedUserIds);
    }
}
