using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using Xunit;

namespace StudentLabor.Tests.Unit;

public sealed class GenderEligibilityTests
{
    [Fact]
    public async Task CreateStudentStoresExplicitGenderWithoutInferringFromName()
    {
        var scenario = new ApplicationScenario();
        var identityRepo = new InMemoryIdentityRepo();
        var service = new IdentityService(identityRepo, scenario.Store, new FakePasswords(), new FakeTokens(), scenario.Clock);

        var created = await service.CreateAsync(new(
            "SV001", "Nguyễn Thị Lan", "22CT1", "CNTT", "sv001", "ValidPassword123"), default);
        Assert.Null(created.Gender);

        var updated = await service.UpdateAsync(created.Id, new("Nguyễn Thị Lan", "22CT1", "CNTT",
            Gender: StudentGender.Female), default);
        Assert.Equal(StudentGender.Female, updated.Gender);

        var cleared = await service.UpdateAsync(created.Id, new("Nguyễn Thị Lan", "22CT1", "CNTT",
            ClearGender: true), default);
        Assert.Null(cleared.Gender);
    }

    [Fact]
    public async Task HeavyWorkIntensityDoesNotAutomaticallyRequireMaleOnly()
    {
        var scenario = new ApplicationScenario();
        var service = new ActivityService(scenario.Store, scenario.Store, scenario.Clock,
            new LaborSchedulePolicy(null, default, default));
        var start = scenario.Clock.GetUtcNow().AddDays(3);

        var created = await service.CreateAsync(Guid.NewGuid(), new(
            "Khiêng bàn ghế hội trường", "Công việc nặng", "Hội trường",
            start, start.AddHours(3), 2, 20, WorkIntensity: WorkIntensity.Heavy), default);

        Assert.Equal(WorkIntensity.Heavy, created.WorkIntensity);
        Assert.Equal(GenderEligibility.All, created.GenderEligibility);
    }

    [Fact]
    public async Task UpdateActivityRejectsGenderEligibilityChangeOnceRegistrationsExist()
    {
        var scenario = new ApplicationScenario();
        scenario.Store.Registrations.Add(new LaborRegistration
        {
            ActivityId = scenario.Store.Activity.Id,
            StudentId = scenario.Store.Student.Id,
            RegisteredAt = scenario.Clock.GetUtcNow()
        });
        var service = new ActivityService(scenario.Store, scenario.Store, scenario.Clock,
            new LaborSchedulePolicy(null, default, default));

        var error = await Assert.ThrowsAsync<AppException>(() => service.UpdateAsync(scenario.Store.Activity.Id, new(
            scenario.Store.Activity.Title, scenario.Store.Activity.Description, scenario.Store.Activity.Location,
            scenario.Store.Activity.StartAt, scenario.Store.Activity.EndAt, scenario.Store.Activity.CreditSessions,
            scenario.Store.Activity.Capacity, scenario.Store.Activity.RegistrationDeadline,
            scenario.Store.Activity.EnrollmentMode, GenderEligibility: GenderEligibility.MaleOnly), default));

        Assert.Equal("ACTIVITY_GENDER_LOCKED", error.Code);
    }

    [Theory]
    [InlineData(null, GenderEligibility.All, null)]
    [InlineData(null, GenderEligibility.MaleOnly, "GENDER_PROFILE_MISSING")]
    [InlineData(null, GenderEligibility.FemaleOnly, "GENDER_PROFILE_MISSING")]
    [InlineData(StudentGender.Male, GenderEligibility.MaleOnly, null)]
    [InlineData(StudentGender.Female, GenderEligibility.MaleOnly, "GENDER_NOT_ELIGIBLE")]
    [InlineData(StudentGender.Male, GenderEligibility.FemaleOnly, "GENDER_NOT_ELIGIBLE")]
    public async Task SelfRegistrationEnforcesGenderEligibilityAndMissingProfileRule(
        StudentGender? studentGender, GenderEligibility eligibility, string? expectedBlock)
    {
        var scenario = new ApplicationScenario();
        scenario.Store.Student.Gender = studentGender;
        scenario.Store.Activity.GenderEligibility = eligibility;
        // Expired priority window (open school-wide supplementary slots) still enforces gender eligibility.
        scenario.Store.Activity.PriorityClassName = "OTHER";
        scenario.Store.Activity.PriorityUntil = scenario.Clock.GetUtcNow().AddMinutes(-10);

        if (expectedBlock is null)
        {
            var result = await scenario.Registrations.RegisterAsync(
                scenario.Store.Student.UserId, scenario.Store.Activity.Id, default);
            Assert.Equal(RegistrationStatus.Registered, result.Status);
        }
        else
        {
            var error = await Assert.ThrowsAsync<AppException>(() =>
                scenario.Registrations.RegisterAsync(
                    scenario.Store.Student.UserId, scenario.Store.Activity.Id, default));
            Assert.Equal(expectedBlock, error.Code);
        }
    }

