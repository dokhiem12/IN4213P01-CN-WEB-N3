using Microsoft.EntityFrameworkCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.Completion;
using StudentLabor.Domain;

namespace StudentLabor.Infrastructure.Persistence;

public sealed class CompletionRepository(LaborDbContext db) : ICompletionRepository
{
    public async Task<bool> LockStudentAsync(Guid studentId, CancellationToken ct) =>
        (await db.Students.FromSqlInterpolated($"""SELECT * FROM students WHERE "Id" = {studentId} FOR UPDATE""")
            .AsNoTracking().ToListAsync(ct)).Count > 0;

    public Task<LaborReduction?> FindReductionAsync(Guid studentId, CancellationToken ct) =>
        db.Reductions.SingleOrDefaultAsync(x => x.StudentId == studentId, ct);

    public Task AddReductionAsync(LaborReduction reduction, CancellationToken ct)
    {
        db.Reductions.Add(reduction);
        return Task.CompletedTask;
    }

    public Task RemoveReductionAsync(LaborReduction reduction, CancellationToken ct)
    {
        db.Reductions.Remove(reduction);
        return Task.CompletedTask;
    }

    public Task<CompletionCertificate?> FindCertificateAsync(Guid studentId, CancellationToken ct) =>
        db.Certificates.SingleOrDefaultAsync(x => x.StudentId == studentId && x.RevokedAt == null, ct);

    public Task<int> CountCertificatesAsync(Guid studentId, CancellationToken ct) =>
        db.Certificates.CountAsync(x => x.StudentId == studentId, ct);

    public Task<int> CountAwaitingAsync(int defaultRequired, CancellationToken ct) =>
        Rows(defaultRequired).CountAsync(x => x.certificate == null && x.total >= x.required, ct);

    public Task AddReductionDecisionAsync(LaborReductionDecision decision, CancellationToken ct)
    {
        db.ReductionDecisions.Add(decision);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<ReductionDecisionDto>> ReductionHistoryAsync(Guid studentId, CancellationToken ct) =>
        await db.ReductionDecisions.AsNoTracking().Where(x => x.StudentId == studentId)
            .OrderByDescending(x => x.DecidedAt).ThenByDescending(x => x.Id)
            .Select(x => new ReductionDecisionDto(x.Action, x.RequiredSessions, x.EvidenceReference, x.DecidedAt))
            .ToListAsync(ct);

    public async Task<CertificatePrintDto?> FindCertificateForPrintAsync(Guid certificateId, CancellationToken ct)
    {
        var row = await (from certificate in db.Certificates.AsNoTracking()
                         join student in db.Students on certificate.StudentId equals student.Id
                         where certificate.Id == certificateId
                         select new
                         {
                             certificate, student.StudentCode, student.FullName, student.ClassName, student.Faculty,
                             IsReduced = db.Reductions.Any(x => x.StudentId == student.Id),
                             student.Gender
                         }).SingleOrDefaultAsync(ct);
        return row is null ? null : new CertificatePrintDto(CertificateDto.From(row.certificate), row.StudentCode,
            row.FullName, row.ClassName, row.Faculty, row.IsReduced, row.Gender);
    }

    public Task<CompletionCertificate?> FindCertificateByIdAsync(Guid id, CancellationToken ct) =>
        db.Certificates.SingleOrDefaultAsync(x => x.Id == id, ct);

    public Task AddCertificateAsync(CompletionCertificate certificate, CancellationToken ct)
    {
        db.Certificates.Add(certificate);
        return Task.CompletedTask;
    }

    // Totals come from the session ledger, the same source as dashboards and the chatbot.
    public async Task<Page<CompletionRow>> ListAsync(CompletionFilter filter, int defaultRequired, int page,
        CancellationToken ct)
    {
        var rows = Rows(defaultRequired);
        rows = filter switch
        {
            CompletionFilter.AwaitingCertificate => rows.Where(x => x.certificate == null && x.total >= x.required),
            CompletionFilter.ReadyForPickup => rows.Where(x => x.certificate != null && x.certificate.CollectedAt == null),
            _ => rows.Where(x => x.certificate != null && x.certificate.CollectedAt != null)
        };
        var items = await rows.OrderBy(x => x.student.StudentCode).ThenBy(x => x.student.Id)
            .Skip(Page<CompletionRow>.Offset(page)).Take(Page<CompletionRow>.Size + 1)
            .Select(x => new
            {
                x.student.Id, x.student.StudentCode, x.student.FullName, x.student.ClassName, x.student.Faculty,
                x.total, x.required, IsReduced = x.reduction != null, x.certificate
            })
            .ToListAsync(ct);
        return Page<CompletionRow>.From(items.Select(x => new CompletionRow(x.Id, x.StudentCode, x.FullName, x.ClassName,
            x.Faculty, x.certificate?.TotalSessions ?? x.total, x.certificate?.RequiredSessions ?? x.required, x.IsReduced,
            x.certificate is null ? null : CertificateDto.From(x.certificate))).ToList(), page);
    }

    // Member-init shape (not a constructor) so EF can keep composing filters on it.
    private sealed class CompletionQueryRow
    {
        public required Student student { get; init; }
        public LaborReduction? reduction { get; init; }
        public CompletionCertificate? certificate { get; init; }
        public decimal total { get; init; }
        public int required { get; init; }
    }

    // Only the active certificate counts; revoked rows are audit history.
    private IQueryable<CompletionQueryRow> Rows(int defaultRequired) =>
        from student in db.Students
        join reduction in db.Reductions on student.Id equals reduction.StudentId into reductions
        from reduction in reductions.DefaultIfEmpty()
        join certificate in db.Certificates.Where(x => x.RevokedAt == null) on student.Id equals certificate.StudentId into certificates
        from certificate in certificates.DefaultIfEmpty()
        select new CompletionQueryRow
        {
            student = student,
            reduction = reduction,
            certificate = certificate,
            total = db.SessionCredits.Where(x => x.StudentId == student.Id).Sum(x => (decimal?)x.Sessions) ?? 0m,
            required = reduction == null ? defaultRequired : reduction.RequiredSessions
        };
}
