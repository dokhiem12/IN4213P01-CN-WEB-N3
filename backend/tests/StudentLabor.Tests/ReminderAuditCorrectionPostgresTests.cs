using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Audit;
using StudentLabor.Application.Features.Corrections;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Application.Features.Reminders;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

// docs/08 on a real PostgreSQL database: reminders, audit entries written by the HTTP filter and correction slips.
[Trait("Category", "Postgres")]
public sealed class ReminderAuditCorrectionPostgresTests(ApiTestFixture fixture) : IClassFixture<ApiTestFixture>
{
    private PostgresTestDatabase Database => fixture.Database;

    [Fact]
    public async Task ActiveRegistrationsAreRemindedOnceTwoDaysBeforeTheStart()
    {
        var activity = await Database.CreateActivity(capacity: 3);
        var early = await Database.CreateStudent();
        var cancelled = await Database.CreateStudent();
        var late = await Database.CreateStudent();
        await Register(early, activity.Id);
        var dropped = await Register(cancelled, activity.Id);
        await Database.Use<RegistrationService, RegistrationDto>(service =>
            service.CancelAsync(cancelled.UserId, activity.Id, dropped.Id, default));

        Database.Clock.Now = activity.StartAt.AddHours(-47);
        await Register(late, activity.Id);
        await SendReminders();
        await SendReminders();

        Assert.Equal(1, await Notifications(early.UserId, NotificationType.ActivityReminder, activity.Id));
        Assert.Equal(0, await Notifications(cancelled.UserId, NotificationType.ActivityReminder, activity.Id));
        Assert.Equal(0, await Notifications(late.UserId, NotificationType.ActivityReminder, activity.Id));
    }

    [Fact]
    public async Task NothingIsSentBeforeTheTwoDayMark()
    {
        var activity = await Database.CreateActivity();
        var student = await Database.CreateStudent();
        await Register(student, activity.Id);
        // CreateActivity starts at least two days ahead; step just outside the window.
        Database.Clock.Now = activity.StartAt.AddHours(-48).AddMinutes(-1);
        await SendReminders();
        Assert.Equal(0, await Notifications(student.UserId, NotificationType.ActivityReminder, activity.Id));

        Database.Clock.Now = activity.StartAt.AddHours(-48);
        await SendReminders();
        Assert.Equal(1, await Notifications(student.UserId, NotificationType.ActivityReminder, activity.Id));
    }

