using Microsoft.EntityFrameworkCore;
using StudentLabor.Domain;

namespace StudentLabor.Infrastructure.Persistence;

public sealed partial class LaborDbContext(DbContextOptions<LaborDbContext> options) : DbContext(options)
{
    public DbSet<UserAccount> Users => Set<UserAccount>();
    public DbSet<StudentSignup> Signups => Set<StudentSignup>();
    public DbSet<PasswordResetRequest> PasswordResets => Set<PasswordResetRequest>();
    public DbSet<EmailPasswordResetOtp> EmailPasswordResetOtps => Set<EmailPasswordResetOtp>();
    public DbSet<StudentFeedback> Feedback => Set<StudentFeedback>();
    public DbSet<ParticipationReview> ParticipationReviews => Set<ParticipationReview>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<AcademicFaculty> Faculties => Set<AcademicFaculty>();
    public DbSet<AcademicClass> AcademicClasses => Set<AcademicClass>();
    public DbSet<LaborActivity> Activities => Set<LaborActivity>();
    public DbSet<LaborRegistration> Registrations => Set<LaborRegistration>();
    public DbSet<Attendance> Attendances => Set<Attendance>();
    public DbSet<LaborResult> Results => Set<LaborResult>();
    public DbSet<SessionCreditEntry> SessionCredits => Set<SessionCreditEntry>();
    public DbSet<LaborReduction> Reductions => Set<LaborReduction>();
    public DbSet<CompletionCertificate> Certificates => Set<CompletionCertificate>();
    public DbSet<LaborReductionDecision> ReductionDecisions => Set<LaborReductionDecision>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<ActivityAnnouncement> Announcements => Set<ActivityAnnouncement>();
    public DbSet<GeneralNotice> Notices => Set<GeneralNotice>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AttendanceCorrection> Corrections => Set<AttendanceCorrection>();
    public DbSet<ClassRegistrationRequest> ClassRequests => Set<ClassRegistrationRequest>();
    public DbSet<ClassRequestMember> ClassRequestMembers => Set<ClassRequestMember>();
    public DbSet<ClassRequestEvent> ClassRequestEvents => Set<ClassRequestEvent>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasPostgresExtension("vector");

        var users = model.Entity<UserAccount>();
        users.ToTable("users", table => table.HasCheckConstraint("ck_users_role", """ "Role" IN ('Admin','Student') """));
        users.Property(x => x.Role).HasConversion<string>().HasMaxLength(12);
        users.Property(x => x.Username).HasMaxLength(100);
        users.Property(x => x.SessionVersion).IsConcurrencyToken();
        users.HasIndex(x => x.Username).IsUnique().HasDatabaseName("ux_users_username");

        var signups = model.Entity<StudentSignup>();
        signups.ToTable("student_signups");
        signups.Property(x => x.StudentCode).HasMaxLength(40);
        signups.Property(x => x.Email).HasMaxLength(254);
        signups.Property(x => x.FullName).HasMaxLength(150);
        signups.Property(x => x.ClassName).HasMaxLength(100);
        signups.Property(x => x.Faculty).HasMaxLength(120);
        signups.HasIndex(x => x.StudentCode).IsUnique().HasDatabaseName("ux_signups_code");

