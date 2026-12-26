using StudentLabor.Application;
using StudentLabor.Application.Features.Audit;
using StudentLabor.Application.Features.Corrections;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Application.Features.Reminders;
using StudentLabor.Domain;
using Xunit;

namespace StudentLabor.Tests.Unit;

// docs/08 without a database: which results are audited, the reminder lead time and correction rules.
// Locking, SQL queries and concurrency are covered in ReminderAuditCorrectionPostgresTests.
public sealed class ReminderAuditCorrectionTests
{
    [Fact]
    public void RemindersDefaultToTwoDaysBeforeTheStart() => Assert.Equal(48, new ReminderPolicy().LeadHours);

    [Fact]
    public void RequestsThatChangeNothingAreNotAudited()
    {
        Assert.False(AuditService.ChangedSomething(new BulkConfirmDto(0)));
        Assert.False(AuditService.ChangedSomething(new BulkAbsenceDto(0)));
        Assert.False(AuditService.ChangedSomething(new InspectionDto(0)));
        Assert.False(AuditService.ChangedSomething(new WorkAreaDto(2) { Unchanged = true }));
        Assert.False(AuditService.ChangedSomething(Array.Empty<AssignmentOutcome>()));
        Assert.False(AuditService.ChangedSomething(new[] { new AssignmentOutcome("X", null, "STUDENT_NOT_FOUND", "DEMO") }));
        Assert.True(AuditService.ChangedSomething(new[]
        {
            new AssignmentOutcome("X", null, "STUDENT_NOT_FOUND", "DEMO"), new AssignmentOutcome("Y", Guid.NewGuid(), null, null)
        }));
        Assert.True(AuditService.ChangedSomething(new BulkConfirmDto(1)));
        Assert.True(AuditService.ChangedSomething(null));
    }

    [Fact]
    public async Task RepeatingAResultOrAWorkAreaRequestIsReportedAsUnchanged()
    {
        var scenario = new ApplicationScenario();
        var activity = scenario.Store.Activity;
        var registration = Register(scenario);
        await scenario.Participation.AssignWorkAreaAsync(activity.Id, new([registration.Id], "Khu A DEMO"), default);
        var sameArea = await scenario.Participation.AssignWorkAreaAsync(activity.Id, new([registration.Id], "Khu A DEMO"), default);
        var leader = await scenario.Participation.SetAreaLeaderAsync(activity.Id, registration.Id, new(true), default);
        var sameLeader = await scenario.Participation.SetAreaLeaderAsync(activity.Id, registration.Id, new(true), default);
        Assert.Equal((true, false, true), (sameArea.Unchanged, leader.Unchanged, sameLeader.Unchanged));

        scenario.Clock.Now = activity.EndAt;
        await scenario.Participation.MarkAsync(Guid.NewGuid(), activity.Id, registration.Id, AttendanceStatus.Present, default);
        var first = await scenario.Participation.ConfirmAsync(Guid.NewGuid(), activity.Id, registration.Id, default);
        var again = await scenario.Participation.ConfirmAsync(Guid.NewGuid(), activity.Id, registration.Id, default);
        Assert.Equal((false, true), (first.Unchanged, again.Unchanged));
    }

