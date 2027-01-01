using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.Audit;
using StudentLabor.Application.Features.Notices;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class NoticePostgresTests(ApiTestFixture fixture) : IClassFixture<ApiTestFixture>
{
    private PostgresTestDatabase Database => fixture.Database;
    private DateOnly Today => DateOnly.FromDateTime(Database.Clock.Now.ToOffset(VietnamTime.Offset).DateTime);

    [Fact]
    public async Task NoticeIsShownUntilTheEndOfItsLastDayInVietnam()
    {
        var lastDay = Today.AddDays(3);
        var notice = await CreateAsync(lastDay);

        Database.Clock.Now = VietnamTime.StartOfDay(lastDay.AddDays(1)).AddMinutes(-1);
        Assert.Contains(await VisibleAsync(), x => x.Id == notice.Id);
        Assert.False((await ManagedAsync(notice.Id))!.IsExpired);

        Database.Clock.Now = Database.Clock.Now.AddMinutes(1);
        Assert.DoesNotContain(await VisibleAsync(), x => x.Id == notice.Id);
        Assert.True((await ManagedAsync(notice.Id))!.IsExpired);

        // An expired notice keeps its text and can be shown again with a new date.
        await UpdateAsync(notice.Id, Input(Today));
        Assert.Contains(await VisibleAsync(), x => x.Id == notice.Id);
    }

    [Fact]
    public async Task PinnedNoticesComeFirstThenTheNewest()
    {
        var pinned = await CreateAsync(Today.AddDays(5), pinned: true);
        Database.Clock.Now = Database.Clock.Now.AddMinutes(1);
        var older = await CreateAsync(Today.AddDays(5));
        Database.Clock.Now = Database.Clock.Now.AddMinutes(1);
        var newer = await CreateAsync(Today.AddDays(1));

        Guid[] mine = [pinned.Id, older.Id, newer.Id];
        Assert.Equal([pinned.Id, newer.Id, older.Id], (await VisibleAsync()).Select(x => x.Id).Where(mine.Contains));
        await UpdateAsync(pinned.Id, Input(Today.AddDays(5)));
        Assert.Equal([newer.Id, older.Id, pinned.Id], (await VisibleAsync()).Select(x => x.Id).Where(mine.Contains));
    }

    [Fact]
    public async Task InputIsValidatedAndRemovedNoticesCannotBeChanged()
    {
        foreach (var (input, field) in new (NoticeInput, string)[]
        {
            (Input(Today) with { Title = "  " }, "title"), (Input(Today) with { Title = new('x', 151) }, "title"),
            (Input(Today) with { Content = null }, "content"), (Input(Today) with { Content = new('x', 1001) }, "content"),
            (Input(null), "expiresOn"), (Input(Today.AddDays(-1)), "expiresOn"), (Input(Today.AddDays(366)), "expiresOn"),
        })
        {
            var error = await Assert.ThrowsAsync<AppException>(() => CreateAsync(input));
            Assert.Equal([field], error.FieldErrors!.Keys);
        }

        var notice = await CreateAsync(Today.AddDays(365));
        await Database.Use<NoticeService, bool>(async x => { await x.RemoveAsync(notice.Id, default); return true; });
        Assert.DoesNotContain(await VisibleAsync(), x => x.Id == notice.Id);
        Assert.Null(await ManagedAsync(notice.Id));
        Assert.Equal("NOTICE_NOT_FOUND", (await Assert.ThrowsAsync<AppException>(() => UpdateAsync(notice.Id, Input(Today)))).Code);
    }

    [Fact]
    public async Task GuestsReadWithoutAuthorWhileOnlyAdminsWriteAndEachChangeIsAudited()
    {
        var student = await Database.CreateStudent();
        var username = await Database.Use<LaborDbContext, string>(db =>
            db.Users.Where(x => x.Id == student.UserId).Select(x => x.Username).SingleAsync());
        var login = await fixture.Client.PostAsJsonAsync("/api/auth/login", new { username, password = "Generated-test-password" });
        var studentToken = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
        var adminToken = (await fixture.LoginAsync()).AccessToken;
        var title = "Thông báo DEMO " + Guid.NewGuid().ToString("N");
        var body = new { title, content = "TEST DEMO", expiresOn = Today.ToString("yyyy-MM-dd"), isPinned = true };
        const string admin = "/api/admin/notices";

        var created = await SendAsync(HttpMethod.Post, admin, adminToken, body);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var path = $"{admin}/{(await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid()}";
        foreach (var (method, route) in new[] { (HttpMethod.Get, admin), (HttpMethod.Post, admin), (HttpMethod.Put, path), (HttpMethod.Delete, path) })
        {
            var content = method == HttpMethod.Get ? null : body;
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(method, route, studentToken, content)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(method, route, "invalid", content)).StatusCode);
        }

        // The shared client keeps no cookies, so this request is anonymous.
        var response = await fixture.Client.GetAsync("/api/notices");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var item = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items").EnumerateArray()
            .Single(x => x.GetProperty("title").GetString() == title);
        Assert.Equal(["content", "expiresOn", "id", "isPinned", "publishedAt", "title"],
            item.EnumerateObject().Select(x => x.Name).Order(StringComparer.Ordinal));

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Post, admin, adminToken, new { })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Put, path, adminToken, body)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(HttpMethod.Delete, path, adminToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Delete, path, adminToken)).StatusCode);

        var log = await Database.Use<AuditService, Page<AuditRow>>(x =>
            x.ListAsync(new AuditFilter { Category = "Thông báo chung" }, default));
        // The test clock stands still, so the entries share one timestamp and only their content is compared.
        Assert.Equal(new[] { "Gỡ thông báo chung", "Sửa thông báo chung", "Đăng thông báo chung" }.Order(),
            log.Items.Where(x => x.Target == title).Select(x => x.Action).Order());
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string token, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await fixture.Client.SendAsync(request);
    }

    private static NoticeInput Input(DateOnly? expiresOn, bool pinned = false) =>
        new("Thông báo DEMO", "Nội dung TEST DEMO", expiresOn, pinned);

    private Task<AdminNoticeDto> CreateAsync(DateOnly expiresOn, bool pinned = false) => CreateAsync(Input(expiresOn, pinned));

    private Task<AdminNoticeDto> CreateAsync(NoticeInput input) =>
        Database.Use<NoticeService, AdminNoticeDto>(x => x.CreateAsync(Database.AdminId, input, default));

    private Task<AdminNoticeDto> UpdateAsync(Guid id, NoticeInput input) =>
        Database.Use<NoticeService, AdminNoticeDto>(x => x.UpdateAsync(id, input, default));

    private async Task<IReadOnlyList<NoticeDto>> VisibleAsync() =>
        (await Database.Use<NoticeService, Page<NoticeDto>>(x => x.ListVisibleAsync(1, default))).Items;

    private async Task<AdminNoticeDto?> ManagedAsync(Guid id) =>
        (await Database.Use<NoticeService, Page<AdminNoticeDto>>(x => x.ListAllAsync(1, default))).Items.SingleOrDefault(x => x.Id == id);
}