        var students = model.Entity<Student>();
        students.ToTable("students", table =>
        {
            table.HasCheckConstraint("ck_students_gender", """ "Gender" IS NULL OR "Gender" IN ('Male','Female') """);
            table.HasCheckConstraint("ck_students_school_email_verified", """
                ("SchoolEmailVerifiedAt" IS NULL) = ("SchoolEmailVerifiedBy" IS NULL)
                AND ("SchoolEmailVerifiedAt" IS NULL OR "SchoolEmail" IS NOT NULL)
                """);
            table.HasCheckConstraint("ck_students_lock", """ ("LockedAt" IS NULL) = ("LockReason" IS NULL) """);
        });
        students.Property(x => x.StudentCode).HasMaxLength(40);
        students.Property(x => x.FullName).HasMaxLength(150);
        students.Property(x => x.LockReason).HasMaxLength(300);
        students.Property(x => x.ClassName).HasMaxLength(100);
        students.Property(x => x.Faculty).HasMaxLength(120);
        students.Property(x => x.Major).HasMaxLength(150);
        students.Property(x => x.Cohort).HasMaxLength(40);
        students.Property(x => x.SchoolEmail).HasMaxLength(254);
        students.Property(x => x.Phone).HasMaxLength(24);
        students.Property(x => x.Gender).HasConversion<string>().HasMaxLength(12);
        students.HasIndex(x => x.UserId).IsUnique();
        students.HasIndex(x => x.StudentCode).IsUnique().HasDatabaseName("ux_students_code");
        students.HasIndex(x => x.SchoolEmail).HasDatabaseName("ix_students_school_email");
        // DEMO rule: at most one active class representative per class.
        students.HasIndex(x => x.ClassName).IsUnique().HasFilter(""" "IsClassRepresentative" """)
            .HasDatabaseName("ux_students_class_representative");
        students.HasOne<UserAccount>().WithOne().HasForeignKey<Student>(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        students.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.SchoolEmailVerifiedBy).OnDelete(DeleteBehavior.Restrict);

        var faculties = model.Entity<AcademicFaculty>();
        faculties.ToTable("faculties", table =>
            table.HasCheckConstraint("ck_faculties_name_not_blank", """ btrim("Name") <> '' """));
        faculties.Property(x => x.Name).HasMaxLength(120);
        faculties.Property(x => x.IsActive).HasDefaultValue(true);

        var academicClasses = model.Entity<AcademicClass>();
        academicClasses.ToTable("academic_classes", table =>
            table.HasCheckConstraint("ck_academic_classes_name_not_blank", """ btrim("Name") <> '' """));
        academicClasses.Property(x => x.Name).HasMaxLength(100);
        academicClasses.Property(x => x.IsActive).HasDefaultValue(true);
        academicClasses.HasIndex(x => x.FacultyId).HasDatabaseName("ix_academic_classes_faculty");
        academicClasses.HasOne<AcademicFaculty>().WithMany().HasForeignKey(x => x.FacultyId).OnDelete(DeleteBehavior.Restrict);

        var resets = model.Entity<PasswordResetRequest>();
        resets.ToTable("password_reset_requests", table => table.HasCheckConstraint("ck_password_reset_issued", """
            ("CodeHash" IS NULL AND "ExpiresAt" IS NULL AND "IssuedBy" IS NULL)
            OR ("CodeHash" IS NOT NULL AND "ExpiresAt" IS NOT NULL AND "IssuedBy" IS NOT NULL)
            """));
        resets.Property(x => x.CodeHash).HasMaxLength(64).IsConcurrencyToken();
        resets.HasIndex(x => x.StudentId).IsUnique();
        resets.HasOne<Student>().WithOne().HasForeignKey<PasswordResetRequest>(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        resets.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.IssuedBy).OnDelete(DeleteBehavior.Restrict);

        var emailOtps = model.Entity<EmailPasswordResetOtp>();
        emailOtps.ToTable("email_password_reset_otps", table =>
        {
            table.HasCheckConstraint("ck_email_otps_counts", """ "FailedAttempts" >= 0 AND "SendCount" >= 0 AND "Version" >= 0 """);
        });
        emailOtps.Property(x => x.TargetEmail).HasMaxLength(254);
        emailOtps.Property(x => x.OtpHash).HasMaxLength(64);
        emailOtps.Property(x => x.ResetTokenHash).HasMaxLength(64);
        emailOtps.Property(x => x.Version).IsConcurrencyToken();
        emailOtps.HasIndex(x => x.StudentId).IsUnique().HasDatabaseName("ux_email_otps_student");
        emailOtps.HasIndex(x => x.ResetTokenHash).IsUnique().HasFilter(""" "ResetTokenHash" IS NOT NULL """)
            .HasDatabaseName("ux_email_otps_reset_token");
        emailOtps.HasOne<Student>().WithOne().HasForeignKey<EmailPasswordResetOtp>(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);

