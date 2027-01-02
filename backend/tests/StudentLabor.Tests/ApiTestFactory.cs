using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using StudentLabor.Application.Features.AI;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Infrastructure.Authentication;
using StudentLabor.Infrastructure.AI;
using Xunit;

namespace StudentLabor.Tests;

public sealed class ApiTestFactory : WebApplicationFactory<Program>
{
    private readonly PostgresTestDatabase database;
    private readonly bool useRealAi;

    public ApiTestFactory(PostgresTestDatabase database, bool useRealAi = false)
    {
        this.database = database;
        this.useRealAi = useRealAi;
        // Bearer-token API tests share clients across users; cookie-session tests opt in explicitly.
        ClientOptions.HandleCookies = false;
    }
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        var liveSettings = Environment.GetEnvironmentVariables().Cast<System.Collections.DictionaryEntry>()
            .Where(entry => entry.Key is string key && (key.StartsWith("OpenAI__", StringComparison.OrdinalIgnoreCase) || key.StartsWith("AiPolicy__", StringComparison.OrdinalIgnoreCase)))
            .ToDictionary(entry => ((string)entry.Key).Replace("__", ":"), entry => entry.Value?.ToString());
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddConfiguration(database.Configuration);
            if (useRealAi) config.AddInMemoryCollection(liveSettings);
        });
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureServices(services =>
        {
            services.AddSingleton<TimeProvider>(database.Clock);
            services.AddSingleton(database.Clock);
            if (!useRealAi) services.AddSingleton<IAiProvider>(database.Ai);
            services.AddSingleton(sp =>
            {
                var ai = sp.GetRequiredService<IOptions<OpenAiOptions>>().Value;
                var policy = sp.GetRequiredService<IConfiguration>().GetSection("AiPolicy").Get<AiPolicyOptions>() ?? new();
                policy.Validate();
                return new AiSettings(ai.IsConfigured, ai.EmbeddingModel, ai.EmbeddingDimensions,
                    policy.TopK, policy.MaxCosineDistance, policy.PendingMinutes, policy.RequestTimeoutSeconds,
                    policy.MaxToolRounds, policy.MaxInputCharacters, policy.MaxContextTokens, ai.MaxOutputTokens, policy.ReservedContextTokens);
            });
            // Business time is controlled. Real JWT issuance/validation keep system time.
            services.AddScoped<ITokenIssuer>(sp => new TokenIssuer(sp.GetRequiredService<IOptions<JwtOptions>>(), TimeProvider.System));
            services.AddScoped<ISessionRenewer>(sp => new TokenIssuer(sp.GetRequiredService<IOptions<JwtOptions>>(), TimeProvider.System));
            // The top-level API captures the key before factory configuration is applied.
            // Keep real signature/lifetime checks, using the isolated fixture's signing key.
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
                options.TokenValidationParameters.IssuerSigningKey = new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(database.Configuration["Jwt:SigningKey"]!)));
            services.AddControllers().AddApplicationPart(typeof(TestClockController).Assembly);
            services.PostConfigure<Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions>(options =>
                options.AddDefaultPolicy(policy => policy.WithOrigins("http://localhost:3100")
                    .AllowAnyHeader().AllowAnyMethod().AllowCredentials()
                    .WithExposedHeaders("Retry-After", "X-CSRF-Token", "X-Renewed-Token")));
        });
    }
}

// Registered only by ApiTestFactory. This controller is never part of the production API.
[ApiController, Authorize(Roles = "Admin"), Route("api/__tests/clock")]
public sealed class TestClockController(ControlledClock clock) : ControllerBase
{
    [HttpPost]
    public IActionResult Advance(TestClockInput input)
    {
        if (input.Now < clock.GetUtcNow()) return BadRequest();
        clock.Now = input.Now;
        return Ok(new { now = clock.GetUtcNow() });
    }
}
public sealed record TestClockInput(DateTimeOffset Now);

public sealed class ApiTestFixture : IAsyncLifetime
{
    public PostgresTestDatabase Database { get; } = new();
    public ApiTestFactory Factory { get; private set; } = null!;
    public HttpClient Client { get; private set; } = null!;
    private readonly Dictionary<string, LoginDto> sessions = [];

    public async Task<LoginDto> LoginAsync(string username = "admin")
    {
        if (sessions.TryGetValue(username, out var cached)) return cached;
        using var response = await Client.PostAsJsonAsync("/api/auth/login", new
        {
            username, password = Database.Configuration["Demo:Password"]
        });
        response.EnsureSuccessStatusCode();
        var login = await response.Content.ReadFromJsonAsync<LoginDto>(new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        }) ?? throw new InvalidOperationException("Missing test login response.");
        sessions.Add(username, login);
        return login;
    }

    public async Task InitializeAsync()
    {
        await Database.InitializeAsync();
        Factory = new(Database);
        Client = Factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
    }
    public async Task DisposeAsync()
    {
        Client.Dispose();
        await Factory.DisposeAsync();
        await Database.DisposeAsync();
    }
}
