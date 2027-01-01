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
    private const string AdminLogin = "admin";
    private const string StudentLogin = "sinhvien1";
    private const string LegacyAdmin = "demo.admin";
    // A correction slip needs a second organizer to approve it (docs/08, 8.3).
    private const string SecondAdminLogin = "admin2";
    private const string LegacyStudent = "demo.student.a";
    private const string Location = "Cơ sở DEMO";
    private static async Task EnsureSecondAdminAsync(IServiceProvider services, LaborDbContext db, string password,
        CancellationToken ct)
    {
        var existing = await db.Users.Where(x => x.Username == SecondAdminLogin).Select(x => (UserRole?)x.Role)
            .SingleOrDefaultAsync(ct);
        if (existing == UserRole.Admin) return;
        if (existing is not null)
            throw new InvalidOperationException(
                $"Cannot create the second admin: '{SecondAdminLogin}' is already used by a non-admin account.");
        if (password.Length is < 6 or > 256)
            throw new InvalidOperationException(
                $"Cannot create the second admin '{SecondAdminLogin}': configure Demo:Password with 6–256 characters " +
                "and run --seed again. No accounts were changed.");
        var account = new UserAccount
        {
            Username = SecondAdminLogin, PasswordHash = "", Role = UserRole.Admin,
            CreatedAt = services.GetRequiredService<TimeProvider>().GetUtcNow()
        };
        account.PasswordHash = services.GetRequiredService<IPasswordAdapter>().Hash(account, password);
        db.Add(account);
        await db.SaveChangesAsync(ct);
    }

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
                                : (creator.Username == LegacyAdmin || creator.Username == AdminLogin) && creator.Role == UserRole.Admin && activity.CreatedAt == creator.CreatedAt &&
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
        if (await db.Users.AnyAsync(x => x.Username == LegacyAdmin && x.Role == UserRole.Admin, ct))
        {
            var currentNow = services.GetRequiredService<TimeProvider>().GetUtcNow();
            await RenameLegacyAccountsAsync(db, ct);
            await EnsureSecondAdminAsync(services, db, password, ct);
            await EnsureDemoCatalogAsync(db, currentNow, ct);
            await EnsureFreshDemoOpenActivityAsync(db, currentNow, ct);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return;
        }
        if (await db.Users.AnyAsync(x => x.Username == AdminLogin && x.Role == UserRole.Admin, ct))
        {
            var currentNow = services.GetRequiredService<TimeProvider>().GetUtcNow();
            await EnsureSecondAdminAsync(services, db, password, ct);
            await EnsureDemoCatalogAsync(db, currentNow, ct);
            await EnsureFreshDemoOpenActivityAsync(db, currentNow, ct);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return;
        }
        if (await db.Users.AnyAsync(ct)) throw new InvalidOperationException("Seed requires an empty demo database.");
        if (password.Length is < 6 or > 256) throw new InvalidOperationException("Configure Demo:Password with 6–256 characters.");
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow();
        var hasher = services.GetRequiredService<IPasswordAdapter>();
        UserAccount Account(string username, UserRole role)
        {
            var account = new UserAccount { Username = username, PasswordHash = "", Role = role, CreatedAt = now };
            account.PasswordHash = hasher.Hash(account, password);
            db.Add(account);
            return account;
        }
        var admin = Account(AdminLogin, UserRole.Admin);
        Account(SecondAdminLogin, UserRole.Admin);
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
                Major = "Kỹ thuật phần mềm (DEMO)",
                Cohort = "K24 (DEMO)",
                SchoolEmail = code.ToLowerInvariant() + "@example.edu",
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Add(student);
            return student;
        }
        var first = CreateStudent(StudentLogin, "DEMO001", "Sinh viên A (DEMO)");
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
        db.Add(new SessionCreditEntry { StudentId = completed.StudentId, Sessions = activities[5].CreditSessions ?? 0,
            SourceKind = CreditSourceKind.ActivityResult, SourceId = completed.Id, RecordedBy = admin.Id, RecordedAt = activities[5].EndAt });
        SeedReducedStudent(db, CreateStudent("demo.student.c", "DEMO003", "Sinh viên C (DEMO)"), admin.Id, day);
        await EnsureDemoCatalogAsync(db, now, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private static async Task EnsureDemoCatalogAsync(LaborDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        const string demoFaculty = "CNTT (DEMO)";
        const string demoClass = "DEMO01";
        var faculty = await db.Faculties.SingleOrDefaultAsync(x => x.Name.ToLower() == demoFaculty.ToLower(), ct);
        if (faculty is null)
        {
            faculty = new AcademicFaculty { Name = demoFaculty, IsActive = true, CreatedAt = now };
            db.Faculties.Add(faculty);
            await db.SaveChangesAsync(ct);
        }
        if (!await db.AcademicClasses.AnyAsync(x => x.FacultyId == faculty.Id && x.Name.ToLower() == demoClass.ToLower(), ct))
        {
            db.AcademicClasses.Add(new AcademicClass { FacultyId = faculty.Id, Name = demoClass, IsActive = true, CreatedAt = now });
        }
    }

    // Only upgrade the original pair created together by the development seed.
    // Updating usernames in place preserves passwords, user IDs and linked records.
    private static async Task RenameLegacyAccountsAsync(LaborDbContext db, CancellationToken ct)
    {
        var pair = await (from admin in db.Users
                          join account in db.Users on admin.CreatedAt equals account.CreatedAt
                          join student in db.Students on account.Id equals student.UserId
                          where admin.Username == LegacyAdmin && admin.Role == UserRole.Admin &&
                                account.Username == LegacyStudent && account.Role == UserRole.Student &&
                                student.StudentCode == "DEMO001" && student.CreatedAt == account.CreatedAt
                          select new { AdminId = admin.Id, StudentId = account.Id }).SingleOrDefaultAsync(ct);
        if (pair is null)
            throw new InvalidOperationException("Cannot identify the original demo accounts. No accounts were changed.");
        if (await db.Users.AnyAsync(x => x.Username == AdminLogin || x.Username == StudentLogin, ct) ||
            await db.Signups.AnyAsync(x => x.StudentCode.ToLower() == AdminLogin || x.StudentCode.ToLower() == StudentLogin, ct))
            throw new InvalidOperationException("A demo login conflicts with an account or signup. No accounts were changed.");

        var updated = await db.Users.Where(x => (x.Id == pair.AdminId && x.Username == LegacyAdmin) ||
                                                (x.Id == pair.StudentId && x.Username == LegacyStudent))
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.Username, x => x.Id == pair.AdminId ? AdminLogin : StudentLogin), ct);
        if (updated != 2) throw new InvalidOperationException("Demo accounts changed concurrently. Rename cancelled.");
    }

    // DEMO student with a reduced requirement who is waiting for the paper certificate: one regular result,
    // one result credited because heavy rain ended the work early, and the evidence-backed reduction.
    private static void SeedReducedStudent(LaborDbContext db, Student student, Guid adminId, DateOnly day)
    {
        LaborActivity Past(string title, string description, int daysAgo, int sessions, WorkCategory category)
        {
            var start = VietnamTime.StartOfDay(day.AddDays(-daysAgo)).AddHours(7);
            var activity = new LaborActivity
            {
                Title = title, Description = description, Location = Location, StartAt = start, EndAt = start.AddHours(3),
                Capacity = 10, CreditSessions = sessions, WorkCategory = category, CreatedBy = adminId,
                CreatedAt = start.AddDays(-7), UpdatedAt = start.AddHours(3), Status = ActivityStatus.Completed
            };
            db.Add(activity);
            return activity;
        }
        var completedActivity = Past("Hỗ trợ hội nghị khoa (DEMO)", "Công việc A9, dữ liệu giả lập DEMO.", 8, 2, WorkCategory.EventSupport);
        var rained = Past("Dọn sân sau mưa (DEMO)", "Công việc A10, dữ liệu giả lập DEMO.", 6, 3, WorkCategory.CampusCleaning);
        rained.Weather = WeatherCondition.HeavyRain;
        rained.WeatherNote = "Mưa lớn lúc 8:00 (DEMO)";
        rained.EndedEarlyAt = rained.StartAt.AddHours(1);
        void Complete(LaborActivity activity, string? area, bool byWeather)
        {
            var endAt = activity.EndedEarlyAt ?? activity.EndAt;
            var registration = new LaborRegistration
            {
                StudentId = student.Id, ActivityId = activity.Id, RegisteredAt = activity.StartAt.AddDays(-2),
                Status = RegistrationStatus.Completed, WorkArea = area, IsAreaLeader = area is not null
            };
            db.Add(registration);
            db.Add(new Attendance
            {
                RegistrationId = registration.Id, Status = AttendanceStatus.Present, CheckedInAt = activity.StartAt.AddMinutes(10),
                CheckedInBy = adminId, CheckedOutAt = endAt, CheckedOutBy = adminId, MarkedBy = adminId, MarkedAt = endAt
            });
            db.Add(new LaborResult
            {
                RegistrationId = registration.Id, RecognizedSessions = activity.CreditSessions, ConfirmedBy = adminId, ConfirmedAt = endAt,
                ByWeather = byWeather, RecognitionReason = byWeather ? "Mưa lớn, sinh viên có mặt được công nhận (DEMO)" : null
            });
            db.Add(new SessionCreditEntry
            {
                StudentId = student.Id, Sessions = activity.CreditSessions ?? 0, SourceKind = CreditSourceKind.ActivityResult,
                SourceId = registration.Id, RecordedBy = adminId, RecordedAt = endAt
            });
        }
        Complete(completedActivity, null, false);
        Complete(rained, "Sân trước nhà A (DEMO)", true);
        var decidedAt = rained.EndAt.AddHours(1);
        const string evidence = "Giấy xác nhận hạn chế vận động DEMO-01";
        var required = (completedActivity.CreditSessions ?? 0) + 3;
        db.Add(new LaborReduction { StudentId = student.Id, RequiredSessions = required, EvidenceReference = evidence, DecidedBy = adminId, DecidedAt = decidedAt });
        db.Add(new LaborReductionDecision
        {
            StudentId = student.Id, Action = ReductionAction.Set, RequiredSessions = required, EvidenceReference = evidence,
            DecidedBy = adminId, DecidedAt = decidedAt
        });
    }

    // Ensures an already-seeded DEMO database still has an open activity with slots when older demo dates have passed,
    // without modifying existing activities or registration history.
    private static async Task EnsureFreshDemoOpenActivityAsync(LaborDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var hasOpenAvailable = await ActivityRepository.WithCounts(ActivityRepository.OpenForRegistration(db.Activities, now), db)
            .AnyAsync(x => x.Count < x.Activity.Capacity, ct);
        if (hasOpenAvailable) return;

        var adminId = await db.Users.Where(x => x.Username == AdminLogin && x.Role == UserRole.Admin)
            .Select(x => x.Id).FirstOrDefaultAsync(ct);
        if (adminId == Guid.Empty) return;

        var day = DateOnly.FromDateTime(now.ToOffset(VietnamTime.Offset).DateTime);
        var start = VietnamTime.StartOfDay(day.AddDays(2)).AddHours(8);
        const string title = "Vệ sinh khuôn viên bổ sung (DEMO)";
        if (await db.Activities.AnyAsync(x => x.Title == title && x.StartAt == start, ct)) return;

        db.Add(new LaborActivity
        {
            Title = title,
            Description = "Đợt lao động mở đăng ký bổ sung theo ngày chạy DEMO.",
            Location = Location,
            StartAt = start,
            EndAt = start.AddHours(2),
            Capacity = 20,
            CreditSessions = 2,
            CreatedBy = adminId,
            CreatedAt = now,
            UpdatedAt = now,
            Status = ActivityStatus.Open
        });
        await db.SaveChangesAsync(ct);
    }
}