    [Fact]
    public async Task ManualAssignmentReportsPerStudentGenderReason()
    {
        var scenario = new ApplicationScenario();
        scenario.Store.Activity.EnrollmentMode = EnrollmentMode.Assigned;
        scenario.Store.Activity.GenderEligibility = GenderEligibility.MaleOnly;
        scenario.Store.ExtraStudents.AddRange([
            new Student { Id = Guid.NewGuid(), UserId = Guid.NewGuid(), StudentCode = "SV_NAM", FullName = "Nam", ClassName = "22CT1", Faculty = "CNTT", Gender = StudentGender.Male },
            new Student { Id = Guid.NewGuid(), UserId = Guid.NewGuid(), StudentCode = "SV_NU", FullName = "Nữ", ClassName = "22CT1", Faculty = "CNTT", Gender = StudentGender.Female },
            new Student { Id = Guid.NewGuid(), UserId = Guid.NewGuid(), StudentCode = "SV_CHUA", FullName = "Chưa rõ", ClassName = "22CT1", Faculty = "CNTT", Gender = null }
        ]);

        var outcomes = await scenario.Registrations.AssignAsync(Guid.NewGuid(), scenario.Store.Activity.Id,
            new AssignRegistrationsInput(["SV_NAM", "SV_NU", "SV_CHUA"]), default);

        Assert.Null(outcomes[0].Code);
        Assert.NotNull(outcomes[0].RegistrationId);
        Assert.Equal("GENDER_NOT_ELIGIBLE", outcomes[1].Code);
        Assert.Equal("GENDER_PROFILE_MISSING", outcomes[2].Code);
        // The Admin reads these, so they must describe the student instead of addressing the reader.
        Assert.Equal("Sinh viên không thuộc đối tượng giới tính của đợt này.", outcomes[1].Message);
        Assert.Equal("Hồ sơ sinh viên chưa có thông tin giới tính. Cần cập nhật hồ sơ trước.", outcomes[2].Message);
    }

    [Theory]
    [InlineData("GENDER_PROFILE_MISSING")]
    [InlineData("GENDER_NOT_ELIGIBLE")]
    [InlineData("ALREADY_REGISTERED")]
    [InlineData("SCHEDULE_CONFLICT")]
    public void StaffMessagesDescribeTheStudentAndSelfRegistrationStillSaysYou(string code)
    {
        var staff = RegistrationRules.ErrorForStaff(code);
        Assert.Equal(code, staff.Code);
        Assert.DoesNotContain("bạn", staff.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("bạn", RegistrationRules.Error(code).Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AiConfirmReChecksGenderEligibilityOnServer()
    {
        var scenario = new ApplicationScenario();
        scenario.Store.Student.Gender = StudentGender.Female;
        scenario.Store.Activity.GenderEligibility = GenderEligibility.All;

        var pending = await scenario.Actions.PrepareAsync(
            scenario.Store.Student.UserId, Guid.NewGuid(), scenario.Store.Activity.Id, default);
        scenario.Store.Activity.GenderEligibility = GenderEligibility.MaleOnly;

        var error = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Actions.ConfirmAsync(scenario.Store.Student.UserId, pending.Id, default));
        Assert.Equal("ACTIVITY_CHANGED", error.Code);
    }

    private sealed class InMemoryIdentityRepo : IIdentityRepository
    {
        private readonly Dictionary<Guid, Student> students = [];
        private readonly Dictionary<Guid, UserAccount> accounts = [];

        public Task<UserAccount?> FindAccountAsync(string username, CancellationToken ct) => Task.FromResult<UserAccount?>(null);
        public Task<UserAccount?> FindAccountAsync(Guid id, CancellationToken ct) => Task.FromResult(accounts.GetValueOrDefault(id));
        public Task<UserAccount?> FindTrackedAccountAsync(Guid id, CancellationToken ct) => FindAccountAsync(id, ct);
        public Task<Student?> FindStudentByUserAsync(Guid userId, CancellationToken ct) =>
            Task.FromResult(students.Values.FirstOrDefault(x => x.UserId == userId));
        public Task<Student?> FindStudentAsync(Guid id, CancellationToken ct) => Task.FromResult(students.GetValueOrDefault(id));
        public Task<Page<StudentDto>> ListStudentsAsync(string? search, int page, CancellationToken ct,
            string? faculty = null, string? className = null) =>
            throw new NotSupportedException();
        public Task AddStudentAsync(UserAccount account, Student student, CancellationToken ct)
        {
            accounts[account.Id] = account;
            students[student.Id] = student;
            return Task.CompletedTask;
        }
        public Task SaveStudentAsync(CancellationToken ct) => Task.CompletedTask;
        public Task<StudentReferenceUsage> GetStudentUsageAsync(Guid studentId, Guid userId, CancellationToken ct) =>
            Task.FromResult(new StudentReferenceUsage(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0));
        public Task RemoveStudentAndAccountAsync(Guid studentId, Guid userId, CancellationToken ct)
        {
            students.Remove(studentId);
            accounts.Remove(userId);
            return Task.CompletedTask;
        }
    }

    private sealed class FakePasswords : IPasswordAdapter
    {
        public string Hash(UserAccount account, string password) => "hash:" + password;
        public bool Verify(UserAccount? account, string password) => account?.PasswordHash == "hash:" + password;
    }

    private sealed class FakeTokens : ITokenIssuer
    {
        public LoginDto Issue(UserAccount account, string? fullName = null) =>
            new("token", DateTimeOffset.UtcNow.AddHours(1), new(account.Id, account.Username, account.Role, fullName));
    }
}
