using StudentLabor.Application.Features.Completion;
using StudentLabor.Domain;
using Xunit;

namespace StudentLabor.Tests.Unit;

public sealed class CertificatePrintTests
{
    [Fact]
    public async Task PrintCertificateReturnsGenderWhenSetAndSnapshotsStandardTarget()
    {
        var scenario = new ApplicationScenario(demoRequiredSessions: 18);
        var adminId = Guid.NewGuid();
        scenario.Store.Student.Gender = StudentGender.Male;
        scenario.Store.Credits.Add(new SessionCreditEntry
        {
            StudentId = scenario.Store.Student.Id,
            Sessions = 19m,
            SourceKind = CreditSourceKind.ActivityResult,
            SourceId = Guid.NewGuid(),
            RecordedBy = adminId,
            RecordedAt = scenario.Clock.GetUtcNow()
        });

        var issued = await scenario.Completion.IssueCertificateAsync(adminId, scenario.Store.Student.Id, default);
        var printable = await scenario.Completion.GetCertificateForPrintAsync(issued.Id, default);

        Assert.Equal(StudentGender.Male, printable.Gender);
        Assert.Equal(19m, printable.Certificate.TotalSessions);
        Assert.Equal(18, printable.Certificate.RequiredSessions);
        Assert.False(printable.IsReduced);
        Assert.Null(printable.Certificate.RevokedAt);
    }

    [Fact]
    public async Task PrintCertificateLeavesGenderNullWhenUnsetAndSnapshotsReducedTargetAndRevocation()
    {
        var scenario = new ApplicationScenario(demoRequiredSessions: 18);
        var adminId = Guid.NewGuid();
        scenario.Store.Student.Gender = null;
        await scenario.Completion.SetReductionAsync(adminId, scenario.Store.Student.Id, new(10, "Giấy minh chứng DEMO-01"), default);
        scenario.Store.Credits.Add(new SessionCreditEntry
        {
            StudentId = scenario.Store.Student.Id,
            Sessions = 10.5m,
            SourceKind = CreditSourceKind.ActivityResult,
            SourceId = Guid.NewGuid(),
            RecordedBy = adminId,
            RecordedAt = scenario.Clock.GetUtcNow()
        });

        var issued = await scenario.Completion.IssueCertificateAsync(adminId, scenario.Store.Student.Id, default);
        var revoked = await scenario.Completion.RevokeCertificateAsync(adminId, issued.Id, new("Nhập sai lớp DEMO"), default);
        var printable = await scenario.Completion.GetCertificateForPrintAsync(issued.Id, default);

        Assert.Null(printable.Gender);
        Assert.Equal(10.5m, printable.Certificate.TotalSessions);
        Assert.Equal(10, printable.Certificate.RequiredSessions);
        Assert.True(printable.IsReduced);
        Assert.Equal(revoked.RevokedAt, printable.Certificate.RevokedAt);
        Assert.Equal("Nhập sai lớp DEMO", printable.Certificate.RevocationReason);
    }
}