    [Fact]
    public async Task ASlipNotifiesTheOtherAdminAndConcurrentApprovalsApplyItOnce()
    {
        var (activity, registration, student) = await FinalizedAbsence();
        var second = await SecondAdminId();

        var slip = await Database.Use<CorrectionService, CorrectionDto>(service => service.CreateAsync(Database.AdminId,
            activity.Id, registration.Id, new(AttendanceStatus.Present, 0.5m, "Ghi nhầm DEMO"), default));
        Assert.Equal(0m, await Total(student.Id));
        Assert.Equal(1, await Notifications(second, NotificationType.CorrectionSubmitted, slip.Id));
        Assert.Equal(0, await Notifications(Database.AdminId, NotificationType.CorrectionSubmitted, slip.Id));
        var self = await Assert.ThrowsAsync<AppException>(() => Database.Use<CorrectionService, CorrectionDto>(service =>
            service.ApproveAsync(Database.AdminId, slip.Id, default)));
        Assert.Equal("CORRECTION_SELF_DECISION", self.Code);

        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() =>
            Database.Use<CorrectionService, CorrectionDto>(service => service.ApproveAsync(second, slip.Id, default)))));

        Assert.Single(results, x => !x.Unchanged);
        Assert.All(results, x => Assert.Equal(CorrectionStatus.Approved, x.Status));
        Assert.Equal(0.5m, await Total(student.Id));
        Assert.Equal(1, await Database.Use<LaborDbContext, int>(db => db.SessionCredits.CountAsync(x => x.SourceId == slip.Id)));
        Assert.Equal(1, await Notifications(student.UserId, NotificationType.ResultCorrected, activity.Id));
    }

    [Fact]
    public async Task EachAdminIsAuditedAndRepeatedOrRejectedRequestsAddNothing()
    {
        var (activity, registration, _) = await FinalizedAbsence();
        var created = await Post("admin",
            $"/api/admin/activities/{activity.Id}/registrations/{registration.Id}/corrections",
            new { attendance = "Present", sessions = 0.5, reason = "Ghi nhầm DEMO" });
        created.EnsureSuccessStatusCode();
        var slipId = await Database.Use<LaborDbContext, Guid>(db =>
            db.Corrections.Where(x => x.RegistrationId == registration.Id).Select(x => x.Id).SingleAsync());

        Assert.Equal(HttpStatusCode.Forbidden, (await Post("admin", $"/api/admin/corrections/{slipId}/approve")).StatusCode);
        (await Post("admin2", $"/api/admin/corrections/{slipId}/approve")).EnsureSuccessStatusCode();
        (await Post("admin2", $"/api/admin/corrections/{slipId}/approve")).EnsureSuccessStatusCode();

        var entries = await Database.Use<LaborDbContext, List<AuditLog>>(db =>
            db.AuditLogs.Where(x => x.TargetId == slipId || x.TargetId == registration.Id).OrderBy(x => x.Action).ToListAsync());
        Assert.Equal(2, entries.Count);
        Assert.Equal(2, entries.Select(x => x.ActorId).Distinct().Count());

        var rows = await Database.Use<AuditService, Page<AuditRow>>(service => service.ListAsync(new(), default));
        var approval = Assert.Single(rows.Items, x => x.TargetId == slipId);
        Assert.Contains("Sinh viên TEST DEMO", approval.Target);
        Assert.Contains(activity.Title, approval.Target);
    }

    [Fact]
    public async Task AssigningNobodyAndConfirmingTwiceAreNotAudited()
    {
        var start = Database.Clock.Now.AddDays(3);
        while (LaborCalendar.OverlapsReservedTime(start, start.AddHours(2))) start = start.AddDays(1);
        var draft = await Database.Use<ActivityService, ActivityDto>(service => service.CreateAsync(Database.AdminId,
            new("TEST DEMO gán " + Guid.NewGuid().ToString("N"), "DEMO", "DEMO", start, start.AddHours(2), 2, 3,
                EnrollmentMode: EnrollmentMode.Mixed), default));
        await Database.Use<ActivityService, ActivityDto>(service => service.TransitionAsync(draft.Id, ActivityStatus.Open, default));

        (await Post("admin", $"/api/admin/activities/{draft.Id}/registrations/assign",
            new { studentCodes = new[] { "KHONG-CO-DEMO" } })).EnsureSuccessStatusCode();
        Assert.Equal(0, await Audits(draft.Id));

        var student = await Database.CreateStudent();
        var registration = await Register(student, draft.Id);
        Database.Clock.Now = start.AddHours(2);
        await Database.Use<ParticipationService, AttendanceDto>(service => service.MarkAsync(Database.AdminId,
            draft.Id, registration.Id, AttendanceStatus.Present, default));
        var confirm = $"/api/admin/activities/{draft.Id}/registrations/{registration.Id}/confirm";
        (await Post("admin", confirm)).EnsureSuccessStatusCode();
        (await Post("admin", confirm)).EnsureSuccessStatusCode();
        Assert.Equal(1, await Audits(registration.Id));
    }

    [Fact]
    public async Task EmailVerificationAndCatalogCreationAreAuditedWithResolvedTargets()
    {
        var studentId = await Database.Use<LaborDbContext, Guid>(db =>
            db.Students.Where(x => x.StudentCode == "DEMO001").Select(x => x.Id).SingleAsync());

        (await Post("admin", $"/api/admin/students/{studentId}/verify-school-email")).EnsureSuccessStatusCode();
        (await Send(HttpMethod.Delete, "admin", $"/api/admin/students/{studentId}/verify-school-email")).EnsureSuccessStatusCode();

        var facultyName = "Khoa Kiểm Thử Nhật Ký " + Guid.NewGuid().ToString("N")[..6];
        var facultyRes = await Post("admin", "/api/admin/catalog/faculties", new { name = facultyName });
        facultyRes.EnsureSuccessStatusCode();
        var facultyId = await Database.Use<LaborDbContext, Guid>(db =>
            db.Faculties.Where(x => x.Name == facultyName).Select(x => x.Id).SingleAsync());

        var className = "LOPNK" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var classRes = await Post("admin", "/api/admin/catalog/classes", new { facultyId, name = className });
        classRes.EnsureSuccessStatusCode();
        var classId = await Database.Use<LaborDbContext, Guid>(db =>
            db.AcademicClasses.Where(x => x.FacultyId == facultyId && x.Name == className).Select(x => x.Id).SingleAsync());

        var studentLogs = await Database.Use<AuditService, Page<AuditRow>>(s =>
            s.ListAsync(new AuditFilter(Category: "Sinh viên"), default));
        var verifyLog = Assert.Single(studentLogs.Items, x => x.TargetId == studentId && x.Action == "Xác minh email trường");
        Assert.Contains("DEMO001", verifyLog.Target);
        var unverifyLog = Assert.Single(studentLogs.Items, x => x.TargetId == studentId && x.Action == "Bỏ xác minh email trường");
        Assert.Contains("DEMO001", unverifyLog.Target);

        var catalogLogs = await Database.Use<AuditService, Page<AuditRow>>(s =>
            s.ListAsync(new AuditFilter(Category: "Danh mục"), default));
        var facLog = Assert.Single(catalogLogs.Items, x => x.TargetId == facultyId && x.Action == "Tạo khoa");
        Assert.Equal(facultyName, facLog.Target);
        var clsLog = Assert.Single(catalogLogs.Items, x => x.TargetId == classId && x.Action == "Tạo lớp");
        Assert.Equal($"{className} · {facultyName}", clsLog.Target);
    }

    [Fact]
    public async Task CatalogStatusToggleAndHardDeleteAreAuditedWithPreservedNames()
    {
        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var facultyName = $"Khoa Audit {suffix}";
        var className = $"LOPAU{suffix}";

        (await Post("admin", "/api/admin/catalog/faculties", new { name = facultyName })).EnsureSuccessStatusCode();
        var facultyId = await Database.Use<LaborDbContext, Guid>(db =>
            db.Faculties.Where(x => x.Name == facultyName).Select(x => x.Id).SingleAsync());

        (await Post("admin", "/api/admin/catalog/classes", new { facultyId, name = className })).EnsureSuccessStatusCode();
        var classId = await Database.Use<LaborDbContext, Guid>(db =>
            db.AcademicClasses.Where(x => x.FacultyId == facultyId && x.Name == className).Select(x => x.Id).SingleAsync());

        (await Send(HttpMethod.Put, "admin", $"/api/admin/catalog/classes/{classId}/status", new { isActive = false }))
            .EnsureSuccessStatusCode();
        (await Send(HttpMethod.Put, "admin", $"/api/admin/catalog/classes/{classId}/status", new { isActive = true }))
            .EnsureSuccessStatusCode();
        (await Send(HttpMethod.Delete, "admin", $"/api/admin/catalog/classes/{classId}"))
            .EnsureSuccessStatusCode();

        (await Send(HttpMethod.Put, "admin", $"/api/admin/catalog/faculties/{facultyId}/status", new { isActive = false }))
            .EnsureSuccessStatusCode();
        (await Send(HttpMethod.Put, "admin", $"/api/admin/catalog/faculties/{facultyId}/status", new { isActive = true }))
            .EnsureSuccessStatusCode();
        (await Send(HttpMethod.Delete, "admin", $"/api/admin/catalog/faculties/{facultyId}"))
            .EnsureSuccessStatusCode();

        var logs = await Database.Use<AuditService, Page<AuditRow>>(s =>
            s.ListAsync(new AuditFilter(Category: "Danh mục"), default));

        var clsStatusLogs = logs.Items.Where(x => x.TargetId == classId && x.Action == "Đổi trạng thái lớp").ToList();
        Assert.Equal(2, clsStatusLogs.Count);
        Assert.Contains(clsStatusLogs, x => x.Reason == $"Ngừng sử dụng lớp: {className} · {facultyName}");
        Assert.Contains(clsStatusLogs, x => x.Reason == $"Kích hoạt lại lớp: {className} · {facultyName}");

        var clsDeleteLog = Assert.Single(logs.Items, x => x.TargetId == classId && x.Action == "Xóa lớp");
        Assert.Null(clsDeleteLog.Target);
        Assert.Equal($"Lớp: {className} · {facultyName}", clsDeleteLog.Reason);

        var facStatusLogs = logs.Items.Where(x => x.TargetId == facultyId && x.Action == "Đổi trạng thái khoa").ToList();
        Assert.Equal(2, facStatusLogs.Count);
        Assert.Contains(facStatusLogs, x => x.Reason == $"Ngừng sử dụng khoa: {facultyName}");
        Assert.Contains(facStatusLogs, x => x.Reason == $"Kích hoạt lại khoa: {facultyName}");

        var facDeleteLog = Assert.Single(logs.Items, x => x.TargetId == facultyId && x.Action == "Xóa khoa");
        Assert.Null(facDeleteLog.Target);
        Assert.Equal($"Khoa: {facultyName}", facDeleteLog.Reason);
    }

    [Fact]
    public async Task DeleteStudentRemovesUnusedAccountAuditsNameAndBlocksWhenOperationalDataExists()
    {
        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var unusedCode = $"DELOK{suffix}";
        var unusedName = $"SV Nhập Nhầm {suffix}";

        var createUnused = await Post("admin", "/api/admin/students", new
        {
            studentCode = unusedCode,
            fullName = unusedName,
            className = "DEMO01",
            faculty = "CNTT (DEMO)",
            username = unusedCode.ToLowerInvariant(),
            initialPassword = "SafePassword123"
        });
        createUnused.EnsureSuccessStatusCode();
        var unusedStudentId = await Database.Use<LaborDbContext, Guid>(db =>
            db.Students.Where(x => x.StudentCode == unusedCode).Select(x => x.Id).SingleAsync());
        var unusedUserId = await Database.Use<LaborDbContext, Guid>(db =>
            db.Students.Where(x => x.Id == unusedStudentId).Select(x => x.UserId).SingleAsync());

        // Delete unused student -> 204, both Student and UserAccount are removed.
        var delUnused = await Send(HttpMethod.Delete, "admin", $"/api/admin/students/{unusedStudentId}");
        Assert.Equal(HttpStatusCode.NoContent, delUnused.StatusCode);

        var existsAfter = await Database.Use<LaborDbContext, bool>(async db =>
            await db.Students.AnyAsync(x => x.Id == unusedStudentId) ||
            await db.Users.AnyAsync(x => x.Id == unusedUserId));
        Assert.False(existsAfter);

        // Audit log records deletion and preserves code + full name in Reason.
        var studentLogs = await Database.Use<AuditService, Page<AuditRow>>(s =>
            s.ListAsync(new AuditFilter(Category: "Sinh viên"), default));
        var deleteLog = Assert.Single(studentLogs.Items, x => x.TargetId == unusedStudentId && x.Action == "Xóa hồ sơ");
        Assert.Null(deleteLog.Target);
        Assert.Equal($"Sinh viên: {unusedCode} · {unusedName}", deleteLog.Reason);

        // Missing student -> 404.
        var missingRes = await Send(HttpMethod.Delete, "admin", $"/api/admin/students/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, missingRes.StatusCode);

        // Student with a registration -> 409 STUDENT_IN_USE and record remains intact.
        var activeStudent = await Database.CreateStudent();
        var activity = await Database.CreateActivity();
        await Register(activeStudent, activity.Id);

        var blockedRes = await Send(HttpMethod.Delete, "admin", $"/api/admin/students/{activeStudent.Id}");
        Assert.Equal(HttpStatusCode.Conflict, blockedRes.StatusCode);
        var blockedBody = await blockedRes.Content.ReadAsStringAsync();
        Assert.Contains("STUDENT_IN_USE", blockedBody);
        Assert.Contains("Khóa tài khoản", blockedBody);

        var stillExists = await Database.Use<LaborDbContext, bool>(db =>
            db.Students.AnyAsync(x => x.Id == activeStudent.Id));
        Assert.True(stillExists);
    }

    private async Task<HttpResponseMessage> Send(HttpMethod method, string username, string path, object? body = null)
    {
        var login = await fixture.LoginAsync(username);
        using var request = new HttpRequestMessage(method, path);
        if (body is not null) request.Content = JsonContent.Create(body);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return await fixture.Client.SendAsync(request);
    }

    private async Task<(ActivityDto, RegistrationDto, TestStudent)> FinalizedAbsence()
    {
        var activity = await Database.CreateActivity();
        var student = await Database.CreateStudent();
        var registration = await Register(student, activity.Id);
        Database.Clock.Now = activity.EndAt;
        await Database.Use<ParticipationService, AttendanceDto>(service => service.MarkAsync(Database.AdminId,
            activity.Id, registration.Id, AttendanceStatus.Absent, default));
        await Database.Use<ActivityService, ActivityDto>(service =>
            service.TransitionAsync(activity.Id, ActivityStatus.Completed, default));
        return (activity, registration, student);
    }

    private async Task<HttpResponseMessage> Post(string username, string path, object? body = null)
    {
        var login = await fixture.LoginAsync(username);
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        if (body is not null) request.Content = JsonContent.Create(body);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return await fixture.Client.SendAsync(request);
    }

    private Task<RegistrationDto> Register(TestStudent student, Guid activityId) =>
        Database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(student.UserId, activityId, default));

    private Task<int> SendReminders() => Database.Use<ReminderService, int>(service => service.SendDueAsync(default));

    private Task<Guid> SecondAdminId() =>
        Database.Use<LaborDbContext, Guid>(db => db.Users.Where(x => x.Username == "admin2").Select(x => x.Id).SingleAsync());

    private Task<decimal> Total(Guid studentId) => Database.Use<LaborDbContext, decimal>(db =>
        db.SessionCredits.Where(x => x.StudentId == studentId).SumAsync(x => x.Sessions));

    private Task<int> Audits(Guid targetId) =>
        Database.Use<LaborDbContext, int>(db => db.AuditLogs.CountAsync(x => x.TargetId == targetId));

    private Task<int> Notifications(Guid userId, NotificationType type, Guid referenceId) =>
        Database.Use<LaborDbContext, int>(db => db.Notifications.CountAsync(x =>
            x.UserId == userId && x.Type == type && x.ReferenceId == referenceId));
}
