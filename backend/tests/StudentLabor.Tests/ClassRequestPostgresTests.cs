using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.ClassRequests;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

/// <summary>Class registration requests against real PostgreSQL (docs/03-dang-ky-theo-lop.md). All data is TEST DEMO.</summary>
[Trait("Category", "Postgres")]
public sealed class ClassRequestPostgresTests(PostgresTestDatabase database) : IClassFixture<PostgresTestDatabase>
{
    // 07:00 Tuesday 01/01/2030 in Vietnam. Saturday 05/01 morning is 96 hours away.
    private static readonly DateTimeOffset Now = new(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Saturday = new(2030, 1, 5);

    [Fact]
    public async Task GrantIsUniquePerClassAndMovingClassEndsTheRole()
    {
        var className = NewClass();
        var first = await CreateStudent(className);
        var second = await CreateStudent(className);

        Assert.True((await SetRepresentative(first.Id, true)).IsClassRepresentative);
        var conflict = await Assert.ThrowsAsync<AppException>(() => SetRepresentative(second.Id, true));
        Assert.Equal("CLASS_REPRESENTATIVE_EXISTS", conflict.Code);

        var movedClass = NewClass();
        await EnsureCatalogClassAsync("DEMO", movedClass);
        await database.Use<IdentityService, StudentDto>(service =>
            service.UpdateAsync(first.Id, new("Sinh viên TEST DEMO", movedClass, "DEMO"), default));
        Assert.False((await database.Use<IdentityService, StudentDto>(service => service.FindAsync(first.Id, default)))
            .IsClassRepresentative);
        Assert.True((await SetRepresentative(second.Id, true)).IsClassRepresentative);
        Assert.Equal(1, await Notifications(second.UserId, NotificationType.ClassRepresentativeChanged));
    }

    [Fact]
    public async Task OnlyRepresentativeCreatesAndOnlyClassmatesCanBeSelected()
    {
        var className = NewClass();
        var representative = await CreateStudent(className);
        var classmate = await CreateStudent(className);
        var outsider = await CreateStudent(NewClass());

        var notRepresentative = await Assert.ThrowsAsync<AppException>(() => Create(representative.UserId, classmate.Id));
        Assert.Equal("NOT_CLASS_REPRESENTATIVE", notRepresentative.Code);
        Assert.Equal(403, notRepresentative.Status);

        await SetRepresentative(representative.Id, true);
        var wrongClass = await Assert.ThrowsAsync<AppException>(() => Create(representative.UserId, classmate.Id, outsider.Id));
        Assert.True(wrongClass.FieldErrors!.ContainsKey("memberIds"));

        var draft = await Create(representative.UserId, representative.Id, classmate.Id);
        Assert.Equal(ClassRequestStatus.Draft, draft.Summary.Status);
        Assert.Equal(className, draft.Summary.ClassName);
        Assert.Equal(2, draft.Summary.MemberCount);
        Assert.True(draft.CanSubmit);

        var classmates = await database.Use<ClassRequestService, Page<ClassmateDto>>(service =>
            service.ClassmatesAsync(representative.UserId, null, 1, default));
        Assert.Equal(2, classmates.Items.Count);
        Assert.All(classmates.Items, x => Assert.Equal(className, x.ClassName));
    }

    [Fact]
    public async Task SubmitHoldsNoSlotRespectsLeadTimeAndHidesDraftsFromAdmins()
    {
        database.Clock.Now = Now;
        var (representative, members) = await CreateClass(1);
        var draft = await Create(representative.UserId, members[0].Id);

        var hidden = await Assert.ThrowsAsync<AppException>(() =>
            database.Use<ClassRequestService, ClassRequestDetail>(service => service.GetAsync(draft.Summary.Id, default)));
        Assert.Equal(404, hidden.Status);

        // Thursday 03/01 morning is only 48 hours away; the DEMO rule needs 72 hours.
        await Update(representative.UserId, draft.Summary.Id, Input(new DateOnly(2030, 1, 3), members[0].Id));
        var tooSoon = await Assert.ThrowsAsync<AppException>(() => Submit(representative.UserId, draft.Summary.Id));
        Assert.Equal("CLASS_REQUEST_TOO_LATE", tooSoon.Code);

        await Update(representative.UserId, draft.Summary.Id, Input(Saturday, members[0].Id));
        var submitted = await Submit(representative.UserId, draft.Summary.Id);
        Assert.Equal(ClassRequestStatus.Pending, submitted.Summary.Status);
        Assert.False(submitted.CanEdit);
        Assert.Equal(0, await database.Use<LaborDbContext, int>(db => db.Registrations.CountAsync(x => x.StudentId == members[0].Id)));
        Assert.Equal(1, await Notifications(database.AdminId, NotificationType.ClassRequestSubmitted, submitted.Summary.Id));

        var locked = await Assert.ThrowsAsync<AppException>(() =>
            Update(representative.UserId, draft.Summary.Id, Input(Saturday, members[0].Id)));
        Assert.Equal("CLASS_REQUEST_LOCKED", locked.Code);
    }

    [Fact]
    public async Task ApproveCreatesOneActivityEnrollsValidMembersAndRecordsReasons()
    {
        database.Clock.Now = Now;
        var (representative, members) = await CreateClass(3);
        var busy = members[2];
        // The third member already holds an overlapping activity, so the shared assignment rules keep them out.
        var other = await database.CreateActivity(capacity: 5);
        await database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(busy.UserId, other.Id, default));
        var request = await SubmitNew(representative.UserId, members.Select(x => x.Id).ToArray());

        var approval = await Approve(request.Summary.Id, ActivityAt(other.StartAt, other.EndAt, capacity: 5));

        Assert.Equal(ClassRequestStatus.ActivityCreated, approval.Request.Summary.Status);
        var activity = Assert.IsType<ActivityDto>(approval.Request.Activity);
        Assert.Equal(ActivityStatus.Open, activity.Status);
        Assert.Equal(EnrollmentMode.Assigned, activity.EnrollmentMode);
        Assert.Equal(2, activity.RegisteredCount);
        var reasons = approval.Request.Members.ToDictionary(x => x.StudentId);
        Assert.Equal(ClassRequestMember.Enrolled, reasons[members[0].Id].EnrollmentCode);
        Assert.Equal(RegistrationStatus.Registered, reasons[members[0].Id].RegistrationStatus);
        Assert.Equal("SCHEDULE_CONFLICT", reasons[busy.Id].EnrollmentCode);
        Assert.Null(reasons[busy.Id].RegistrationStatus);
        Assert.Equal(0, approval.Request.OutsideClassCount);

        var notice = await database.Use<LaborDbContext, string>(db => db.Notifications
            .Where(x => x.UserId == members[0].UserId && x.Type == NotificationType.AssignedToActivity)
            .Select(x => x.Message).SingleAsync());
        Assert.Contains("tự hủy chậm nhất", notice);
        Assert.Equal(1, await Notifications(representative.UserId, NotificationType.ClassRequestApproved, request.Summary.Id));

        var again = await Assert.ThrowsAsync<AppException>(() =>
            Approve(request.Summary.Id, ActivityAt(other.StartAt.AddDays(1), other.EndAt.AddDays(1), capacity: 5)));
        Assert.Equal("CLASS_REQUEST_ALREADY_APPROVED", again.Code);
        Assert.Equal(1, await database.Use<LaborDbContext, int>(db => db.ClassRequests.CountAsync(x => x.ActivityId != null && x.Id == request.Summary.Id)));
    }

