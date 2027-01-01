using StudentLabor.Application;
using StudentLabor.Domain;
using Xunit;
namespace StudentLabor.Tests.Unit;

public sealed class StudentHistoryTests
{
    [Fact]
    public async Task UnknownStudentIsRejected()
    {
        var scenario = new ApplicationScenario();

        var error = await Assert.ThrowsAsync<AppException>(() =>
            scenario.Registrations.AdminHistoryAsync(Guid.NewGuid(), null, 1, default));

        Assert.Equal("STUDENT_NOT_FOUND", error.Code);
    }

    [Fact]
    public async Task InvalidStatusIsRejected()
    {
        var scenario = new ApplicationScenario();

        await Assert.ThrowsAsync<AppException>(() => scenario.Registrations.AdminHistoryAsync(
            scenario.Store.Student.Id, (RegistrationStatus)999, 1, default));
    }

    [Fact]
    public async Task StatusFilterReturnsOnlyMatchingRegistrations()
    {
        var scenario = new ApplicationScenario();
        Add(scenario, 1, RegistrationStatus.Completed);
        Add(scenario, 2, RegistrationStatus.Cancelled);

        var result = await scenario.Registrations.AdminHistoryAsync(
            scenario.Store.Student.Id, RegistrationStatus.Cancelled, 1, default);

        Assert.Equal(RegistrationStatus.Cancelled, Assert.Single(result.Items).Status);
    }

    [Fact]
    public async Task ReviewedOnlyFiltersBeforePaging()
    {
        var scenario = new ApplicationScenario();
        // 20 đợt mới hơn chưa được đánh giá, 1 đợt cũ nhất đã được đánh giá.
        for (var day = 2; day <= 21; day++) Add(scenario, day, RegistrationStatus.Completed);
        var reviewed = Add(scenario, 1, RegistrationStatus.Completed, rating: 4);
        var studentId = scenario.Store.Student.Id;

        var all = await scenario.Registrations.AdminHistoryAsync(studentId, null, 1, default);
        var onlyReviewed = await scenario.Registrations.AdminHistoryAsync(studentId, null, 1, default, reviewedOnly: true);

        Assert.True(all.HasMore);
        Assert.Equal(reviewed.Id, Assert.Single(onlyReviewed.Items).Id);
        Assert.False(onlyReviewed.HasMore);
    }

    [Fact]
    public async Task ReviewedOnlyAlsoAppliesStatusFilter()
    {
        var scenario = new ApplicationScenario();
        var completed = Add(scenario, 1, RegistrationStatus.Completed, rating: 5);
        Add(scenario, 2, RegistrationStatus.Absent, rating: 2);
        Add(scenario, 3, RegistrationStatus.Completed);

        var result = await scenario.Registrations.AdminHistoryAsync(
            scenario.Store.Student.Id, RegistrationStatus.Completed, 1, default, reviewedOnly: true);

        Assert.Equal(completed.Id, Assert.Single(result.Items).Id);
    }

    [Fact]
    public async Task SummaryCoversAllPages()
    {
        var scenario = new ApplicationScenario();
        for (var day = 1; day <= 21; day++)
            Add(scenario, day, RegistrationStatus.Completed, rating: day == 1 ? 1 : 5);

        var result = await scenario.Registrations.AdminHistoryAsync(
            scenario.Store.Student.Id, null, 1, default, reviewedOnly: true);

        Assert.Equal(20, result.Items.Count);
        Assert.True(result.HasMore);
        Assert.Equal(21, result.ReviewCount);
        Assert.Equal(101m / 21, result.AverageRating);
    }

    private static LaborRegistration Add(ApplicationScenario scenario, int day, RegistrationStatus status, int? rating = null)
    {
        var activity = new LaborActivity
        {
            Title = "Đợt " + day, Description = "UNIT DEMO", Location = "DEMO", Capacity = 2,
            StartAt = new DateTimeOffset(2029, 1, 1, 1, 0, 0, TimeSpan.Zero).AddDays(day),
            EndAt = new DateTimeOffset(2029, 1, 1, 4, 0, 0, TimeSpan.Zero).AddDays(day),
        };
        var registration = new LaborRegistration
        {
            ActivityId = activity.Id, StudentId = scenario.Store.Student.Id, Status = status
        };
        scenario.Store.ExtraActivities.Add(activity);
        scenario.Store.Registrations.Add(registration);
        if (rating is { } value)
            scenario.Store.Reviews.Add(new ParticipationReview
            {
                RegistrationId = registration.Id, ReviewedBy = Guid.NewGuid(), ReviewedAt = activity.EndAt, Rating = value
            });
        return registration;
    }
}
