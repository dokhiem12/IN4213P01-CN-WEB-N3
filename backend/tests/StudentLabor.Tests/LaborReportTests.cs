using System.Net;
using System.Net.Http.Headers;
using Microsoft.EntityFrameworkCore;
using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Completion;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Application.Features.Reports;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

public sealed class LaborReportTests
{
    [Fact]
    public void RatesExcludePendingRegistrations()
    {
        var report = new LaborOutcomeSummary(
            Completed: 7,
            Absent: 2,
            Cancelled: 1,
            Pending: 5
        );

        Assert.Equal(10, report.Finalized);
        Assert.Equal(70m, report.CompletionRate);
        Assert.Equal(20m, report.AbsenceRate);
        Assert.Equal(10m, report.CancellationRate);
    }

    [Fact]
    public void EmptyReportHasNoRates()
    {
        var report = new LaborOutcomeSummary(0, 0, 0, 0);

        Assert.Equal(0, report.Finalized);
        Assert.Null(report.CompletionRate);
        Assert.Null(report.AbsenceRate);
        Assert.Null(report.CancellationRate);
    }

    [Fact]
    public async Task FutureYearBeyondClockCurrentYearIsRejected()
    {
        var clock = new ControlledClock { Now = new DateTimeOffset(2027, 1, 2, 2, 0, 0, TimeSpan.Zero) };
        var repo = new StubLaborReportRepository();
        var service = new LaborReportService(repo, new LaborProgressPolicy(18), clock);

        var futureError = await Assert.ThrowsAsync<AppException>(() =>
            service.GetAsync(null, null, null, 2099, 1, default));
        Assert.Equal("VALIDATION_ERROR", futureError.Code);
        Assert.Equal(400, futureError.Status);
        Assert.Contains("year", futureError.FieldErrors!.Keys);

        var nextYearError = await Assert.ThrowsAsync<AppException>(() =>
            service.GetAsync(null, null, null, 2028, 1, default));
        Assert.Equal("VALIDATION_ERROR", nextYearError.Code);

        var ok = await service.GetAsync(null, null, null, 2027, 1, default);
        Assert.Equal(2027, ok.Year);
    }

    private sealed class StubLaborReportRepository : ILaborReportRepository
    {
        public Task<LaborReport> ReadAsync(LaborReportFilter filter, int? defaultRequiredSessions,
            DateTimeOffset fromInclusive, DateTimeOffset toExclusive, CancellationToken ct) =>
            Task.FromResult(new LaborReport(
                filter.Year,
                new LaborReportSummary(0, 0, 0, 0),
                [], [], [], [],
                new LaborOutcomeSummary(0, 0, 0, 0),
                new Page<StudentShortfall>([], 1, false),
                new LaborReportOptions([], [], [])));
    }
}