    [Fact]
    public async Task ConcurrentApprovalsCreateOnlyOneActivity()
    {
        database.Clock.Now = Now;
        var (representative, members) = await CreateClass(2);
        var request = await SubmitNew(representative.UserId, members.Select(x => x.Id).ToArray());
        var title = "TEST DEMO song song " + Guid.NewGuid().ToString("N");
        var start = SaturdayMorning();
        var input = ActivityAt(start, start.AddHours(3), capacity: 5) with { Title = title };

        var attempts = await Task.WhenAll(Enumerable.Range(0, 2).Select(async _ =>
        {
            try { await Approve(request.Summary.Id, input); return null; }
            catch (AppException exception) { return exception.Code; }
        }));

        Assert.Single(attempts, x => x is null);
        Assert.Single(attempts, x => x is "CLASS_REQUEST_ALREADY_APPROVED" or "CONCURRENT_UPDATE");
        Assert.Equal(1, await database.Use<LaborDbContext, int>(db => db.Activities.CountAsync(x => x.Title == title)));
        Assert.Equal(2, await database.Use<LaborDbContext, int>(db =>
            db.Registrations.CountAsync(x => db.Activities.Any(a => a.Id == x.ActivityId && a.Title == title))));
    }

    [Fact]
    public async Task RevisionReturnsRequestToRepresentativeAndRejectionLocksIt()
    {
        database.Clock.Now = Now;
        var (representative, members) = await CreateClass(2);
        var draft = await Create(representative.UserId, members[0].Id);
        database.Clock.Now = Now.AddMinutes(1);
        var request = await Submit(representative.UserId, draft.Summary.Id);

        var noReason = await Assert.ThrowsAsync<AppException>(() => database.Use<ClassRequestService, ClassRequestDetail>(
            service => service.RequestRevisionAsync(database.AdminId, request.Summary.Id, new(" "), default)));
        Assert.True(noReason.FieldErrors!.ContainsKey("reason"));

        database.Clock.Now = Now.AddMinutes(5);
        var returned = await database.Use<ClassRequestService, ClassRequestDetail>(service =>
            service.RequestRevisionAsync(database.AdminId, request.Summary.Id, new("Thêm một bạn nữa TEST"), default));
        Assert.Equal(ClassRequestStatus.NeedsRevision, returned.Summary.Status);
        Assert.Equal(1, await Notifications(representative.UserId, NotificationType.ClassRequestRevisionRequested, request.Summary.Id));

        database.Clock.Now = Now.AddMinutes(10);
        var fixedRequest = await Update(representative.UserId, request.Summary.Id, Input(Saturday, members[0].Id, members[1].Id));
        Assert.True(fixedRequest.CanEdit);
        Assert.Equal("Thêm một bạn nữa TEST", fixedRequest.DecisionReason);
        database.Clock.Now = Now.AddMinutes(15);
        var resubmitted = await Submit(representative.UserId, request.Summary.Id);
        Assert.Equal(ClassRequestStatus.Pending, resubmitted.Summary.Status);
        Assert.Null(resubmitted.DecisionReason);

        database.Clock.Now = Now.AddMinutes(20);
        var rejected = await database.Use<ClassRequestService, ClassRequestDetail>(service =>
            service.RejectAsync(database.AdminId, request.Summary.Id, new("Không còn khu vực phù hợp TEST"), default));
        Assert.Equal(ClassRequestStatus.Rejected, rejected.Summary.Status);
        Assert.Null(rejected.Activity);
        Assert.Equal(
            new[] { ClassRequestAction.Created, ClassRequestAction.Submitted, ClassRequestAction.RevisionRequested,
                ClassRequestAction.Updated, ClassRequestAction.Submitted, ClassRequestAction.Rejected },
            rejected.Events.Select(x => x.Action).ToArray());

        var locked = await Assert.ThrowsAsync<AppException>(() => Submit(representative.UserId, request.Summary.Id));
        Assert.Equal("CLASS_REQUEST_LOCKED", locked.Code);
        var notPending = await Assert.ThrowsAsync<AppException>(() =>
            Approve(request.Summary.Id, ActivityAt(SaturdayMorning(), SaturdayMorning().AddHours(3), capacity: 5)));
        Assert.Equal("CLASS_REQUEST_NOT_PENDING", notPending.Code);
    }

