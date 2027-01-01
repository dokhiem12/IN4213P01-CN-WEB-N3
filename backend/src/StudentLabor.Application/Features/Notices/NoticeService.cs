using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Notices;

public sealed record NoticeInput(string? Title, string? Content, DateOnly? ExpiresOn, bool IsPinned = false);

/// <summary>What everyone can read, signed in or not. It deliberately leaves out who wrote the notice.</summary>
public sealed record NoticeDto(Guid Id, string Title, string Content, bool IsPinned, DateTimeOffset PublishedAt, DateOnly ExpiresOn);

public sealed record AdminNoticeDto(Guid Id, string Title, string Content, bool IsPinned, DateTimeOffset PublishedAt,
    DateOnly ExpiresOn, bool IsExpired, string CreatedByName);

public interface INoticeRepository
{
    Task<Page<NoticeDto>> ListVisibleAsync(DateOnly today, int page, CancellationToken ct);
    Task<Page<AdminNoticeDto>> ListAllAsync(DateOnly today, int page, CancellationToken ct);
    Task<GeneralNotice?> FindAsync(Guid id, CancellationToken ct);
    Task<AdminNoticeDto> GetAsync(Guid id, DateOnly today, CancellationToken ct);
    Task AddAsync(GeneralNotice notice, CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
}

public sealed class NoticeService(INoticeRepository repository, TimeProvider clock)
{
    private const int MaxDays = 365;

    private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(VietnamTime.Offset).DateTime);

    public Task<Page<NoticeDto>> ListVisibleAsync(int page, CancellationToken ct) => repository.ListVisibleAsync(Today, page, ct);

    public Task<Page<AdminNoticeDto>> ListAllAsync(int page, CancellationToken ct) => repository.ListAllAsync(Today, page, ct);

    public async Task<AdminNoticeDto> CreateAsync(Guid adminId, NoticeInput input, CancellationToken ct)
    {
        var (title, content, expiresOn) = Validate(input);
        var notice = new GeneralNotice
        {
            Title = title, Content = content, ExpiresOn = expiresOn, IsPinned = input.IsPinned,
            CreatedBy = adminId, CreatedAt = clock.GetUtcNow()
        };
        await repository.AddAsync(notice, ct);
        return await repository.GetAsync(notice.Id, Today, ct);
    }

    public async Task<AdminNoticeDto> UpdateAsync(Guid id, NoticeInput input, CancellationToken ct)
    {
        var (title, content, expiresOn) = Validate(input);
        var notice = await RequireAsync(id, ct);
        notice.Title = title;
        notice.Content = content;
        notice.ExpiresOn = expiresOn;
        notice.IsPinned = input.IsPinned;
        notice.UpdatedAt = clock.GetUtcNow();
        await repository.SaveAsync(ct);
        return await repository.GetAsync(id, Today, ct);
    }

    public async Task RemoveAsync(Guid id, CancellationToken ct)
    {
        var notice = await RequireAsync(id, ct);
        notice.RemovedAt = clock.GetUtcNow();
        await repository.SaveAsync(ct);
    }

    private async Task<GeneralNotice> RequireAsync(Guid id, CancellationToken ct) =>
        await repository.FindAsync(id, ct) ?? throw AppException.Missing("NOTICE_NOT_FOUND", "Không tìm thấy thông báo.");

    private (string Title, string Content, DateOnly ExpiresOn) Validate(NoticeInput input)
    {
        var validation = new InputValidation();
        var title = validation.Required(input.Title, 150, "title");
        var content = validation.Required(input.Content, 1000, "content");
        var today = Today;
        if (input.ExpiresOn is not { } expiresOn || expiresOn < today || expiresOn > today.AddDays(MaxDays))
            validation.Add("expiresOn", $"Chọn ngày hết hạn từ hôm nay đến {MaxDays} ngày tới.");
        validation.Check();
        return (title, content, input.ExpiresOn!.Value);
    }
}
