using System.Net;
using System.Net.Http.Headers;
using StudentLabor.Application.Features.Reports;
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
        var report = await fixture.Database
            .Use<LaborReportService, LaborReport>(
                service => service.GetAsync(
                    null, null, null, 2029, 1, default)
            );

        Assert.Equal(3, report.Summary.TotalStudents);
        Assert.Equal(1, report.Summary.CompletedStudents);
        Assert.Equal(2, report.Summary.IncompleteStudents);

        Assert.Equal(12, report.Monthly.Count);
        Assert.Equal(
            3,
            report.Monthly.Sum(x => x.ParticipatedCount)
        );

        Assert.Equal(2, report.Students.Items.Count);

        Assert.DoesNotContain(
            report.Students.Items,
            x => x.StudentCode == "DEMO003"
        );

        var student = Assert.Single(
            report.Students.Items,
            x => x.StudentCode == "DEMO001"
        );

        Assert.Equal(3m, student.TotalSessions);
        Assert.Equal(18, student.RequiredSessions);
        Assert.Equal(15m, student.MissingSessions);
    }

    [Fact]
    public async Task UnknownFacultyReturnsEmptyReport()
    {
        var report = await fixture.Database
            .Use<LaborReportService, LaborReport>(
                service => service.GetAsync(
                    "NON-EXISTENT", null, null,
                    2029, 1, default)
            );

        Assert.Equal(0, report.Summary.TotalStudents);
        Assert.Empty(report.Students.Items);
        Assert.Equal(0, report.Outcomes.Finalized);
    }

    [Fact]
    public async Task StudentCannotAccessAdminReport()
    {
        var token = (
            await fixture.LoginAsync("sinhvien1")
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
}