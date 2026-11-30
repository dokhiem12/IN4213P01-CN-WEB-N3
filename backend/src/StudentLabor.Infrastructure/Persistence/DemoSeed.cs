using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StudentLabor.Application;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Domain;
namespace StudentLabor.Infrastructure.Persistence;

internal static class DemoSeed
{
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
        var titles = new[] { "Vệ sinh khuôn viên trường", "Chăm sóc cây xanh", "Vệ sinh phòng học", "Hỗ trợ sự kiện",
            "Sắp xếp tài liệu", "Vệ sinh khu vực chung", "Chuẩn bị khu sinh hoạt", "Hỗ trợ thư viện" };
        var days = new[] { 1, 2, 1, 3, -1, -3, 4, 5 };
        var starts = new[] { 7, 8, 9, 8, 7, 7, 7, 7 };
        var durations = new[] { 3, 3, 2, 2, 3, 3, 2, 2 };
        var sessions = new[] { 2, 1, 1, 1, 2, 3, 2, 1 };
        var capacity = new[] { 30, 10, 10, 1, 20, 20, 10, 1 };
        var activities = new List<LaborActivity>();
        for (var index = 0; index < titles.Length; index++)
        {
            var start = VietnamTime.StartOfDay(day.AddDays(days[index])).AddHours(starts[index]);
            var activity = new LaborActivity
            {
                Title = titles[index],
                Description = $"Công việc A{index + 1}, dữ liệu giả lập DEMO.",
                Location = "Cơ sở DEMO",
                StartAt = start,
                EndAt = start.AddHours(durations[index]),
                Capacity = capacity[index],
                CreditSessions = sessions[index],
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