    [Fact]
    public async Task ApprovalChecksDemoLeadTimeCapacityAndPriorityWindow()
    {
        database.Clock.Now = Now;
        var (representative, members) = await CreateClass(3);
        var request = await SubmitNew(representative.UserId, members.Select(x => x.Id).ToArray());
        var tomorrow = Now.AddDays(1);

        var errors = await Assert.ThrowsAsync<AppException>(() => Approve(request.Summary.Id,
            ActivityAt(tomorrow, tomorrow.AddHours(3), capacity: 2) with { RegistrationDeadline = Now.AddHours(6) },
            ClassSupplementScope.ClassPriorityThenSchool));

        Assert.Equal("VALIDATION_ERROR", errors.Code);
        Assert.True(errors.FieldErrors!.ContainsKey("startAt"));
        Assert.True(errors.FieldErrors.ContainsKey("capacity"));
        // Self-registration may not close before the 12-hour class priority window ends.
        Assert.True(errors.FieldErrors.ContainsKey("registrationDeadline"));
        Assert.Equal(ClassRequestStatus.Pending,
            (await database.Use<ClassRequestService, ClassRequestDetail>(service => service.GetAsync(request.Summary.Id, default))).Summary.Status);
    }

    [Fact]
    public async Task ClassPriorityWindowReservesFreeSlotsForTheClassThenOpensTheWholeSchool()
    {
        database.Clock.Now = Now;
        var (representative, members) = await CreateClass(1);
        var classmate = await CreateStudent(await ClassOf(representative));
        var outsider = await CreateStudent(NewClass());
        var request = await SubmitNew(representative.UserId, [members[0].Id]);
        var start = SaturdayMorning();
        var input = ActivityAt(start, start.AddHours(3), capacity: 5);
        var approval = await Approve(request.Summary.Id, input, ClassSupplementScope.ClassPriorityThenSchool);
        var activity = approval.Request.Activity!;
        Assert.Equal(EnrollmentMode.Mixed, activity.EnrollmentMode);
        Assert.Equal(Now.AddHours(12), activity.PriorityUntil);
        Assert.Equal(ClassSupplementScope.ClassPriorityThenSchool, approval.Request.Supplement);

        await Register(classmate, activity.Id);
        Assert.Equal("CLASS_PRIORITY_WINDOW", await RegisterError(outsider, activity.Id));
        var details = await database.Use<RegistrationService, ActivityDto>(service =>
            service.GetDetailsAsync(outsider.UserId, activity.Id, default));
        Assert.Equal("CLASS_PRIORITY_WINDOW", details.RegistrationBlockCode);
        Assert.DoesNotContain(await Available(outsider, input.Title!), x => x.Id == activity.Id);
        Assert.Contains(await Available(classmate, input.Title!), x => x.Id == activity.Id);

        database.Clock.Now = Now.AddHours(12);
        Assert.Contains(await Available(outsider, input.Title!), x => x.Id == activity.Id);
        await Register(outsider, activity.Id);
        var detail = await database.Use<ClassRequestService, ClassRequestDetail>(service =>
            service.GetMineAsync(representative.UserId, request.Summary.Id, default));
        Assert.Equal(1, detail.OutsideClassCount);
        Assert.Null(detail.Activity!.PriorityUntil);
    }