        var activities = model.Entity<LaborActivity>();
        activities.ToTable("labor_activities", table =>
        {
            table.HasCheckConstraint("ck_activities_window", """ "EndAt" > "StartAt"  """);
            table.HasCheckConstraint("ck_activities_registration_deadline",
                """ "RegistrationDeadline" IS NULL OR "RegistrationDeadline" <= "StartAt" """);
            table.HasCheckConstraint("ck_activities_capacity", """ "Capacity" > 0 """);
            table.HasCheckConstraint("ck_activities_credit", """
                ("CreditHours" IS NOT NULL OR "CreditSessions" IS NOT NULL)
                AND ("CreditHours" IS NULL OR "CreditHours" > 0)
                AND ("CreditSessions" IS NULL OR "CreditSessions" > 0)
                """);
            table.HasCheckConstraint("ck_activities_status", """ "Status" IN ('Draft','Open','Closed','Completed','Cancelled') """);
            table.HasCheckConstraint("ck_activities_enrollment_mode",
                """ "EnrollmentMode" IN ('SelfRegistration','Assigned','Mixed') """);
            table.HasCheckConstraint("ck_activities_cancellation_details", """
                CASE WHEN "Status" = 'Cancelled' THEN
                    "CancelledAt" IS NOT NULL AND "CancelledBy" IS NOT NULL AND "CancellationReason" IS NOT NULL
                ELSE "CancelledAt" IS NULL AND "CancelledBy" IS NULL AND "CancellationReason" IS NULL END
                """);
            table.HasCheckConstraint("ck_activities_work_category", """ "WorkCategory" IN ('CampusCleaning','EventSupport') """);
            table.HasCheckConstraint("ck_activities_work_intensity", """ "WorkIntensity" IN ('Light','Heavy','Mixed') """);
            table.HasCheckConstraint("ck_activities_gender_eligibility", """ "GenderEligibility" IN ('All','MaleOnly','FemaleOnly') """);
            table.HasCheckConstraint("ck_activities_weather", """
                ("Weather" IS NULL OR "Weather" IN ('LightRain','HeavyRain'))
                AND ("Weather" IS NOT NULL OR ("WeatherNote" IS NULL AND "EndedEarlyAt" IS NULL))
                AND ("EndedEarlyAt" IS NULL OR ("EndedEarlyAt" >= "StartAt" AND "EndedEarlyAt" < "EndAt"))
                """);
            table.HasCheckConstraint("ck_activities_class_priority",
                """ ("PriorityClassName" IS NULL) = ("PriorityUntil" IS NULL) """);
            table.HasCheckConstraint("ck_activities_gps", """
                ("Latitude" IS NULL) = ("Longitude" IS NULL)
                AND ("Latitude" IS NULL OR ("Latitude" BETWEEN -90 AND 90 AND "Longitude" BETWEEN -180 AND 180))
                AND ("AllowedRadiusMeters" IS NULL OR ("Latitude" IS NOT NULL AND "AllowedRadiusMeters" > 0))
                """);
        });
        activities.Property(x => x.Title).HasMaxLength(200);
        activities.Property(x => x.Description).HasMaxLength(4000);
        activities.Property(x => x.Location).HasMaxLength(300);
        activities.Property(x => x.EligibleFaculty).HasMaxLength(120);
        activities.Property(x => x.EligibleClassName).HasMaxLength(100);
        activities.Property(x => x.PriorityClassName).HasMaxLength(100);
        activities.Property(x => x.CompletionCriteria).HasMaxLength(4000);
        activities.Property(x => x.CancellationReason).HasMaxLength(1000);
        activities.Property(x => x.EnrollmentMode).HasConversion<string>().HasMaxLength(16)
            .HasDefaultValue(EnrollmentMode.SelfRegistration);
        activities.Property(x => x.Status).HasConversion<string>().HasMaxLength(12);
        activities.Property(x => x.WorkCategory).HasConversion<string>().HasMaxLength(16)
            .HasDefaultValue(WorkCategory.CampusCleaning);
        activities.Property(x => x.WorkIntensity).HasConversion<string>().HasMaxLength(16)
            .HasDefaultValue(WorkIntensity.Mixed).HasSentinel((WorkIntensity)(-1));
        activities.Property(x => x.GenderEligibility).HasConversion<string>().HasMaxLength(16)
            .HasDefaultValue(GenderEligibility.All);
        activities.Property(x => x.Weather).HasConversion<string>().HasMaxLength(12);
        activities.Property(x => x.WeatherNote).HasMaxLength(500);
        activities.Property(x => x.CreditHours).HasPrecision(9, 2);
        activities.HasIndex(x => new { x.Status, x.StartAt });
        activities.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
        activities.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CancelledBy).OnDelete(DeleteBehavior.Restrict);

        var registrations = model.Entity<LaborRegistration>();
        registrations.ToTable("labor_registrations", table =>
        {
            table.HasCheckConstraint("ck_registrations_status", """ "Status" IN ('Registered','Completed','Absent','Cancelled') """);
            table.HasCheckConstraint("ck_registrations_cancelled_at", """ ("Status" = 'Cancelled') = ("CancelledAt" IS NOT NULL) """);
            table.HasCheckConstraint("ck_registrations_activity_cancellation",
                """ NOT "CancelledByActivity" OR "Status" = 'Cancelled' """);
            table.HasCheckConstraint("ck_registrations_removal", """
                ("RemovedBy" IS NULL) = ("RemovalReason" IS NULL)
                AND ("RemovedBy" IS NULL OR "Status" = 'Cancelled')
                """);
            table.HasCheckConstraint("ck_registrations_area_leader", """ NOT "IsAreaLeader" OR "WorkArea" IS NOT NULL """);
        });
        registrations.Property(x => x.RemovalReason).HasMaxLength(1000);
        registrations.Property(x => x.WorkArea).HasMaxLength(100);
        registrations.HasIndex(x => new { x.ActivityId, x.WorkArea });
        registrations.Property(x => x.IsAreaLeader).HasDefaultValue(false);
        registrations.HasIndex(x => new { x.ActivityId, x.WorkArea }, "ux_registrations_area_leader").IsUnique()
            .HasFilter(""" "IsAreaLeader" AND "Status" <> 'Cancelled' """);
        registrations.Property(x => x.Status).HasConversion<string>().HasMaxLength(12);
        registrations.HasIndex(x => new { x.ActivityId, x.StudentId }).IsUnique()
            .HasFilter(""" "Status" <> 'Cancelled' """).HasDatabaseName("ux_registrations_activity_student");
        registrations.HasIndex(x => new { x.StudentId, x.Status });
        registrations.HasIndex(x => new { x.ActivityId, x.Status });
        registrations.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        registrations.HasOne<LaborActivity>().WithMany().HasForeignKey(x => x.ActivityId).OnDelete(DeleteBehavior.Restrict);
        registrations.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.AssignedBy).OnDelete(DeleteBehavior.Restrict);
        registrations.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.RemovedBy).OnDelete(DeleteBehavior.Restrict);

        var feedback = model.Entity<StudentFeedback>();
        feedback.ToTable("student_feedback", table =>
        {
            table.HasCheckConstraint("ck_feedback_content", """
                (("ActivityId" IS NULL AND "Rating" IS NULL AND "Message" IS NOT NULL)
                OR ("ActivityId" IS NOT NULL AND "Rating" IS NOT NULL AND "Rating" BETWEEN 1 AND 5))
                AND ("Message" IS NULL OR btrim("Message") <> '')
                """);
            table.HasCheckConstraint("ck_feedback_reply", """
                ("Reply" IS NULL AND "RepliedBy" IS NULL AND "RepliedAt" IS NULL)
                OR ("Reply" IS NOT NULL AND btrim("Reply") <> '' AND "RepliedBy" IS NOT NULL AND "RepliedAt" IS NOT NULL)
                """);
        });
        feedback.Property(x => x.Message).HasMaxLength(1000);
        feedback.Property(x => x.Reply).HasMaxLength(1000);
        feedback.Property(x => x.RepliedAt).IsConcurrencyToken();
        feedback.HasIndex(x => new { x.StudentId, x.ActivityId }).IsUnique()
            .HasFilter(""" "ActivityId" IS NOT NULL """).HasDatabaseName("ux_feedback_student_activity");
        feedback.HasIndex(x => new { x.StudentId, x.SubmittedAt });
        feedback.HasIndex(x => x.SubmittedAt);
        feedback.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        feedback.HasOne<LaborActivity>().WithMany().HasForeignKey(x => x.ActivityId).OnDelete(DeleteBehavior.Restrict);
        feedback.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.RepliedBy).OnDelete(DeleteBehavior.Restrict);

        var reviews = model.Entity<ParticipationReview>();
        reviews.ToTable("participation_reviews", table =>
            table.HasCheckConstraint("ck_participation_rating", """ "Rating" BETWEEN 1 AND 5 """));
        reviews.HasKey(x => x.RegistrationId);
        reviews.Property(x => x.Comment).HasMaxLength(1000);
        reviews.HasOne<LaborRegistration>().WithOne().HasForeignKey<ParticipationReview>(x => x.RegistrationId)
            .OnDelete(DeleteBehavior.Restrict);
        reviews.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ReviewedBy).OnDelete(DeleteBehavior.Restrict);

        var attendance = model.Entity<Attendance>();
        attendance.ToTable("attendance", table =>
        {
            table.HasCheckConstraint("ck_attendance_status", """ "Status" IN ('Present','Absent') """);
            table.HasCheckConstraint("ck_attendance_visit_order",
                """ "CheckedInAt" IS NULL OR "CheckedOutAt" IS NULL OR "CheckedInAt" <= "CheckedOutAt" """);
            table.HasCheckConstraint("ck_attendance_visit_recorded_by", """
                ("CheckedInAt" IS NULL) = ("CheckedInBy" IS NULL)
                AND ("CheckedOutAt" IS NULL) = ("CheckedOutBy" IS NULL)
                AND ("Status" = 'Present' OR ("CheckedInAt" IS NULL AND "CheckedOutAt" IS NULL))
                """);
            table.HasCheckConstraint("ck_attendance_checkin_gps", """
                ("CheckInLatitude" IS NULL) = ("CheckInLongitude" IS NULL)
                AND ("CheckInLatitude" IS NULL OR ("CheckInLatitude" BETWEEN -90 AND 90 AND "CheckInLongitude" BETWEEN -180 AND 180))
                AND ("CheckInAccuracyMeters" IS NULL OR "CheckInAccuracyMeters" >= 0)
                AND ("CheckInDistanceMeters" IS NULL OR "CheckInDistanceMeters" >= 0)
                AND ("CheckInLocationStatus" IS NULL OR "CheckInLocationStatus" IN ('Verified','OutOfRange','Unavailable','NotConfigured'))
                AND ("CheckedInAt" IS NOT NULL OR ("CheckInLatitude" IS NULL AND "CheckInLongitude" IS NULL AND "CheckInAccuracyMeters" IS NULL AND "CheckInDistanceMeters" IS NULL AND "CheckInLocationStatus" IS NULL))
                """);
            table.HasCheckConstraint("ck_attendance_checkout_gps", """
                ("CheckOutLatitude" IS NULL) = ("CheckOutLongitude" IS NULL)
                AND ("CheckOutLatitude" IS NULL OR ("CheckOutLatitude" BETWEEN -90 AND 90 AND "CheckOutLongitude" BETWEEN -180 AND 180))
                AND ("CheckOutAccuracyMeters" IS NULL OR "CheckOutAccuracyMeters" >= 0)
                AND ("CheckOutDistanceMeters" IS NULL OR "CheckOutDistanceMeters" >= 0)
                AND ("CheckOutLocationStatus" IS NULL OR "CheckOutLocationStatus" IN ('Verified','OutOfRange','Unavailable','NotConfigured'))
                AND ("CheckedOutAt" IS NOT NULL OR ("CheckOutLatitude" IS NULL AND "CheckOutLongitude" IS NULL AND "CheckOutAccuracyMeters" IS NULL AND "CheckOutDistanceMeters" IS NULL AND "CheckOutLocationStatus" IS NULL))
                """);
        });
        attendance.HasKey(x => x.RegistrationId);
        attendance.Property(x => x.Status).HasConversion<string>().HasMaxLength(12);
        attendance.Property(x => x.CheckInLocationStatus).HasConversion<string>().HasMaxLength(20);
        attendance.Property(x => x.CheckOutLocationStatus).HasConversion<string>().HasMaxLength(20);
        attendance.HasOne<LaborRegistration>().WithOne().HasForeignKey<Attendance>(x => x.RegistrationId).OnDelete(DeleteBehavior.Restrict);
        attendance.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.MarkedBy).OnDelete(DeleteBehavior.Restrict);
        attendance.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CheckedInBy).OnDelete(DeleteBehavior.Restrict);
        attendance.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CheckedOutBy).OnDelete(DeleteBehavior.Restrict);

        var results = model.Entity<LaborResult>();
        results.ToTable("labor_results", table => table.HasCheckConstraint("ck_results_credit", """
            ("RecognizedHours" IS NOT NULL OR "RecognizedSessions" IS NOT NULL)
            AND ("RecognizedHours" IS NULL OR "RecognizedHours" > 0)
            AND ("RecognizedSessions" IS NULL OR "RecognizedSessions" >= 0)
            """));
        results.HasKey(x => x.RegistrationId);
        results.Property(x => x.RecognizedHours).HasPrecision(9, 2);
        results.Property(x => x.RecognizedSessions).HasPrecision(12, 2);
        results.Property(x => x.RecognitionReason).HasMaxLength(1000);
        results.Property(x => x.ByWeather).HasDefaultValue(false);
        results.HasOne<LaborRegistration>().WithOne().HasForeignKey<LaborResult>(x => x.RegistrationId).OnDelete(DeleteBehavior.Restrict);
        results.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ConfirmedBy).OnDelete(DeleteBehavior.Restrict);

        var credits = model.Entity<SessionCreditEntry>();
        credits.ToTable("session_credit_entries", table =>
        {
            table.HasCheckConstraint("ck_session_credit_source", """ "SourceKind" IN ('ActivityResult', 'Adjustment') """);
            table.HasCheckConstraint("ck_session_credit_activity_result",
                """ "SourceKind" <> 'ActivityResult' OR "Sessions" >= 0 """);
        });
        credits.Property(x => x.SourceKind).HasConversion<string>().HasMaxLength(24);
        credits.Property(x => x.Sessions).HasPrecision(12, 2);
        credits.HasIndex(x => new { x.SourceKind, x.SourceId }).IsUnique().HasDatabaseName("ux_session_credit_source");
        credits.HasIndex(x => x.StudentId);
        credits.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        credits.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.RecordedBy).OnDelete(DeleteBehavior.Restrict);

        var reductions = model.Entity<LaborReduction>();
        reductions.ToTable("labor_reductions", table =>
            table.HasCheckConstraint("ck_labor_reductions_required", """ "RequiredSessions" > 0 """));
        reductions.HasKey(x => x.StudentId);
        reductions.Property(x => x.EvidenceReference).HasMaxLength(300);
        reductions.HasOne<Student>().WithOne().HasForeignKey<LaborReduction>(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        reductions.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.DecidedBy).OnDelete(DeleteBehavior.Restrict);

        var certificates = model.Entity<CompletionCertificate>();
        certificates.ToTable("completion_certificates", table =>
        {
            table.HasCheckConstraint("ck_certificates_collected", """
                ("CollectedAt" IS NULL) = ("CollectedBy" IS NULL)
                AND ("CollectedAt" IS NULL OR "CollectedAt" >= "PickupFrom")
                """);
            table.HasCheckConstraint("ck_certificates_revoked", """
                ("RevokedAt" IS NULL) = ("RevokedBy" IS NULL)
                AND ("RevokedAt" IS NULL) = ("RevocationReason" IS NULL)
                AND ("RevokedAt" IS NULL OR "CollectedAt" IS NULL)
                """);
            table.HasCheckConstraint("ck_certificates_sessions",
                """ "RequiredSessions" > 0 AND "TotalSessions" >= "RequiredSessions" AND "PickupFrom" > "IssuedAt" """);
        });
        certificates.Property(x => x.Number).HasMaxLength(80);
        certificates.Property(x => x.TotalSessions).HasPrecision(12, 2);
        certificates.Property(x => x.RevocationReason).HasMaxLength(500);
        // One active certificate per student; revoked rows stay for audit.
        certificates.HasIndex(x => x.StudentId).IsUnique().HasFilter(""" "RevokedAt" IS NULL """)
            .HasDatabaseName("ux_certificates_student");
        certificates.HasIndex(x => x.Number).IsUnique().HasDatabaseName("ux_certificates_number");
        certificates.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        certificates.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.IssuedBy).OnDelete(DeleteBehavior.Restrict);
        certificates.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CollectedBy).OnDelete(DeleteBehavior.Restrict);
        certificates.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.RevokedBy).OnDelete(DeleteBehavior.Restrict);

        var decisions = model.Entity<LaborReductionDecision>();
        decisions.ToTable("labor_reduction_decisions", table =>
        {
            table.HasCheckConstraint("ck_reduction_decisions_action", """ "Action" IN ('Set','Removed') """);
            table.HasCheckConstraint("ck_reduction_decisions_values", """
                CASE WHEN "Action" = 'Set' THEN "RequiredSessions" > 0 AND "EvidenceReference" IS NOT NULL
                ELSE "RequiredSessions" IS NULL AND "EvidenceReference" IS NULL END
                """);
        });
        decisions.Property(x => x.Action).HasConversion<string>().HasMaxLength(12);
        decisions.Property(x => x.EvidenceReference).HasMaxLength(300);
        decisions.HasIndex(x => new { x.StudentId, x.DecidedAt });
        decisions.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        decisions.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.DecidedBy).OnDelete(DeleteBehavior.Restrict);

        var notifications = model.Entity<Notification>();
        notifications.ToTable("notifications");
        notifications.Property(x => x.Type).HasConversion<string>().HasMaxLength(40);
        notifications.Property(x => x.Title).HasMaxLength(200);
        notifications.Property(x => x.Message).HasMaxLength(1000);
        notifications.Property(x => x.ReferenceType).HasMaxLength(40);
        notifications.HasIndex(x => new { x.UserId, x.IsRead, x.CreatedAt })
            .HasDatabaseName("ix_notifications_user_read_created");
        notifications.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);

        notifications.HasIndex(x => new { x.UserId, x.Type, x.ReferenceId }, "ux_notifications_reminder").IsUnique()
            .HasFilter(""" "Type" = 'ActivityReminder' """);

        var announcements = model.Entity<ActivityAnnouncement>();
        announcements.ToTable("activity_announcements", table =>
            table.HasCheckConstraint("ck_announcement_recipients", """ "RecipientCount" > 0 """));
        announcements.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        announcements.Property(x => x.Faculty).HasMaxLength(120);
        announcements.Property(x => x.ClassName).HasMaxLength(100);
        announcements.Property(x => x.Note).HasMaxLength(300);
        announcements.HasIndex(x => new { x.ActivityId, x.SentAt });
        announcements.HasOne<LaborActivity>().WithMany().HasForeignKey(x => x.ActivityId).OnDelete(DeleteBehavior.Restrict);
        announcements.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.SentBy).OnDelete(DeleteBehavior.Restrict);

        var notices = model.Entity<GeneralNotice>();
        notices.ToTable("general_notices");
        notices.Property(x => x.Title).HasMaxLength(150);
        notices.Property(x => x.Content).HasMaxLength(1000);
        notices.HasIndex(x => x.ExpiresOn);
        notices.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);

        var audit = model.Entity<AuditLog>();
        audit.ToTable("audit_logs");
        audit.Property(x => x.Category).HasMaxLength(40);
        audit.Property(x => x.Action).HasMaxLength(80);
        audit.Property(x => x.TargetType).HasMaxLength(40);
        audit.Property(x => x.Reason).HasMaxLength(1000);
        audit.HasIndex(x => x.At);
        audit.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);

        var corrections = model.Entity<AttendanceCorrection>();
        corrections.ToTable("attendance_corrections", table => table.HasCheckConstraint("ck_correction_two_people",
            """ "Status" NOT IN ('Approved', 'Rejected') OR "DecidedBy" <> "CreatedBy" """));
        corrections.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        corrections.Property(x => x.NewAttendance).HasConversion<string>().HasMaxLength(16);
        corrections.Property(x => x.OldSessions).HasPrecision(12, 2);
        corrections.Property(x => x.NewSessions).HasPrecision(12, 2);
        corrections.Property(x => x.Reason).HasMaxLength(500);
        corrections.Property(x => x.DecisionReason).HasMaxLength(500);
        corrections.HasIndex(x => x.RegistrationId, "ux_corrections_pending").IsUnique()
            .HasFilter(""" "Status" = 'Pending' """);
        corrections.HasIndex(x => new { x.RegistrationId, x.Status, x.DecidedAt });
        corrections.HasOne<LaborRegistration>().WithMany().HasForeignKey(x => x.RegistrationId).OnDelete(DeleteBehavior.Restrict);
        corrections.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);

        ConfigureClassRequests(model);
        ConfigureAi(model);
    }

    private static void ConfigureClassRequests(ModelBuilder model)
    {
        var requests = model.Entity<ClassRegistrationRequest>();
        requests.ToTable("class_registration_requests", table =>
        {
            table.HasCheckConstraint("ck_class_requests_status",
                """ "Status" IN ('Draft','Pending','NeedsRevision','Rejected','ActivityCreated') """);
            table.HasCheckConstraint("ck_class_requests_session", """ "PreferredSession" IN ('Morning','Afternoon') """);
            table.HasCheckConstraint("ck_class_requests_work",
                """ "PreferredWork" IS NULL OR "PreferredWork" IN ('CampusCleaning','EventSupport') """);
            table.HasCheckConstraint("ck_class_requests_activity",""" ("Status" = 'ActivityCreated') = ("ActivityId" IS NOT NULL) """);
            table.HasCheckConstraint("ck_class_requests_supplement", """
                ("Supplement" IS NULL OR "Supplement" IN ('None','SameClass','SameFaculty','WholeSchool','ClassPriorityThenSchool'))
                AND (("Status" = 'ActivityCreated') = ("Supplement" IS NOT NULL))
                """);
            table.HasCheckConstraint("ck_class_requests_reason",
                """ "Status" NOT IN ('NeedsRevision','Rejected') OR btrim(coalesce("DecisionReason", '')) <> '' """);
        });
        requests.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        requests.Property(x => x.PreferredSession).HasConversion<string>().HasMaxLength(12);
        requests.Property(x => x.PreferredWork).HasConversion<string>().HasMaxLength(30);
        requests.Property(x => x.Supplement).HasConversion<string>().HasMaxLength(30);
        requests.Property(x => x.ClassName).HasMaxLength(100);
        requests.Property(x => x.Faculty).HasMaxLength(120);
        requests.Property(x => x.Title).HasMaxLength(200);
        requests.Property(x => x.AvailabilityNote).HasMaxLength(500);
        requests.Property(x => x.Note).HasMaxLength(1000);
        requests.Property(x => x.DecisionReason).HasMaxLength(1000);
        // One activity per request, even if two organizers approve at the same moment.
        requests.HasIndex(x => x.ActivityId).IsUnique().HasFilter(""" "ActivityId" IS NOT NULL """)
            .HasDatabaseName("ux_class_requests_activity");
        requests.HasIndex(x => new { x.RepresentativeStudentId, x.UpdatedAt }).HasDatabaseName("ix_class_requests_representative");
        requests.HasIndex(x => new { x.Status, x.SubmittedAt }).HasDatabaseName("ix_class_requests_status");
        requests.HasOne<Student>().WithMany().HasForeignKey(x => x.RepresentativeStudentId).OnDelete(DeleteBehavior.Restrict);
        requests.HasOne<LaborActivity>().WithMany().HasForeignKey(x => x.ActivityId).OnDelete(DeleteBehavior.Restrict);

        var members = model.Entity<ClassRequestMember>();
        members.ToTable("class_request_members");
        members.HasKey(x => new { x.RequestId, x.StudentId });
        members.Property(x => x.EnrollmentCode).HasMaxLength(40);
        members.HasOne<ClassRegistrationRequest>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Cascade);
        members.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);

        var events = model.Entity<ClassRequestEvent>();
        events.ToTable("class_request_events");
        events.Property(x => x.Action).HasConversion<string>().HasMaxLength(20);
        events.Property(x => x.Reason).HasMaxLength(1000);
        events.HasIndex(x => new { x.RequestId, x.At }).HasDatabaseName("ix_class_request_events_request");
        events.HasOne<ClassRegistrationRequest>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Cascade);
        events.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
