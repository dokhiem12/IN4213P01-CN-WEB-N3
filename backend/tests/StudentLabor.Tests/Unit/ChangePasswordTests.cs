using StudentLabor.Application;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Domain;
using Xunit;

namespace StudentLabor.Tests.Unit;

public sealed class ChangePasswordTests
{
    private static (IdentityService Service, FakeIdentityRepository Repo, UserAccount Account, Student Student) CreateSut()
    {
        var account = new UserAccount
        {
            Username = "demo.student",
            PasswordHash = "hash:current-password-123",
            Role = UserRole.Student,
            SessionVersion = 1
        };
        var student = new Student
        {
            UserId = account.Id,
            StudentCode = "DEMO001",
            FullName = "DEMO STUDENT",
            ClassName = "DEMO",
            Faculty = "DEMO"
        };
        var repo = new FakeIdentityRepository(account, student);
        var service = new IdentityService(
            repo,
            new FakeResultsReader(),
            new FakePasswordAdapter(),
            new FakeTokenIssuer(),
            TimeProvider.System);
        return (service, repo, account, student);
    }

    [Fact]
    public async Task ChangePasswordUpdatesHashIncrementsSessionAndIssuesNewToken()
    {
        var (service, repo, account, _) = CreateSut();

        var result = await service.ChangePasswordAsync(
            account.Id,
            new("current-password-123", "NewPass1"),
            default);

        Assert.Equal("hash:NewPass1", account.PasswordHash);
        Assert.Equal(2, account.SessionVersion);
        Assert.Equal(1, repo.SaveCount);
        Assert.Equal("token:v2", result.AccessToken);
        Assert.Equal(account.Id, result.Account.Id);
    }

    [Fact]
    public async Task ChangePasswordRejectsWrongCurrentPasswordWithoutModifyingAccount()
    {
        var (service, repo, account, _) = CreateSut();

        var error = await Assert.ThrowsAsync<AppException>(() =>
            service.ChangePasswordAsync(account.Id, new("wrong-password", "NewPass1"), default));

        Assert.Equal("INVALID_CURRENT_PASSWORD", error.Code);
        Assert.Equal(400, error.Status);
        Assert.Equal("hash:current-password-123", account.PasswordHash);
        Assert.Equal(1, account.SessionVersion);
        Assert.Equal(0, repo.SaveCount);
    }

    [Theory]
    [InlineData("", "newpass6")]
    [InlineData("current-password-123", "12345")]
    [InlineData("current-password-123", "      ")]
    [InlineData("current-password-123", "123456")]
    [InlineData("current-password-123", "DEMO001")]
    [InlineData("current-password-123", "demo.student")]
    [InlineData("current-password-123", "current-password-123")]
    public async Task ChangePasswordValidatesInputRules(string currentPassword, string newPassword)
    {
        var (service, repo, account, _) = CreateSut();

        var error = await Assert.ThrowsAsync<AppException>(() =>
            service.ChangePasswordAsync(account.Id, new(currentPassword, newPassword), default));

        Assert.Equal("VALIDATION_ERROR", error.Code);
        Assert.Equal(400, error.Status);
        Assert.Equal(0, repo.SaveCount);
    }

    [Fact]
    public async Task ChangePasswordRejectsMissingAccount()
    {
        var (service, _, _, _) = CreateSut();

        var error = await Assert.ThrowsAsync<AppException>(() =>
            service.ChangePasswordAsync(Guid.NewGuid(), new("current-password-123", "NewPass1"), default));

        Assert.Equal("UNAUTHENTICATED", error.Code);
        Assert.Equal(401, error.Status);
    }

    private sealed class FakeIdentityRepository(UserAccount account, Student student) : IIdentityRepository
    {
        public int SaveCount { get; private set; }
        public Task<UserAccount?> FindAccountAsync(string username, CancellationToken ct) => Task.FromResult<UserAccount?>(null);
        public Task<UserAccount?> FindAccountAsync(Guid id, CancellationToken ct) => Task.FromResult(id == account.Id ? account : null);
        public Task<UserAccount?> FindTrackedAccountAsync(Guid id, CancellationToken ct) => FindAccountAsync(id, ct);
        public Task<Student?> FindStudentByUserAsync(Guid userId, CancellationToken ct) => Task.FromResult(userId == student.UserId ? student : null);
        public Task<Student?> FindStudentAsync(Guid id, CancellationToken ct) => Task.FromResult<Student?>(null);
        public Task<Page<StudentDto>> ListStudentsAsync(string? search, int page, CancellationToken ct,
            string? faculty = null, string? className = null) => throw new NotSupportedException();
        public Task AddStudentAsync(UserAccount a, Student s, CancellationToken ct) => throw new NotSupportedException();
        public Task SaveStudentAsync(CancellationToken ct)
        {
            SaveCount++;
            return Task.CompletedTask;
        }
        public Task<StudentReferenceUsage> GetStudentUsageAsync(Guid studentId, Guid userId, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task RemoveStudentAndAccountAsync(Guid studentId, Guid userId, CancellationToken ct) =>
            throw new NotSupportedException();
    }

    private sealed class FakeResultsReader : ILaborResultsReader
    {
        public Task<LaborTotals> GetTotalsAsync(Guid studentId, CancellationToken ct) =>
            Task.FromResult(new LaborTotals(0, 0, 0));
    }

    private sealed class FakePasswordAdapter : IPasswordAdapter
    {
        public string Hash(UserAccount account, string password) => "hash:" + password;
        public bool Verify(UserAccount? account, string password) =>
            account is not null && account.PasswordHash == "hash:" + password;
    }

    private sealed class FakeTokenIssuer : ITokenIssuer
    {
        public LoginDto Issue(UserAccount account, string? fullName = null) =>
            new($"token:v{account.SessionVersion}", DateTimeOffset.UtcNow.AddMinutes(30),
                new(account.Id, account.Username, account.Role, fullName));
    }
}
