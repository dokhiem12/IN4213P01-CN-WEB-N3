using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Announcements;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class AnnouncementPostgresTests(ApiTestFixture fixture) : IClassFixture<ApiTestFixture>
{
    private PostgresTestDatabase Database => fixture.Database;

    [Fact]
    public async Task InvitationReachesOnlyStudentsWhoCouldRegisterNow()
    {
        var activity = await ActivityAsync(gender: GenderEligibility.MaleOnly);
        var invited = await StudentAsync();
        var selfCancelled = await StudentAsync();
        var registered = await StudentAsync();
        var removed = await StudentAsync();
        var locked = await StudentAsync();
        var busy = await StudentAsync();
        var female = await StudentAsync(StudentGender.Female);
        var unknownGender = await StudentAsync(null);
        var otherClass = await StudentAsync(className: "DEMO01");
        await RegisterAsync(registered, activity.Id);
        var cancelled = await RegisterAsync(selfCancelled, activity.Id);
        await Database.Use<RegistrationService, RegistrationDto>(x =>
            x.CancelAsync(selfCancelled.UserId, activity.Id, cancelled.Id, default));
        var dropped = await RegisterAsync(removed, activity.Id);
        await Database.Use<LaborDbContext, int>(db => db.Registrations.Where(x => x.Id == dropped.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.Status, RegistrationStatus.Cancelled)
                .SetProperty(x => x.CancelledAt, Database.Clock.Now)
                .SetProperty(x => x.RemovedBy, Database.AdminId).SetProperty(x => x.RemovalReason, "TEST DEMO")));
        await Database.Use<IdentityService, StudentDto>(x => x.LockAsync(locked.Id, new("Đã nghỉ học DEMO"), default));
        var overlapping = await ActivityAsync(activity.StartAt.AddHours(1));
        await RegisterAsync(busy, overlapping.Id);

        var input = new AnnouncementInput(AnnouncementKind.Invitation, "demo", "test", Note: "Mang găng tay DEMO");
        var preview = await Database.Use<AnnouncementService, AnnouncementPreview>(x => x.PreviewAsync(activity.Id, input, default));
        Assert.Contains("còn 9 chỗ", preview.Message);
        Assert.Contains("Mang găng tay DEMO", preview.Message);
        Assert.Equal(0, await ReceivedAsync(invited, activity.Id));

        var sent = await SendAsync(activity.Id, input);
        Assert.Equal(preview.RecipientCount, sent.RecipientCount);
        foreach (var student in new[] { invited, selfCancelled })
            Assert.Equal(1, await ReceivedAsync(student, activity.Id));
        foreach (var student in new[] { registered, removed, locked, busy, female, unknownGender, otherClass })
            Assert.Equal(0, await ReceivedAsync(student, activity.Id));

        // Whoever was invited can really register, and whoever was skipped is refused by the registration rules.
        await RegisterAsync(invited, activity.Id);
        foreach (var student in new[] { removed, busy, female, unknownGender })
            await Assert.ThrowsAsync<AppException>(() => RegisterAsync(student, activity.Id));
    }

    [Fact]
    public async Task MissingSessionFilterUsesTheLedgerAndTheReducedRequirement()
    {
        var activity = await ActivityAsync();
        var missing = await StudentAsync();
        var finished = await StudentAsync();
        var reduced = await StudentAsync();
        await CreditAsync(missing, 17.5m);
        await CreditAsync(finished, 18m);
        await CreditAsync(reduced, 12m);
        await Database.Use<LaborDbContext, int>(db =>
        {
            db.Reductions.Add(new LaborReduction
            {
                StudentId = reduced.Id, RequiredSessions = 12, EvidenceReference = "TEST DEMO",
                DecidedBy = Database.AdminId, DecidedAt = Database.Clock.Now
            });
            return db.SaveChangesAsync();
        });

        await SendAsync(activity.Id, new(AnnouncementKind.Invitation, OnlyMissingSessions: true));

        Assert.Equal(1, await ReceivedAsync(missing, activity.Id));
        Assert.Equal(0, await ReceivedAsync(finished, activity.Id));
        Assert.Equal(0, await ReceivedAsync(reduced, activity.Id));
    }

    [Fact]
    public async Task ClassPriorityWindowLimitsInvitationsToThatClass()
    {
        var activity = await ActivityAsync();
        await Database.Use<LaborDbContext, int>(db => db.Activities.Where(x => x.Id == activity.Id).ExecuteUpdateAsync(set =>
            set.SetProperty(x => x.PriorityClassName, "TEST").SetProperty(x => x.PriorityUntil, Database.Clock.Now.AddHours(1))));
        var inClass = await StudentAsync();
        var outside = await StudentAsync(className: "DEMO01");

        await SendAsync(activity.Id, new(AnnouncementKind.Invitation));
        Assert.Equal((1, 0), (await ReceivedAsync(inClass, activity.Id), await ReceivedAsync(outside, activity.Id)));
    }

    [Fact]
    public async Task ParticipantsAreNotifiedAfterRegistrationClosesButInvitationsAreRefused()
    {
        var activity = await ActivityAsync();
        var participant = await StudentAsync();
        var bystander = await StudentAsync();
        await RegisterAsync(participant, activity.Id);
        await Database.Use<ActivityService, ActivityDto>(x => x.TransitionAsync(activity.Id, ActivityStatus.Closed, default));

        var refused = await Assert.ThrowsAsync<AppException>(() => SendAsync(activity.Id, new(AnnouncementKind.Invitation)));
        Assert.Equal("REGISTRATION_CLOSED", refused.Code);
        var sent = await SendAsync(activity.Id, new(AnnouncementKind.Participants, Note: "Đổi chỗ tập trung DEMO"));
        Assert.Equal(1, sent.RecipientCount);
        Assert.Equal((1, 0), (await ReceivedAsync(participant, activity.Id), await ReceivedAsync(bystander, activity.Id)));

        Database.Clock.Now = activity.StartAt;
        var started = await Assert.ThrowsAsync<AppException>(() => SendAsync(activity.Id, new(AnnouncementKind.Participants)));
        Assert.Equal("ACTIVITY_STARTED", started.Code);
    }

    [Fact]
    public async Task LimitsHoldForSimultaneousRequestsAndAcrossTheDay()
    {
        var activity = await ActivityAsync(Database.Clock.Now.AddDays(5));
        var student = await StudentAsync();
        var input = new AnnouncementInput(AnnouncementKind.Invitation);

        var attempts = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
        {
            try { await SendAsync(activity.Id, input); return "SENT"; }
            catch (AppException error) { return error.Code; }
        })));
        Assert.Single(attempts, "SENT");
        Assert.Equal(3, attempts.Count(x => x == "ANNOUNCEMENT_TOO_SOON"));
        Assert.Equal(1, await ReceivedAsync(student, activity.Id));

        Database.Clock.Now = Database.Clock.Now.AddHours(6).AddMinutes(-1);
        Assert.Equal("ANNOUNCEMENT_TOO_SOON", (await Assert.ThrowsAsync<AppException>(() => SendAsync(activity.Id, input))).Code);
        Database.Clock.Now = Database.Clock.Now.AddMinutes(1);
        await SendAsync(activity.Id, input);
        Database.Clock.Now = Database.Clock.Now.AddHours(6);
        await SendAsync(activity.Id, input);
        Database.Clock.Now = Database.Clock.Now.AddHours(6);
        Assert.Equal("ANNOUNCEMENT_LIMIT", (await Assert.ThrowsAsync<AppException>(() => SendAsync(activity.Id, input))).Code);
        var overview = await Database.Use<AnnouncementService, AnnouncementOverview>(x => x.OverviewAsync(activity.Id, default));
        Assert.Equal((0, 3), (overview.Remaining, overview.Items.Count));
    }

    [Fact]
    public async Task OnlyAdminsCanSendAndOnlySuccessfulSendsAreAudited()
    {
        var activity = await ActivityAsync();
        var student = await StudentAsync();
        var username = await Database.Use<LaborDbContext, string>(db =>
            db.Users.Where(x => x.Id == student.UserId).Select(x => x.Username).SingleAsync());
        var login = await fixture.Client.PostAsJsonAsync("/api/auth/login", new { username, password = "Generated-test-password" });
        var studentToken = (await login.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("accessToken").GetString()!;
        var adminToken = (await fixture.LoginAsync()).AccessToken;
        var path = $"/api/admin/activities/{activity.Id}/announcements";

        foreach (var route in new[] { path, path + "/preview" })
            Assert.Equal(HttpStatusCode.Forbidden, await PostAsync(route, studentToken, new { kind = "Invitation" }));
        Assert.Equal(HttpStatusCode.BadRequest, await PostAsync(path, adminToken, new { }));
        Assert.Equal(HttpStatusCode.BadRequest, await PostAsync(path, adminToken, new { kind = "Invitation", note = new string('x', 301) }));
        Assert.Equal(HttpStatusCode.Conflict, await PostAsync(path, adminToken, new { kind = "Participants" }));
        Assert.Equal(HttpStatusCode.OK, await PostAsync(path + "/preview", adminToken, new { kind = "Invitation" }));
        Assert.Equal(0, await AuditsAsync(activity.Id));
        Assert.Equal(HttpStatusCode.OK, await PostAsync(path, adminToken, new { kind = "Invitation" }));
        Assert.Equal(HttpStatusCode.Conflict, await PostAsync(path, adminToken, new { kind = "Invitation" }));
        Assert.Equal(1, await AuditsAsync(activity.Id));
    }

    private async Task<HttpStatusCode> PostAsync(string path, string token, object body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (await fixture.Client.SendAsync(request)).StatusCode;
    }

    private Task<int> AuditsAsync(Guid activityId) => Database.Use<LaborDbContext, int>(db =>
        db.AuditLogs.CountAsync(x => x.TargetId == activityId && x.Action == "Gửi thông báo"));

    private Task<AnnouncementDto> SendAsync(Guid activityId, AnnouncementInput input) =>
        Database.Use<AnnouncementService, AnnouncementDto>(x => x.SendAsync(Database.AdminId, activityId, input, default));

    private Task<int> ReceivedAsync(TestStudent student, Guid activityId) => Database.Use<LaborDbContext, int>(db =>
        db.Notifications.CountAsync(x => x.UserId == student.UserId && x.ReferenceId == activityId &&
            x.Type == NotificationType.ActivityAnnouncement));

    private Task<RegistrationDto> RegisterAsync(TestStudent student, Guid activityId) =>
        Database.Use<RegistrationService, RegistrationDto>(x => x.RegisterAsync(student.UserId, activityId, default));

    private async Task<TestStudent> StudentAsync(StudentGender? gender = StudentGender.Male, string className = "TEST")
    {
        var student = await Database.CreateStudent();
        await Database.Use<LaborDbContext, int>(db => db.Students.Where(x => x.Id == student.Id).ExecuteUpdateAsync(set =>
            set.SetProperty(x => x.Gender, gender).SetProperty(x => x.ClassName, className)));
        return student;
    }

    private Task<int> CreditAsync(TestStudent student, decimal sessions) => Database.Use<LaborDbContext, int>(db =>
    {
        db.SessionCredits.Add(new SessionCreditEntry
        {
            StudentId = student.Id, Sessions = sessions, SourceKind = CreditSourceKind.Adjustment, SourceId = Guid.NewGuid(),
            RecordedBy = Database.AdminId, RecordedAt = Database.Clock.Now
        });
        return db.SaveChangesAsync();
    });

    private async Task<ActivityDto> ActivityAsync(DateTimeOffset? at = null, GenderEligibility gender = GenderEligibility.All)
    {
        var start = at ?? Database.Clock.Now.AddDays(3);
        while (at is null && LaborCalendar.OverlapsReservedTime(start, start.AddHours(3))) start = start.AddDays(1);
        var activity = await Database.Use<ActivityService, ActivityDto>(x => x.CreateAsync(Database.AdminId,
            new("Thông báo DEMO " + Guid.NewGuid().ToString("N"), "TEST DEMO", "Khu A DEMO", start, start.AddHours(2), 2, 10,
                GenderEligibility: gender), default));
        return await Database.Use<ActivityService, ActivityDto>(x => x.TransitionAsync(activity.Id, ActivityStatus.Open, default));
    }
}