[Trait("Category", "Postgres")]
public sealed class LaborReportPostgresTests(
    ApiTestFixture fixture
) : IClassFixture<ApiTestFixture>
{
    [Fact]
    public async Task CountsStudentProgressUsingSessionLedger()
    {
        var database = fixture.Database;

        // Use a unique faculty for this test.
        var faculty = "REPORT-" + Guid.NewGuid().ToString("N");

        var partial = await CreateStudentAsync(faculty);
        var completed = await CreateStudentAsync(faculty);
        var notParticipated = await CreateStudentAsync(faculty);

        // Create a new activity using the test fixture.
        var activity = await database.CreateActivity();

        var partialAccount =
            await fixture.LoginAsync(partial.Username);

        var completedAccount =
            await fixture.LoginAsync(completed.Username);

        var partialRegistration = await database
            .Use<RegistrationService, RegistrationDto>(
                service => service.RegisterAsync(
                    partialAccount.Account.Id,
                    activity.Id,
                    default)
            );

        var completedRegistration = await database
            .Use<RegistrationService, RegistrationDto>(
                service => service.RegisterAsync(
                    completedAccount.Account.Id,
                    activity.Id,
                    default)
            );

        await database.Use<ActivityService, ActivityDto>(
            service => service.TransitionAsync(
                activity.Id,
                ActivityStatus.Closed,
                default)
        );

        database.Clock.Now = activity.EndAt;

        foreach (var registration in new[]
        {
            partialRegistration,
            completedRegistration
        })
        {
            await database.Use<ParticipationService, AttendanceDto>(
                service => service.RecordVisitAsync(
                    database.AdminId,
                    activity.Id,
                    registration.Id,
                    new(
                        AttendanceVisitKind.CheckIn,
                        activity.StartAt),
                    default)
            );
        }

        // Record a partial result.
        await database.Use<ParticipationService, ResultDto>(
            service => service.ConfirmAsync(
                database.AdminId,
                activity.Id,
                partialRegistration.Id,
                default,
                new LaborResultInput(
                    0.5m,
                    "Partial recognition TEST"))
        );

        // Complete the other registration.
        await database.Use<ParticipationService, BulkConfirmDto>(
            service => service.ConfirmPresentAsync(
                database.AdminId,
                activity.Id,
                default)
        );

        var required = int.Parse(
            database.Configuration["Demo:RequiredSessions"]!
        );

        var activitySessions = activity.CreditSessions!.Value;

        // Reduce the required sessions for the completed student.
        await database.Use<CompletionService, LaborProgress>(
            service => service.SetReductionAsync(
                database.AdminId,
                completed.Student.Id,
                new ReductionInput(
                    activitySessions,
                    "Reduction evidence TEST"),
                default)
        );

        // Derive the report year from the activity created by this test.
        var localStart = activity.StartAt
            .ToOffset(VietnamTime.Offset);

        var report = await database
            .Use<LaborReportService, LaborReport>(
                service => service.GetAsync(
                    faculty,
                    null,
                    null,
                    localStart.Year,
                    1,
                    default)
            );

        Assert.Equal(3, report.Summary.TotalStudents);
        Assert.Equal(1, report.Summary.CompletedStudents);
        Assert.Equal(2, report.Summary.IncompleteStudents);
        Assert.Equal(0, report.Summary.NoPolicyStudents);

        Assert.Equal(12, report.Monthly.Count);

        Assert.Equal(
            2,
            report.Monthly.Sum(x => x.ParticipatedCount)
        );

        Assert.Equal(
            2,
            Assert.Single(
                report.Monthly,
                x => x.Month == localStart.Month
            ).ParticipatedCount
        );

        Assert.Equal(2, report.Outcomes.Completed);
        Assert.Equal(2, report.Students.Items.Count);

        Assert.DoesNotContain(
            report.Students.Items,
            x => x.StudentId == completed.Student.Id
        );

        var partialRow = Assert.Single(
            report.Students.Items,
            x => x.StudentId == partial.Student.Id
        );

        Assert.Equal(0.5m, partialRow.TotalSessions);
        Assert.Equal(required, partialRow.RequiredSessions);
        Assert.Equal(required - 0.5m, partialRow.MissingSessions);

        var zeroRow = Assert.Single(
            report.Students.Items,
            x => x.StudentId == notParticipated.Student.Id
        );

        Assert.Equal(0m, zeroRow.TotalSessions);
        Assert.Equal((decimal)required, zeroRow.MissingSessions);
    }

    [Fact]
    public async Task UnknownFacultyReturnsEmptyReport()
    {
        var unknownFaculty =
            "UNKNOWN-" + Guid.NewGuid().ToString("N");

        var report = await fixture.Database
            .Use<LaborReportService, LaborReport>(
                service => service.GetAsync(
                    unknownFaculty,
                    null,
                    null,
                    null,
                    1,
                    default)
            );

        Assert.Equal(0, report.Summary.TotalStudents);
        Assert.Empty(report.Students.Items);
        Assert.Equal(0, report.Outcomes.Finalized);
    }

    [Fact]
    public async Task StudentCannotAccessAdminReport()
    {
        var student = await CreateStudentAsync(
            "AUTH-" + Guid.NewGuid().ToString("N")
        );

        var token = (
            await fixture.LoginAsync(student.Username)
        ).AccessToken;

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "/api/admin/reports/labor"
        );

        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        using var response =
            await fixture.Client.SendAsync(request);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode
        );
    }

        [Fact]
    public async Task PaginationAndExportRespectFiltersAndSorting()
    {
        var database = fixture.Database;
        var faculty = "PAGE-" + Guid.NewGuid().ToString("N");
        const string className = "REPORT-CLASS";
        const string cohort = "REPORT-COHORT";

        // Create 23 students matching all filters.
        var students = new List<StudentDto>();

        for (var i = 0; i < 23; i++)
        {
            var created = await CreateStudentAsync(
                faculty, className, cohort);

            students.Add(created.Student);
        }

        // Create students outside each filter.
        await CreateStudentAsync(
            faculty + "-OTHER", className, cohort);

        await CreateStudentAsync(
            faculty, "OTHER-CLASS", cohort);

        await CreateStudentAsync(
            faculty, className, "OTHER-COHORT");

        // Reduce one student's required sessions.
        // That student must appear last when sorting.
        var reduced = students
            .OrderBy(x => x.StudentCode, StringComparer.Ordinal)
            .First();

        await database.Use<CompletionService, LaborProgress>(
            service => service.SetReductionAsync(
                database.AdminId,
                reduced.Id,
                new ReductionInput(
                    1,
                    "Pagination sorting TEST"),
                default)
        );

        var expectedIds = students
            .OrderBy(x => x.Id == reduced.Id ? 1 : 0)
            .ThenBy(x => x.StudentCode, StringComparer.Ordinal)
            .Select(x => x.Id)
            .ToArray();

        Task<LaborReport> GetReport(
            int page, bool exportAll = false)
        {
            return database.Use<LaborReportService, LaborReport>(
                service => service.GetAsync(
                    faculty,
                    className,
                    cohort,
                    null,
                    page,
                    default,
                    exportAll)
            );
        }

        // Page 1: 20 students.
        var firstPage = await GetReport(1);

        Assert.Equal(23, firstPage.Summary.TotalStudents);
        Assert.Equal(23, firstPage.Summary.IncompleteStudents);
        Assert.Equal(20, firstPage.Students.Items.Count);
        Assert.Equal(1, firstPage.Students.PageNumber);
        Assert.True(firstPage.Students.HasMore);

        Assert.Equal(
            expectedIds.Take(20).ToArray(),
            firstPage.Students.Items
                .Select(x => x.StudentId).ToArray()
        );

        // Page 2: remaining 3 students.
        var secondPage = await GetReport(2);

        Assert.Equal(23, secondPage.Summary.TotalStudents);
        Assert.Equal(3, secondPage.Students.Items.Count);
        Assert.Equal(2, secondPage.Students.PageNumber);
        Assert.False(secondPage.Students.HasMore);

        Assert.Equal(
            expectedIds.Skip(20).ToArray(),
            secondPage.Students.Items
                .Select(x => x.StudentId).ToArray()
        );

        // Page 3: empty.
        var thirdPage = await GetReport(3);

        Assert.Empty(thirdPage.Students.Items);
        Assert.False(thirdPage.Students.HasMore);

        // Export ignores pagination but respects filters.
        var exported = await GetReport(2, exportAll: true);

        Assert.Equal(23, exported.Summary.TotalStudents);
        Assert.Equal(23, exported.Students.Items.Count);
        Assert.False(exported.Students.HasMore);

        Assert.Equal(
            expectedIds,
            exported.Students.Items
                .Select(x => x.StudentId).ToArray()
        );

        Assert.All(exported.Students.Items, row =>
        {
            Assert.Equal(faculty, row.Faculty);
            Assert.Equal(className, row.ClassName);
            Assert.Equal(cohort, row.Cohort);
        });

        Assert.Equal(
            reduced.Id,
            exported.Students.Items.Last().StudentId
        );

        Assert.Equal(
            1m,
            exported.Students.Items.Last().MissingSessions
        );

        Assert.Equal(
            23,
            Assert.Single(exported.ByFaculty)
                .Summary.TotalStudents
        );

        Assert.Equal(
            23,
            Assert.Single(exported.ByClass)
                .Summary.TotalStudents
        );

        Assert.Equal(
            23,
            Assert.Single(exported.ByCohort)
                .Summary.TotalStudents
        );
    }

    private async Task<(StudentDto Student, string Username)>
        CreateStudentAsync(
            string faculty,
            string className = "REPORT-CLASS",
            string cohort = "REPORT-COHORT")
    {
        await EnsureCatalogClassAsync(faculty, className);
        var suffix = Guid.NewGuid().ToString("N");
        var username = "report." + suffix;

        var student = await fixture.Database
            .Use<IdentityService, StudentDto>(
                service => service.CreateAsync(
                    new StudentInput(
                        "R" + suffix,
                        "Sinh vien REPORT TEST",
                        className,
                        faculty,
                        username,
                        fixture.Database.Configuration["Demo:Password"],
                        Cohort: cohort
                    ),
                    default)
            );

        return (student, username);
    }

    // Student profiles only accept faculties and classes that exist in the academic catalog.
    private Task EnsureCatalogClassAsync(string facultyName, string className) =>
        fixture.Database.Use<LaborDbContext, int>(async db =>
        {
            var now = fixture.Database.Clock.GetUtcNow();
            var faculty = await db.Faculties.SingleOrDefaultAsync(x => x.Name == facultyName);
            if (faculty is null)
            {
                faculty = new AcademicFaculty { Name = facultyName, IsActive = true, CreatedAt = now };
                db.Faculties.Add(faculty);
                await db.SaveChangesAsync();
            }
            if (await db.AcademicClasses.AnyAsync(x => x.FacultyId == faculty.Id && x.Name == className))
                return 0;
            db.AcademicClasses.Add(new AcademicClass
            {
                FacultyId = faculty.Id,
                Name = className,
                IsActive = true,
                CreatedAt = now
            });
            return await db.SaveChangesAsync();
        });
}