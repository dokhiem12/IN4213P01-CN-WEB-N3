using Microsoft.EntityFrameworkCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Application.Features.Recommendations;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class RosterAssignmentTests(PostgresTestDatabase database) : IClassFixture<PostgresTestDatabase>
{
    [Fact]
    public async Task BatchReportsErrorsPerStudentAndKeepsOnlyValidAssignments()
    {
        var alreadyBooked = await database.CreateStudent();
        var eligible = await database.CreateStudent();
        var wrongClass = await database.CreateStudent();
        var overCapacity = await database.CreateStudent();
        await EnsureCatalogClassAsync("DEMO", "Lớp khác");
        await database.Use<IdentityService, StudentDto>(service =>
            service.UpdateAsync(wrongClass.Id, new("Sinh viên kiểm thử", "Lớp khác", "DEMO"), default));
        var original = await database.CreateActivity();
        await Register(alreadyBooked.UserId, original.Id);
        var roster = await CreateRoster(capacity: 1, mode: EnrollmentMode.Assigned, className: "test");
        var eligibleCode = await Code(eligible.Id);
        var results = await Assign(roster.Id,
            await Code(alreadyBooked.Id), await Code(wrongClass.Id), " " + eligibleCode.ToLowerInvariant() + " ",
            eligibleCode, "UNKNOWN-TEST", await Code(overCapacity.Id));

        Assert.Equal(new[] { "SCHEDULE_CONFLICT", "PARTICIPANT_NOT_ELIGIBLE", null, "INPUT_DUPLICATE", "STUDENT_NOT_FOUND", "ACTIVITY_FULL" },
            results.Select(result => result.Code).ToArray());
        var registrationId = Assert.IsType<Guid>(results[2].RegistrationId);
        var stored = await database.Use<LaborDbContext, LaborRegistration>(async db => (await db.Registrations.FindAsync(registrationId))!);
        Assert.Equal(database.AdminId, stored.AssignedBy);
        Assert.Equal(eligible.Id, stored.StudentId);
        Assert.Equal(1, await database.Registrations(roster.Id));
        Assert.Equal("ALREADY_REGISTERED", Assert.Single(await Assign(roster.Id, eligibleCode)).Code);
        var history = await database.Use<RegistrationService, Page<HistoryItem>>(
            service => service.MyHistoryAsync(eligible.UserId, null, 1, null, null, default));
        Assert.True(Assert.Single(history.Items).IsAssigned);
    }

    [Fact]
    public async Task EnrollmentModeAndEligibilityApplyToDirectAiAndRecommendationReads()
    {
        var student = await database.CreateStudent();
        var byRoster = await CreateRoster(2, EnrollmentMode.Assigned);
        var outsideClass = await CreateRoster(2, EnrollmentMode.Mixed, "OTHER-CLASS");
        var eligible = await CreateRoster(2, EnrollmentMode.Mixed, "test");

        Assert.Equal("ASSIGNMENT_ONLY", (await Assert.ThrowsAsync<AppException>(() => Register(student.UserId, byRoster.Id))).Code);
        Assert.Equal("PARTICIPANT_NOT_ELIGIBLE",
            (await Assert.ThrowsAsync<AppException>(() => Register(student.UserId, outsideClass.Id))).Code);
        var available = await database.Use<RegistrationService, Page<ActivityDto>>(
            service => service.AvailableActivitiesAsync(student.UserId, new(), default));
        Assert.Contains(available.Items, item => item.Id == eligible.Id);
        Assert.DoesNotContain(available.Items, item => item.Id == byRoster.Id || item.Id == outsideClass.Id);

        var recommendations = await database.Use<IRecommendationRepository, IReadOnlyList<ActivityDto>>(
            repo => repo.CandidatesAsync(student.Id, eligible.StartAt, eligible.EndAt,
                database.Clock.Now, 20, default));
        Assert.Contains(recommendations, item => item.Id == eligible.Id);
        Assert.DoesNotContain(recommendations, item => item.Id == byRoster.Id || item.Id == outsideClass.Id);
    }

    [Fact]
    public async Task ManualAssignmentAndSelfEnrollmentCompeteForSameLastSeat()
    {
        var direct = await database.CreateStudent();
        var assigned = await database.CreateStudent();
        var roster = await CreateRoster(1, EnrollmentMode.Mixed);
        var assignedCode = await Code(assigned.Id);

        var attempts = await Task.WhenAll(TryDirect(), TryAssign());
        Assert.Single(attempts, code => code is null);
        Assert.Single(attempts, code => code == "ACTIVITY_FULL");
        Assert.Equal(1, await database.Registrations(roster.Id));

        async Task<string?> TryDirect()
        {
            try
            {
                await Register(direct.UserId, roster.Id);
                return null;
            }
            catch (AppException error) { return error.Code; }
        }

        async Task<string?> TryAssign() => Assert.Single(await Assign(roster.Id, assignedCode)).Code;
    }

    [Fact]
    public async Task CancellationReturnsSeatsButNotifiesOnlyStudentsWhoseRegistrationWasAffected()
    {
        var self = await database.CreateStudent();
        var assigned = await database.CreateStudent();
        var unregistered = await database.CreateStudent();
        var roster = await CreateRoster(2, EnrollmentMode.Mixed);
        var old = await Register(self.UserId, roster.Id);
        await database.Use<RegistrationService, RegistrationDto>(service =>
            service.CancelAsync(self.UserId, roster.Id, old.Id, default));
        var held = await Register(self.UserId, roster.Id);
        var assignment = Assert.Single(await Assign(roster.Id, await Code(assigned.Id)));

        const string reason = "Thay đổi địa điểm DEMO.";
        var cancelled = await Cancel(roster.Id, reason);
        Assert.Equal(ActivityStatus.Cancelled, cancelled.Status);
        Assert.Equal(2, cancelled.RemainingSlots);
        database.Clock.Now = roster.StartAt.AddMinutes(1);
        Assert.Equal(cancelled.CancelledAt, (await Cancel(roster.Id, reason)).CancelledAt);
        Assert.Equal("ACTIVITY_CANCELLED", (await Assert.ThrowsAsync<AppException>(() => Register(unregistered.UserId, roster.Id))).Code);
        Assert.Equal("ACTIVITY_CANCELLED", (await Assert.ThrowsAsync<AppException>(() => Cancel(roster.Id, "Lý do khác"))).Code);

        var selfHistory = await database.Use<RegistrationService, Page<HistoryItem>>(
            service => service.MyHistoryAsync(self.UserId, RegistrationStatus.Cancelled, 1, null, null, default));
        Assert.Null(Assert.Single(selfHistory.Items, item => item.Id == old.Id).ActivityCancellationReason);
        Assert.Equal(reason, Assert.Single(selfHistory.Items, item => item.Id == held.Id).ActivityCancellationReason);
        Assert.Equal(assignment.RegistrationId, Assert.Single((await Dashboard(assigned.UserId)).CancelledActivities!).Id);
        Assert.Empty((await Dashboard(unregistered.UserId)).CancelledActivities!);
        var affected = await database.Use<RegistrationService, ActivityDto>(
            service => service.GetDetailsAsync(assigned.UserId, roster.Id, default));
        var unrelated = await database.Use<RegistrationService, ActivityDto>(
            service => service.GetDetailsAsync(unregistered.UserId, roster.Id, default));
        Assert.Equal(reason, affected.CancellationReason);
        Assert.Equal(ActivityStatus.Cancelled, unrelated.Status);
        Assert.Null(unrelated.CancellationReason);
        Assert.Equal(3, await database.Registrations(roster.Id));
    }

    [Fact]
    public async Task ReviewedHistoryAlsoAppliesStatusFilter()
    {
        var student = await database.CreateStudent();
        var completedId = await AddHistory(student.Id, RegistrationStatus.Completed, reviewed: true);
        await AddHistory(student.Id, RegistrationStatus.Absent, reviewed: true);
        await AddHistory(student.Id, RegistrationStatus.Completed, reviewed: false);

        var completed = await database.Use<RegistrationService, AdminStudentHistory>(service =>
            service.AdminHistoryAsync(student.Id, RegistrationStatus.Completed, 1, default, reviewedOnly: true));
        var reviewed = await database.Use<RegistrationService, AdminStudentHistory>(service =>
            service.AdminHistoryAsync(student.Id, null, 1, default, reviewedOnly: true));

        Assert.Equal(completedId, Assert.Single(completed.Items).Id);
        Assert.Equal(2, reviewed.Items.Count);
    }

    private async Task<Guid> AddHistory(Guid studentId, RegistrationStatus status, bool reviewed)
    {
        var activity = await database.CreateActivity();
        return await database.Use<LaborDbContext, Guid>(async db =>
        {
            var now = database.Clock.GetUtcNow();
            var registration = new LaborRegistration
            {
                ActivityId = activity.Id, StudentId = studentId, RegisteredAt = now, Status = status
            };
            db.Add(registration);
            await db.SaveChangesAsync();
            if (reviewed)
            {
                db.Add(new ParticipationReview
                {
                    RegistrationId = registration.Id, ReviewedBy = database.AdminId, ReviewedAt = now, Rating = 4
                });
                await db.SaveChangesAsync();
            }
            return registration.Id;
        });
    }

    private async Task<ActivityDto> CreateRoster(int capacity, EnrollmentMode mode, string? className = null)
    {
        if (className is not null) await EnsureCatalogClassAsync("DEMO", className);
        var activity = await database.CreateActivity(capacity);
        return await database.Use<ActivityService, ActivityDto>(service => service.UpdateAsync(activity.Id,
            (PostgresTestDatabase.Input(activity) with
            {
                EnrollmentMode = mode,
                EligibleFaculty = className is null ? null : "DEMO",
                EligibleClassName = className
            }), default));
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

    private Task<RegistrationDto> Register(Guid userId, Guid activityId) =>
        database.Use<RegistrationService, RegistrationDto>(service => service.RegisterAsync(userId, activityId, default));

    private Task<IReadOnlyList<AssignmentOutcome>> Assign(Guid activityId, params string[] studentCodes) =>
        database.Use<RegistrationService, IReadOnlyList<AssignmentOutcome>>(
            service => service.AssignAsync(database.AdminId, activityId, new(studentCodes), default));

    private async Task<string> Code(Guid studentId) =>
        (await database.Use<IdentityService, StudentDto>(service => service.FindAsync(studentId, default))).StudentCode;

    private Task<ActivityDto> Cancel(Guid activityId, string reason) =>
        database.Use<ActivityService, ActivityDto>(service => service.CancelAsync(database.AdminId, activityId, new(reason), default));

    private Task<StudentDashboard> Dashboard(Guid userId) =>
        database.Use<RegistrationService, StudentDashboard>(service => service.StudentDashboardAsync(userId, default));
}