    [Fact]
    public async Task SupplementScopesMapToTheActivityEnrollmentRules()
    {
        database.Clock.Now = Now;
        var closed = await ApproveClass(ClassSupplementScope.None);
        Assert.Equal("ASSIGNMENT_ONLY", await RegisterError(await CreateStudent(NewClass()), closed));

        var className = NewClass();
        var sameClass = await ApproveClass(ClassSupplementScope.SameClass, className);
        var sameClassActivity = await database.Use<ActivityService, ActivityDto>(s => s.GetAsync(sameClass, false, default));
        Assert.Equal("DEMO", sameClassActivity.EligibleFaculty);
        Assert.Equal(className, sameClassActivity.EligibleClassName);
        Assert.Equal("PARTICIPANT_NOT_ELIGIBLE", await RegisterError(await CreateStudent(NewClass()), sameClass));
        await Register(await CreateStudent(className), sameClass);

        var sameFaculty = await ApproveClass(ClassSupplementScope.SameFaculty);
        Assert.Equal("PARTICIPANT_NOT_ELIGIBLE",
            await RegisterError(await CreateStudent(NewClass(), "KHOA KHÁC DEMO"), sameFaculty));
        await Register(await CreateStudent(NewClass()), sameFaculty);

        var school = await ApproveClass(ClassSupplementScope.WholeSchool);
        await Register(await CreateStudent(NewClass(), "KHOA KHÁC DEMO"), school);
    }

    private async Task<IReadOnlyList<ActivityDto>> Available(TestStudent student, string title) =>
        (await database.Use<RegistrationService, Page<ActivityDto>>(service =>
            service.AvailableActivitiesAsync(student.UserId, new ActivityFilter(Search: title), default))).Items;

    private Task<string> ClassOf(TestStudent student) =>
        database.Use<LaborDbContext, string>(db => db.Students.Where(x => x.Id == student.Id).Select(x => x.ClassName).SingleAsync());

    [Fact]
    public async Task SelfCancellationOfAMemberNotifiesRepresentativeAndAdmins()
    {
        database.Clock.Now = Now;
        var (representative, members) = await CreateClass(1);
        var request = await SubmitNew(representative.UserId, [members[0].Id]);
        var start = SaturdayMorning();
        var approval = await Approve(request.Summary.Id, ActivityAt(start, start.AddHours(3), capacity: 5));
        var activityId = approval.Request.Activity!.Id;
        var registrationId = await database.Use<LaborDbContext, Guid>(db => db.Registrations
            .Where(x => x.ActivityId == activityId && x.StudentId == members[0].Id).Select(x => x.Id).SingleAsync());

        await database.Use<RegistrationService, RegistrationDto>(service =>
            service.CancelAsync(members[0].UserId, activityId, registrationId, default));

        Assert.Equal(1, await Notifications(representative.UserId, NotificationType.ClassMemberCancelled, request.Summary.Id));
        Assert.Equal(1, await Notifications(database.AdminId, NotificationType.ClassMemberCancelled, activityId));
        var detail = await database.Use<ClassRequestService, ClassRequestDetail>(service =>
            service.GetMineAsync(representative.UserId, request.Summary.Id, default));
        Assert.Equal(RegistrationStatus.Cancelled, Assert.Single(detail.Members).RegistrationStatus);
    }

