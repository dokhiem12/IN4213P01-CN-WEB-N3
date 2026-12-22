using System.Net;
using System.Net.Http.Headers;
using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Completion;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Application.Features.Reports;
using StudentLabor.Domain;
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

    private async Task<(StudentDto Student, string Username)>
        CreateStudentAsync(string faculty)
    {
        var suffix = Guid.NewGuid().ToString("N");
        var username = "report." + suffix;

        var student = await fixture.Database
            .Use<IdentityService, StudentDto>(
                service => service.CreateAsync(
                    new StudentInput(
                        "R" + suffix,
                        "Sinh vien REPORT TEST",
                        "REPORT-CLASS",
                        faculty,
                        username,
                        fixture.Database.Configuration["Demo:Password"],
                        Cohort: "REPORT-COHORT"
                    ),
                    default)
            );

        return (student, username);
    }
}