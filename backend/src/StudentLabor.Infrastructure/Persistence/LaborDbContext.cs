using Microsoft.EntityFrameworkCore;
using StudentLabor.Domain;

namespace StudentLabor.Infrastructure.Persistence;

public sealed partial class LaborDbContext(DbContextOptions<LaborDbContext> options) : DbContext(options)
{
    public DbSet<UserAccount> Users => Set<UserAccount>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<LaborActivity> Activities => Set<LaborActivity>();
    public DbSet<LaborRegistration> Registrations => Set<LaborRegistration>();
    public DbSet<Attendance> Attendances => Set<Attendance>();
    public DbSet<LaborResult> Results => Set<LaborResult>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasPostgresExtension("vector");

        var users = model.Entity<UserAccount>();
        users.ToTable("users", table => table.HasCheckConstraint("ck_users_role", """ "Role" IN ('Admin','Student') """));
        users.Property(x => x.Role).HasConversion<string>().HasMaxLength(12);
        users.Property(x => x.Username).HasMaxLength(100);
        users.HasIndex(x => x.Username).IsUnique().HasDatabaseName("ux_users_username");

        var students = model.Entity<Student>();
        students.ToTable("students");
        students.Property(x => x.StudentCode).HasMaxLength(40);
        students.Property(x => x.FullName).HasMaxLength(150);
        students.Property(x => x.ClassName).HasMaxLength(100);
        students.Property(x => x.Faculty).HasMaxLength(120);
        students.HasIndex(x => x.UserId).IsUnique();
        students.HasIndex(x => x.StudentCode).IsUnique().HasDatabaseName("ux_students_code");
        students.HasOne<UserAccount>().WithOne().HasForeignKey<Student>(x => x.UserId).OnDelete(DeleteBehavior.Restrict);

        var activities = model.Entity<LaborActivity>();
        activities.ToTable("labor_activities", table =>
        {
            table.HasCheckConstraint("ck_activities_window", """ "EndAt" > "StartAt"  """);
            table.HasCheckConstraint("ck_activities_capacity", """ "Capacity" > 0 """);
            table.HasCheckConstraint("ck_activities_credit", """
                ("CreditHours" IS NOT NULL OR "CreditSessions" IS NOT NULL)
                AND ("CreditHours" IS NULL OR "CreditHours" > 0)
                AND ("CreditSessions" IS NULL OR "CreditSessions" > 0)
                """);
            table.HasCheckConstraint("ck_activities_status", """ "Status" IN ('Draft','Open','Closed','Completed') """);
        });
        activities.Property(x => x.Title).HasMaxLength(200);
        activities.Property(x => x.Description).HasMaxLength(4000);
        activities.Property(x => x.Location).HasMaxLength(300);
        activities.Property(x => x.Status).HasConversion<string>().HasMaxLength(12);
        activities.Property(x => x.CreditHours).HasPrecision(9, 2);
        activities.HasIndex(x => new { x.Status, x.StartAt });
        activities.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);

        var registrations = model.Entity<LaborRegistration>();
        registrations.ToTable("labor_registrations", table =>
            table.HasCheckConstraint("ck_registrations_status", """ "Status" IN ('Registered','Completed','Absent') """));
        registrations.Property(x => x.Status).HasConversion<string>().HasMaxLength(12);
        registrations.HasIndex(x => new { x.ActivityId, x.StudentId }).IsUnique().HasDatabaseName("ux_registrations_activity_student");
        registrations.HasIndex(x => new { x.StudentId, x.Status });
        registrations.HasIndex(x => new { x.ActivityId, x.Status });
        registrations.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        registrations.HasOne<LaborActivity>().WithMany().HasForeignKey(x => x.ActivityId).OnDelete(DeleteBehavior.Restrict);

        var attendance = model.Entity<Attendance>();
        attendance.ToTable("attendance", table =>
            table.HasCheckConstraint("ck_attendance_status", """ "Status" IN ('Present','Absent') """));
        attendance.HasKey(x => x.RegistrationId);
        attendance.Property(x => x.Status).HasConversion<string>().HasMaxLength(12);
        attendance.HasOne<LaborRegistration>().WithOne().HasForeignKey<Attendance>(x => x.RegistrationId).OnDelete(DeleteBehavior.Restrict);
        attendance.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.MarkedBy).OnDelete(DeleteBehavior.Restrict);

        var results = model.Entity<LaborResult>();
        results.ToTable("labor_results", table => table.HasCheckConstraint("ck_results_credit", """
            ("RecognizedHours" IS NOT NULL OR "RecognizedSessions" IS NOT NULL)
            AND ("RecognizedHours" IS NULL OR "RecognizedHours" > 0)
            AND ("RecognizedSessions" IS NULL OR "RecognizedSessions" > 0)
            """));
        results.HasKey(x => x.RegistrationId);
        results.Property(x => x.RecognizedHours).HasPrecision(9, 2);
        results.HasOne<LaborRegistration>().WithOne().HasForeignKey<LaborResult>(x => x.RegistrationId).OnDelete(DeleteBehavior.Restrict);
        results.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ConfirmedBy).OnDelete(DeleteBehavior.Restrict);

        ConfigureAi(model);
    }
}