    private DateTimeOffset SaturdayMorning() =>
        new DateTimeOffset(Saturday.ToDateTime(new TimeOnly(7, 0)), LaborCalendar.LocalOffset).ToUniversalTime();

    private static ActivityInput ActivityAt(DateTimeOffset start, DateTimeOffset end, int capacity) =>
        new("TEST DEMO theo lớp " + Guid.NewGuid().ToString("N"), "Vệ sinh khuôn viên DEMO", "Khu nhà A DEMO",
            start, end, 2, capacity);

    private static ClassRequestInput Input(DateOnly date, params Guid[] members) =>
        new("Lớp đi lao động TEST DEMO", date, ClassRequestSession.Morning, WorkCategory.CampusCleaning,
            "Cả tuần đầu tháng 1 TEST", null, members);

    private static string NewClass() => "LOP-TEST-" + Guid.NewGuid().ToString("N")[..12];

    private async Task<(TestStudent Representative, TestStudent[] Members)> CreateClass(int members)
    {
        var className = NewClass();
        var representative = await CreateStudent(className);
        await SetRepresentative(representative.Id, true);
        var list = new TestStudent[members];
        for (var i = 0; i < members; i++) list[i] = await CreateStudent(className);
        return (representative, list);
    }

    private async Task<TestStudent> CreateStudent(string className, string faculty = "DEMO")
    {
        await EnsureCatalogClassAsync(faculty, className);
        var suffix = Guid.NewGuid().ToString("N");
        var student = await database.Use<IdentityService, StudentDto>(service => service.CreateAsync(
            new("CR" + suffix[..20], "Sinh viên TEST DEMO", className, faculty, "class." + suffix, "Generated-test-password"),
            default));
        var userId = await database.Use<LaborDbContext, Guid>(db =>
            db.Students.Where(x => x.Id == student.Id).Select(x => x.UserId).SingleAsync());
        return new(student.Id, userId);
    }

    private Task EnsureCatalogClassAsync(string facultyName, string className) =>
        database.Use<LaborDbContext, int>(async db =>
        {
            var now = database.Clock.GetUtcNow();
            var fac = await db.Faculties.SingleOrDefaultAsync(x => x.Name.ToLower() == facultyName.ToLower());
            if (fac is null)
            {
                fac = new AcademicFaculty { Name = facultyName, IsActive = true, CreatedAt = now };
                db.Faculties.Add(fac);
                await db.SaveChangesAsync();
            }
            if (!await db.AcademicClasses.AnyAsync(x => x.FacultyId == fac.Id && x.Name.ToLower() == className.ToLower()))
            {
                db.AcademicClasses.Add(new AcademicClass { FacultyId = fac.Id, Name = className, IsActive = true, CreatedAt = now });
                return await db.SaveChangesAsync();
            }
            return 0;
        });

    private Task<StudentDto> SetRepresentative(Guid studentId, bool value) =>
        database.Use<ClassRequestService, StudentDto>(service => service.SetRepresentativeAsync(studentId, new(value), default));

    private Task<ClassRequestDetail> Create(Guid userId, params Guid[] members) =>
        database.Use<ClassRequestService, ClassRequestDetail>(service => service.CreateAsync(userId, Input(Saturday, members), default));

    private Task<ClassRequestDetail> Update(Guid userId, Guid id, ClassRequestInput input) =>
        database.Use<ClassRequestService, ClassRequestDetail>(service => service.UpdateAsync(userId, id, input, default));

    private Task<ClassRequestDetail> Submit(Guid userId, Guid id) =>
        database.Use<ClassRequestService, ClassRequestDetail>(service => service.SubmitAsync(userId, id, default));

    private async Task<ClassRequestDetail> SubmitNew(Guid userId, Guid[] members) =>
        await Submit(userId, (await Create(userId, members)).Summary.Id);

