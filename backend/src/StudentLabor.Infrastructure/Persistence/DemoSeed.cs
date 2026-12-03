using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Domain;
namespace StudentLabor.Infrastructure.Persistence;

internal static class DemoSeed
{
    private const string Location = "Cơ sở DEMO";
    private static readonly (string Title, int Sessions)[] ActivityCredits =
    [
        ("Vệ sinh khuôn viên trường", 2), ("Chăm sóc cây xanh", 1), ("Vệ sinh phòng học", 1),
        ("Hỗ trợ sự kiện", 1), ("Sắp xếp tài liệu", 2), ("Vệ sinh khu vực chung", 3),
        ("Chuẩn bị khu sinh hoạt", 2), ("Hỗ trợ thư viện", 1)
    ];

    private static string Description(int index) => $"Công việc A{index + 1}, dữ liệu giả lập DEMO.";

    public static async Task ConvertLegacySessionsAsync(IServiceProvider services, CancellationToken ct)
    {
        var db = services.GetRequiredService<LaborDbContext>();
        var activities = services.GetRequiredService<ActivityService>();
        var results = from registration in db.Registrations
                      join result in db.Results on registration.Id equals result.RegistrationId
                      where registration.Status == RegistrationStatus.Completed
                      select new { registration.ActivityId, result.RecognizedHours, result.RecognizedSessions };
        var legacy = await (from activity in db.Activities
                            join creator in db.Users on activity.CreatedBy equals creator.Id
                            where activity.CreditHours != null && (activity.CreditSessions != null
                                ? results.Any(result => result.ActivityId == activity.Id &&
                                    result.RecognizedHours != null && result.RecognizedSessions == null)
                                : creator.Username == "demo.admin" && activity.CreatedAt == creator.CreatedAt &&
                                  activity.Location == Location && !results.Any(result => result.ActivityId == activity.Id &&
                                      result.RecognizedSessions == null && result.RecognizedHours != activity.CreditHours))
                            select new { activity.Id, activity.Title, activity.Description, activity.CreditSessions })
            .ToListAsync(ct);
        var demoCredits = ActivityCredits.Select((item, index) => (item.Title, item.Sessions, Description: Description(index)))
            .ToDictionary(item => (item.Title, item.Description), item => item.Sessions);
        foreach (var activity in legacy)
        {
            var sessions = activity.CreditSessions ?? demoCredits.GetValueOrDefault((activity.Title, activity.Description));
            if (sessions > 0)
                await activities.ConfigureLegacySessionsAsync(activity.Id, new(sessions), ct);
        }
    }

    public static async Task RunAsync(IServiceProvider services, CancellationToken ct)
    {
        var db = services.GetRequiredService<LaborDbContext>();
        var password = services.GetRequiredService<IConfiguration>()["Demo:Password"] ?? "";
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(421301)", ct);
        if (await db.Users.AnyAsync(x => x.Username == "demo.admin", ct)) return;
        if (await db.Users.AnyAsync(ct)) throw new InvalidOperationException("Seed requires an empty demo database.");
        if (password.Length is < 12 or > 256) throw new InvalidOperationException("Configure Demo:Password with 12–256 characters.");
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow();
        var hasher = services.GetRequiredService<IPasswordAdapter>();
        UserAccount Account(string username, UserRole role)
        {
            var account = new UserAccount { Username = username, PasswordHash = "", Role = role, CreatedAt = now };
            account.PasswordHash = hasher.Hash(account, password);
            db.Add(account);
            return account;
        }
        var admin = Account("demo.admin", UserRole.Admin);
        Student CreateStudent(string username, string code, string name)
        {
            var user = Account(username, UserRole.Student);
            var student = new Student
            {
                UserId = user.Id,
                StudentCode = code,
                FullName = name,
                ClassName = "DEMO01",
                Faculty = "CNTT (DEMO)",
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Add(student);
            return student;
        }
        var first = CreateStudent("demo.student.a", "DEMO001", "Sinh viên A (DEMO)");
        var second = CreateStudent("demo.student.b", "DEMO002", "Sinh viên B (DEMO)");
        var day = DateOnly.FromDateTime(now.ToOffset(VietnamTime.Offset).DateTime);
        var days = new[] { 1, 2, 1, 3, -1, -3, 4, 5 };
        var starts = new[] { 7, 8, 9, 8, 7, 7, 7, 7 };
        var durations = new[] { 3, 3, 2, 2, 3, 3, 2, 2 };
        var capacity = new[] { 30, 10, 10, 1, 20, 20, 10, 1 };
        var activities = new List<LaborActivity>();
        for (var index = 0; index < ActivityCredits.Length; index++)
        {
            var (title, sessions) = ActivityCredits[index];
            var start = VietnamTime.StartOfDay(day.AddDays(days[index])).AddHours(starts[index]);
            var activity = new LaborActivity
            {
                Title = title,
                Description = Description(index),
                Location = Location,
                StartAt = start,
                EndAt = start.AddHours(durations[index]),
                Capacity = capacity[index],
                CreditSessions = sessions,
                CreatedBy = admin.Id,
                CreatedAt = now,
                UpdatedAt = now,
                Status = index switch { 4 => ActivityStatus.Closed, 5 => ActivityStatus.Completed, 6 => ActivityStatus.Draft, _ => ActivityStatus.Open }
            };
            activities.Add(activity);
            db.Add(activity);
        }
        LaborRegistration Register(Student student, int index, RegistrationStatus status)
        {
            var registration = new LaborRegistration
            {
                StudentId = student.Id,
                ActivityId = activities[index].Id,
                RegisteredAt = activities[index].StartAt.AddDays(-2),
                Status = status
            };
            db.Add(registration);
            return registration;
        }
        Register(second, 3, RegistrationStatus.Registered);
        Register(first, 4, RegistrationStatus.Registered);
        var completed = Register(first, 5, RegistrationStatus.Completed);
        db.Add(new Attendance { RegistrationId = completed.Id, Status = AttendanceStatus.Present, MarkedBy = admin.Id, MarkedAt = activities[5].EndAt });
        db.Add(new LaborResult { RegistrationId = completed.Id, RecognizedSessions = activities[5].CreditSessions, ConfirmedBy = admin.Id, ConfirmedAt = activities[5].EndAt });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
