using Microsoft.EntityFrameworkCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.Notices;
using StudentLabor.Domain;

namespace StudentLabor.Infrastructure.Persistence;

public sealed class NoticeRepository(LaborDbContext db) : INoticeRepository
{
    public async Task<Page<NoticeDto>> ListVisibleAsync(DateOnly today, int page, CancellationToken ct)
    {
        var rows = await db.Notices.AsNoTracking().Where(x => x.RemovedAt == null && x.ExpiresOn >= today)
            .OrderByDescending(x => x.IsPinned).ThenByDescending(x => x.CreatedAt).ThenBy(x => x.Id)
            .Skip(Page<NoticeDto>.Offset(page)).Take(Page<NoticeDto>.Size + 1)
            .Select(x => new NoticeDto(x.Id, x.Title, x.Content, x.IsPinned, x.CreatedAt, x.ExpiresOn)).ToListAsync(ct);
        return Page<NoticeDto>.From(rows, page);
    }

    public async Task<Page<AdminNoticeDto>> ListAllAsync(DateOnly today, int page, CancellationToken ct)
    {
        var rows = await Rows(db.Notices, today)
            .Skip(Page<AdminNoticeDto>.Offset(page)).Take(Page<AdminNoticeDto>.Size + 1).ToListAsync(ct);
        return Page<AdminNoticeDto>.From(rows, page);
    }

    public Task<GeneralNotice?> FindAsync(Guid id, CancellationToken ct) =>
        db.Notices.SingleOrDefaultAsync(x => x.Id == id && x.RemovedAt == null, ct);

    public Task<AdminNoticeDto> GetAsync(Guid id, DateOnly today, CancellationToken ct) =>
        Rows(db.Notices.Where(x => x.Id == id), today).SingleAsync(ct);

    public async Task AddAsync(GeneralNotice notice, CancellationToken ct)
    {
        db.Notices.Add(notice);
        await db.SaveChangesAsync(ct);
    }

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    /// <summary>Notices still on display come first, in the order readers see them.</summary>
    private IQueryable<AdminNoticeDto> Rows(IQueryable<GeneralNotice> notices, DateOnly today) =>
        from notice in notices.AsNoTracking()
        join author in db.Users on notice.CreatedBy equals author.Id
        where notice.RemovedAt == null
        orderby notice.ExpiresOn >= today descending, notice.ExpiresOn >= today && notice.IsPinned descending,
            notice.CreatedAt descending, notice.Id
        select new AdminNoticeDto(notice.Id, notice.Title, notice.Content, notice.IsPinned, notice.CreatedAt,
            notice.ExpiresOn, notice.ExpiresOn < today, author.Username);
}
