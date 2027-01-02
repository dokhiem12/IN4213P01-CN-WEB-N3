
using StudentLabor.Application.Features.Reports;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.AI;
using StudentLabor.Application.Features.Catalog;
using StudentLabor.Application.Features.Announcements;
using StudentLabor.Application.Features.Audit;
using StudentLabor.Application.Features.Corrections;
using StudentLabor.Application.Features.Reminders;
using StudentLabor.Application.Features.ClassRequests;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Application.Features.Completion;
using StudentLabor.Application.Features.Feedback;
using StudentLabor.Application.Features.Notices;
using StudentLabor.Application.Features.Notifications;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Application.Features.Recommendations;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.AI;
using StudentLabor.Infrastructure.Authentication;
using StudentLabor.Infrastructure.Excel;
using StudentLabor.Infrastructure.Email;
using StudentLabor.Infrastructure.Persistence;
namespace StudentLabor.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddDbContext<LaborDbContext>(options => options.UseNpgsql(config.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Configure ConnectionStrings:DefaultConnection."), pg => pg.UseVector()));
        services.Configure<JwtOptions>(config.GetSection("Jwt"));
        services.Configure<QrAttendanceOptions>(config.GetSection("QrAttendance"));
        services.Configure<PasswordRecoveryOptions>(config.GetSection("PasswordRecovery"));
        services.Configure<SmtpOptions>(config.GetSection("Smtp"));
        services.AddSingleton(sp =>
        {
            var domains = sp.GetRequiredService<IConfiguration>()
                .GetSection("PasswordRecovery:AllowedEmailDomains")
                .Get<string[]>() ?? [];
            return new PasswordRecoverySettings(domains
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim().TrimStart('@').ToLowerInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray());
        });
        services.Configure<OpenAiOptions>(config.GetSection("OpenAI"));
        var ai = config.GetSection("OpenAI").Get<OpenAiOptions>() ?? new();
        ai.EndpointUri();
        ai.EndpointFor("embedding");
        ai.EndpointFor("moderation");
        var policy = config.GetSection("AiPolicy").Get<AiPolicyOptions>() ?? new();
        policy.Validate();
        if (ai.EmbeddingDimensions is < 1 or > 3072 || ai.MaxOutputTokens is < 1 or > 4000 ||
            ai.MaxOutputTokens + policy.ReservedContextTokens + 1024 >= policy.MaxContextTokens)
            throw new InvalidOperationException("Invalid OpenAI embedding dimensions or output token limit.");
        services.AddSingleton(new AiSettings(
            ai.IsConfigured,
            ai.EmbeddingModel, ai.EmbeddingDimensions, policy.TopK, policy.MaxCosineDistance, policy.PendingMinutes,
            policy.RequestTimeoutSeconds, policy.MaxToolRounds, policy.MaxInputCharacters,
            policy.MaxContextTokens, ai.MaxOutputTokens, policy.ReservedContextTokens));
        services.AddSingleton<IPasswordAdapter, PasswordAdapter>();
        services.AddSingleton<ILoginAttemptGuard, LoginAttemptGuard>();
        services.AddSingleton<IQrTokenSigner, QrTokenSigner>();
        services.AddSingleton<IOtpSecretHasher, OtpSecretHasher>();
        services.AddScoped<IEmailSender, SmtpEmailSender>();
        services.AddScoped<ITokenIssuer, TokenIssuer>();
        services.AddScoped<ISessionRenewer, TokenIssuer>();
        services.AddScoped<ITransaction, PostgresTransaction>();
        services.AddScoped<IIdentityRepository, IdentityRepository>();
        services.AddScoped<IStudentImportRepository, StudentImportRepository>();
        services.AddSingleton<IStudentExcelCodec, ClosedXmlStudentExcelCodec>();
        services.AddSingleton(sp =>
        {
            var cfg = sp.GetRequiredService<IConfiguration>();
            return new StudentImportSettings(
                cfg["StudentImport:DefaultInitialPassword"],
                cfg["StudentImport:DefaultUsernameDomain"]);
        });
        services.AddScoped<StudentImportService>();
        services.AddScoped<IAcademicCatalogRepository, AcademicCatalogRepository>();
        services.AddScoped<AcademicCatalogService>();
        services.AddScoped<IActivityRepository, ActivityRepository>();
        services.AddScoped<IRecommendationRepository, RecommendationRepository>();
        services.AddScoped<RecommendationService>();
        services.AddScoped<IRegistrationRepository, RegistrationRepository>();
        services.AddScoped<ILaborResultsReader, RegistrationRepository>();
        services.AddScoped<IAiRepository, AiRepository>();
        services.AddScoped<IKnowledgeRepository, KnowledgeRepository>();
        services.AddHttpClient<GeminiModerationClient>()
            .RedactLoggedHeaders(["x-goog-api-key"])
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddHttpClient<CloudflareModerationClient>()
            .RedactLoggedHeaders(["Authorization"])
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<OpenAiAdapter>();
        services.AddSingleton<AiUsageWriter>();
        services.AddScoped<IAiUsageReader, AiUsageReader>();
        services.AddScoped<AiUsageReportService>();
        services.AddScoped<IAiProvider>(sp => sp.GetRequiredService<OpenAiAdapter>());
        services.AddScoped<IAiDiagnostics>(sp => sp.GetRequiredService<OpenAiAdapter>());
        services.AddScoped<IdentityService>();
        services.AddScoped<IPasswordResetRepository, PasswordResetRepository>();
        services.AddScoped<IEmailOtpRepository, EmailOtpRepository>();
        services.AddScoped<PasswordResetService>();
        services.AddScoped<EmailPasswordRecoveryService>();
        services.AddScoped<IFeedbackRepository, FeedbackRepository>();
        services.AddScoped<FeedbackService>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<NotificationService>();
        services.AddScoped<INoticeRepository, NoticeRepository>();
        services.AddScoped<NoticeService>();
        services.AddScoped<IAnnouncementRepository, AnnouncementRepository>();
        services.AddScoped<AnnouncementService>();
        services.AddSingleton(sp => new AnnouncementPolicy(
            Math.Clamp(sp.GetRequiredService<IConfiguration>().GetValue<int?>("Announcements:MaxPerActivity") ?? 3, 1, 20),
            Math.Clamp(sp.GetRequiredService<IConfiguration>().GetValue<int?>("Announcements:MinHoursBetween") ?? 6, 0, 168)));
        services.AddScoped<IAuditRepository, AuditRepository>();
        services.AddScoped<AuditService>();
        services.AddScoped<ICorrectionRepository, CorrectionRepository>();
        services.AddScoped<CorrectionService>();
        services.AddSingleton(sp => new CorrectionPolicy(
            Math.Clamp(sp.GetRequiredService<IConfiguration>().GetValue<int?>("Corrections:DeadlineDays") ?? 30, 1, 365)));
        services.AddScoped<IReminderRepository, ReminderRepository>();
        services.AddScoped<ReminderService>();
        services.AddSingleton(sp => new ReminderPolicy(
            Math.Clamp(sp.GetRequiredService<IConfiguration>().GetValue<int?>("Reminders:LeadHours") ?? 48, 1, 168)));
        services.AddSingleton(sp => ReadSchedulePolicy(sp.GetRequiredService<IConfiguration>()));
        services.AddScoped<ActivityService>();
        services.AddSingleton(sp =>
        {
            var requiredSessions = sp.GetRequiredService<IConfiguration>().GetValue<int?>("Demo:RequiredSessions");
            if (requiredSessions is <= 0)
                throw new InvalidOperationException("Demo:RequiredSessions must be a positive integer.");
            return new LaborProgressPolicy(requiredSessions);
        });
        services.AddScoped<ICompletionRepository, CompletionRepository>();
        services.AddScoped<CompletionService>();
        services.AddScoped<ILaborReportRepository, LaborReportRepository>();
        services.AddScoped<LaborReportService>();
        services.AddScoped<ClassRequestRepository>();
        services.AddScoped<IClassRequestRepository>(sp => sp.GetRequiredService<ClassRequestRepository>());
        services.AddScoped<IClassRequestActivityReader>(sp => sp.GetRequiredService<ClassRequestRepository>());
        services.AddSingleton(sp => ReadClassRequestPolicy(sp.GetRequiredService<IConfiguration>()));
        services.AddScoped<ClassRequestService>();
        services.AddScoped<RegistrationService>();
        services.AddScoped<ParticipationService>();
        services.AddScoped<QrAttendanceService>();
        services.AddScoped<AiActions>();
        services.AddScoped<AiToolDispatcher>();
        services.AddScoped<KnowledgeService>();
        services.AddScoped<ChatService>();
        return services;
    }

    // ClassRequests:SubmitLeadHours / ApproveLeadHours / PriorityHours are DEMO values awaiting group approval (72 / 48 / 12).
    private static ClassRequestPolicy ReadClassRequestPolicy(IConfiguration configuration)
    {
        var section = configuration.GetSection("ClassRequests");
        var submit = section.GetValue<int?>("SubmitLeadHours") ?? ClassRequestPolicy.Default.SubmitLeadHours;
        var approve = section.GetValue<int?>("ApproveLeadHours") ?? ClassRequestPolicy.Default.ApproveLeadHours;
        var priority = section.GetValue<int?>("PriorityHours") ?? ClassRequestPolicy.Default.PriorityHours;
        if (submit is < 0 or > 720 || approve is < 0 or > 720 || priority is < 0 or > 720)
            throw new InvalidOperationException("ClassRequests hours must be between 0 and 720.");
        return new ClassRequestPolicy(submit, approve, priority);
    }

    // LaborSchedule:ReservedDay = a DayOfWeek name, or "None" to disable; times use HH:mm (DEMO defaults: Saturday 13:00–17:00).
    private static LaborSchedulePolicy ReadSchedulePolicy(IConfiguration configuration)
    {
        var section = configuration.GetSection("LaborSchedule");
        var dayText = section["ReservedDay"];
        DayOfWeek? day = string.IsNullOrWhiteSpace(dayText) ? LaborCalendar.DefaultReservedDay
            : string.Equals(dayText, "None", StringComparison.OrdinalIgnoreCase) ? null
            : Enum.TryParse<DayOfWeek>(dayText, true, out var parsed) && Enum.IsDefined(parsed) ? parsed
            : throw new InvalidOperationException("LaborSchedule:ReservedDay must be a day name or None.");
        var from = ReadTime(section["ReservedFrom"], LaborCalendar.DefaultReservedFrom, "ReservedFrom");
        var to = ReadTime(section["ReservedTo"], LaborCalendar.DefaultReservedTo, "ReservedTo");
        if (from >= to) throw new InvalidOperationException("LaborSchedule:ReservedFrom must be earlier than ReservedTo.");
        return new LaborSchedulePolicy(day, from, to);

        static TimeOnly ReadTime(string? value, TimeOnly fallback, string name) =>
            string.IsNullOrWhiteSpace(value) ? fallback
            : TimeOnly.TryParseExact(value, "HH:mm", out var time) ? time
            : throw new InvalidOperationException($"LaborSchedule:{name} must use HH:mm.");
    }

    public static async Task InitializeAsync(IServiceProvider services, bool migrate, bool seed, CancellationToken ct)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LaborDbContext>();
        if (migrate)
        {
            await db.Database.MigrateAsync(ct);
            await DemoSeed.ConvertLegacySessionsAsync(scope.ServiceProvider, ct);
        }
        if (seed) await DemoSeed.RunAsync(scope.ServiceProvider, ct);
    }
}
