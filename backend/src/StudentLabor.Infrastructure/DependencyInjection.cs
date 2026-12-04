using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.AI;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Application.Features.Recommendations;
using StudentLabor.Infrastructure.AI;
using StudentLabor.Infrastructure.Authentication;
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
        services.AddScoped<ITokenIssuer, TokenIssuer>();
        services.AddScoped<ITransaction, PostgresTransaction>();
        services.AddScoped<IIdentityRepository, IdentityRepository>();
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
        services.AddScoped<ActivityService>();
        services.AddSingleton(sp =>
        {
            var requiredSessions = sp.GetRequiredService<IConfiguration>().GetValue<int?>("Demo:RequiredSessions");
            if (requiredSessions is <= 0)
                throw new InvalidOperationException("Demo:RequiredSessions must be a positive integer.");
            return new LaborProgressPolicy(requiredSessions);
        });
        services.AddScoped<RegistrationService>();
        services.AddScoped<ParticipationService>();
        services.AddScoped<AiActions>();
        services.AddScoped<AiToolDispatcher>();
        services.AddScoped<KnowledgeService>();
        services.AddScoped<ChatService>();
        return services;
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