    [Theory]
    [InlineData(0.555)]
    [InlineData(-0.5)]
    public async Task ACorrectionRejectsNegativeOrTooPreciseSessions(double sessions)
    {
        var (service, _, scenario, registration) = Corrections();
        var error = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(Guid.NewGuid(), scenario.Store.Activity.Id,
            registration.Id, new(AttendanceStatus.Present, (decimal)sessions, "Ghi nhầm DEMO"), default));
        Assert.Contains("sessions", error.FieldErrors!.Keys);
    }

    [Fact]
    public async Task AHalfSessionSlipIsAppliedOnceByAnotherAdmin()
    {
        var (service, repository, scenario, registration) = Corrections();
        var creator = Guid.NewGuid();
        var approver = Guid.NewGuid();
        var slip = await service.CreateAsync(creator, scenario.Store.Activity.Id, registration.Id,
            new(AttendanceStatus.Present, 0.5m, "Ghi nhầm DEMO"), default);
        Assert.Empty(repository.Credits);

        var self = await Assert.ThrowsAsync<AppException>(() => service.ApproveAsync(creator, slip.Id, default));
        Assert.Equal("CORRECTION_SELF_DECISION", self.Code);
        var approved = await service.ApproveAsync(approver, slip.Id, default);
        var repeated = await service.ApproveAsync(approver, slip.Id, default);

        Assert.Equal((false, true), (approved.Unchanged, repeated.Unchanged));
        Assert.Equal(0.5m, Assert.Single(repository.Credits).Sessions);
    }

    private static LaborRegistration Register(ApplicationScenario scenario)
    {
        var registration = new LaborRegistration
        {
            ActivityId = scenario.Store.Activity.Id, StudentId = scenario.Store.Student.Id, RegisteredAt = scenario.Clock.Now
        };
        scenario.Store.Registrations.Add(registration);
        return registration;
    }

    private static (CorrectionService, MemoryCorrections, ApplicationScenario, LaborRegistration) Corrections()
    {
        var scenario = new ApplicationScenario();
        var activity = scenario.Store.Activity;
        var registration = Register(scenario);
        registration.Status = RegistrationStatus.Absent;
        activity.Status = ActivityStatus.Completed;
        activity.UpdatedAt = activity.EndAt;
        scenario.Clock.Now = activity.EndAt.AddDays(1);
        var repository = new MemoryCorrections(activity, registration);
        var service = new CorrectionService(repository, scenario.Store, scenario.Store, scenario.Store, scenario.Clock,
            new(null), new());
        return (service, repository, scenario, registration);
    }

    private sealed class MemoryCorrections(LaborActivity activity, LaborRegistration registration) : ICorrectionRepository
    {
        private readonly List<AttendanceCorrection> slips = [];
        public List<SessionCreditEntry> Credits { get; } = [];

        public Task<CorrectionTarget?> FindTargetAsync(Guid activityId, Guid registrationId, CancellationToken ct) =>
            Task.FromResult<CorrectionTarget?>(new(activity, registration, AttendanceStatus.Absent, 0m, false));
        public Task<bool> HasPendingAsync(Guid registrationId, CancellationToken ct) =>
            Task.FromResult(slips.Any(x => x.Status == CorrectionStatus.Pending));
        public Task AddAsync(AttendanceCorrection correction, CancellationToken ct) { slips.Add(correction); return Task.CompletedTask; }
        public Task<Guid?> FindStudentIdAsync(Guid correctionId, CancellationToken ct) =>
            Task.FromResult(slips.SingleOrDefault(x => x.Id == correctionId)?.StudentId);
        public Task<AttendanceCorrection?> FindAsync(Guid correctionId, CancellationToken ct) =>
            Task.FromResult(slips.SingleOrDefault(x => x.Id == correctionId));
        public Task AddCreditAsync(SessionCreditEntry entry, CancellationToken ct) { Credits.Add(entry); return Task.CompletedTask; }
        public Task FlushAsync(CancellationToken ct) => Task.CompletedTask;
        public Task<CorrectionDto> DescribeAsync(Guid correctionId, CancellationToken ct)
        {
            var x = slips.Single(slip => slip.Id == correctionId);
            return Task.FromResult(new CorrectionDto(x.Id, x.ActivityId, activity.Title, x.RegistrationId, "UNIT-DEMO", "UNIT DEMO",
                x.NewAttendance, x.OldSessions, x.NewSessions, x.Reason, x.Status, x.CreatedBy, "admin", x.CreatedAt,
                null, x.DecidedAt, x.DecisionReason));
        }
        public Task<Page<CorrectionDto>> ListAsync(CorrectionStatus? status, Guid? activityId, int page, CancellationToken ct) =>
            throw new NotSupportedException();
    }
}
