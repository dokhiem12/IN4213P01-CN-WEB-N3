using StudentLabor.Application.Features.Registrations;

namespace StudentLabor.Application.Features.Reports;

public sealed record LaborReportFilter(
    string? Faculty,
    string? ClassName,
    string? Cohort,
    int Year,
    int Page,
    bool ExportAll = false
);

public sealed record LaborReportSummary(
    int TotalStudents,
    int CompletedStudents,
    int IncompleteStudents,
    int NoPolicyStudents
);

public sealed record LaborReportGroup(
    string? Name,
    LaborReportSummary Summary
);

public sealed record LaborMonthlyRow(
    int Month,
    int ParticipatedCount
);

public sealed record LaborOutcomeSummary(
    int Completed,
    int Absent,
    int Cancelled,
    int Pending
)
{
    public int Finalized => Completed + Absent + Cancelled;

    public decimal? CompletionRate => Rate(Completed);
    public decimal? AbsenceRate => Rate(Absent);
    public decimal? CancellationRate => Rate(Cancelled);

    private decimal? Rate(int count) =>
        Finalized == 0
            ? null
            : Math.Round(count * 100m / Finalized, 2);
}

public sealed record StudentShortfall(
    Guid StudentId,
    string StudentCode,
    string FullName,
    string Faculty,
    string ClassName,
    string? Cohort,
    decimal TotalSessions,
    int RequiredSessions,
    decimal MissingSessions
);

public sealed record LaborReportOptions(
    IReadOnlyList<string> Faculties,
    IReadOnlyList<string> Classes,
    IReadOnlyList<string> Cohorts
);

public sealed record LaborReport(
    int Year,
    LaborReportSummary Summary,
    IReadOnlyList<LaborReportGroup> ByFaculty,
    IReadOnlyList<LaborReportGroup> ByClass,
    IReadOnlyList<LaborReportGroup> ByCohort,
    IReadOnlyList<LaborMonthlyRow> Monthly,
    LaborOutcomeSummary Outcomes,
    Page<StudentShortfall> Students,
    LaborReportOptions Options
);

public interface ILaborReportRepository
{
    Task<LaborReport> ReadAsync(
        LaborReportFilter filter,
        int? defaultRequiredSessions,
        DateTimeOffset fromInclusive,
        DateTimeOffset toExclusive,
        CancellationToken ct
    );
}

public sealed class LaborReportService(
    ILaborReportRepository repository,
    LaborProgressPolicy policy,
    TimeProvider clock
)
{
    public Task<LaborReport> GetAsync(
        string? faculty,
        string? className,
        string? cohort,
        int? year,
        int page,
        CancellationToken ct,
         bool exportAll = false
    )
    {
        var currentYear = clock.GetUtcNow()
            .ToOffset(VietnamTime.Offset).Year;

        var selectedYear = year ?? currentYear;

        if (selectedYear < 2000 || selectedYear > currentYear)
        {
            throw AppException.Invalid(new()
            {
                ["year"] = [$"Năm thống kê phải nằm trong khoảng 2000–{currentYear}."]
            });
        }

        Page<StudentShortfall>.Offset(page);

        var filter = new LaborReportFilter(
            Normalize(faculty, 120, "faculty"),
            Normalize(className, 100, "className"),
            Normalize(cohort, 40, "cohort"),
            selectedYear,
            page,
            exportAll
        );

        var from = VietnamTime.StartOfDay(
            new DateOnly(selectedYear, 1, 1)
        );

        var to = VietnamTime.StartOfDay(
            new DateOnly(selectedYear + 1, 1, 1)
        );

        return repository.ReadAsync(
            filter,
            policy.DemoRequiredSessions,
            from,
            to,
            ct
        );
    }

    private static string? Normalize(
        string? value,
        int maxLength,
        string field
    )
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var validation = new InputValidation();
        var result = validation.Required(value, maxLength, field);
        validation.Check();

        return result;
    }
}