    private Task<ClassRequestApproval> Approve(Guid id, ActivityInput input,
        ClassSupplementScope supplement = ClassSupplementScope.None) =>
        database.Use<ClassRequestService, ClassRequestApproval>(service =>
            service.ApproveAsync(database.AdminId, id, new(input, supplement), default));

    private Task<RegistrationDto> Register(TestStudent student, Guid activityId) =>
        database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(student.UserId, activityId, default));

    private async Task<string?> RegisterError(TestStudent student, Guid activityId) =>
        (await Assert.ThrowsAsync<AppException>(() => Register(student, activityId))).Code;

    /// <summary>Approves a one-person request whose representative goes alone, returning the created activity.</summary>
    private async Task<Guid> ApproveClass(ClassSupplementScope supplement, string? className = null)
    {
        var representative = await CreateStudent(className ?? NewClass());
        await SetRepresentative(representative.Id, true);
        var request = await SubmitNew(representative.UserId, [representative.Id]);
        var start = SaturdayMorning();
        return (await Approve(request.Summary.Id, ActivityAt(start, start.AddHours(3), capacity: 5), supplement))
            .Request.Activity!.Id;
    }

    private Task<int> Notifications(Guid userId, NotificationType type, Guid? referenceId = null) =>
        database.Use<LaborDbContext, int>(db => db.Notifications.CountAsync(x =>
            x.UserId == userId && x.Type == type && (referenceId == null || x.ReferenceId == referenceId)));
}

[Trait("Category", "Postgres")]
public sealed class ClassRequestHttpTests(ApiTestFixture fixture) : IClassFixture<ApiTestFixture>
{
    [Fact]
    public async Task EndpointsCheckRolesAndClassmatesExposeNoContactData()
    {
        var className = "LOP-HTTP-" + Guid.NewGuid().ToString("N")[..12];
        var representative = await CreateStudent(className, "0912345678");
        await CreateStudent(className, "0987654321");
        var representativeToken = (await fixture.LoginAsync(representative)).AccessToken;

        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, "/api/class-requests/classmates", representativeToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, "/api/admin/class-requests", representativeToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, "/api/class-requests/status", null)).StatusCode);

        var studentId = await fixture.Database.Use<LaborDbContext, Guid>(db =>
            db.Students.Where(x => x.ClassName == className && x.Phone == "0912345678").Select(x => x.Id).SingleAsync());
        var adminToken = (await fixture.LoginAsync()).AccessToken;
        using var grant = await Send(HttpMethod.Put, $"/api/admin/students/{studentId}/class-representative", adminToken,
            new { isClassRepresentative = true });
        grant.EnsureSuccessStatusCode();

        using var classmates = await Send(HttpMethod.Get, "/api/class-requests/classmates", representativeToken);
        classmates.EnsureSuccessStatusCode();
        var body = await classmates.Content.ReadAsStringAsync();
        Assert.Contains(className, body);
        Assert.DoesNotContain("0987654321", body);
        Assert.DoesNotContain("phone", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("schoolEmail", body, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<string> CreateStudent(string className, string phone)
    {
        await fixture.Database.Use<LaborDbContext, int>(async db =>
        {
            var now = fixture.Database.Clock.GetUtcNow();
            var fac = await db.Faculties.SingleOrDefaultAsync(x => x.Name.ToLower() == "demo");
            if (fac is null)
            {
                fac = new AcademicFaculty { Name = "DEMO", IsActive = true, CreatedAt = now };
                db.Faculties.Add(fac);
                await db.SaveChangesAsync();
            }
            if (!await db.AcademicClasses.AnyAsync(x => x.FacultyId == fac.Id && x.Name.ToLower() == className.ToLower()))
            {
                db.AcademicClasses.Add(new AcademicClass { FacultyId = fac.Id, Name = className, IsActive = true, CreatedAt = now });
                return await db.SaveChangesAsync();
            }
            return 0;
        });
        var suffix = Guid.NewGuid().ToString("N");
        var username = "classhttp." + suffix;
        await fixture.Database.Use<IdentityService, StudentDto>(service => service.CreateAsync(
            new("CH" + suffix[..20], "Sinh viên TEST DEMO", className, "DEMO", username,
                fixture.Database.Configuration["Demo:Password"], Phone: phone), default));
        return username;
    }

    private async Task<HttpResponseMessage> Send(HttpMethod method, string path, string? token, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await fixture.Client.SendAsync(request);
    }
}
