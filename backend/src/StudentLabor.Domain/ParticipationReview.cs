namespace StudentLabor.Domain;

public sealed class ParticipationReview
{
    public required Guid RegistrationId { get; init; }
    public required Guid ReviewedBy { get; init; }
    public required DateTimeOffset ReviewedAt { get; init; }
    public required int Rating { get; init; }
    public string? Comment { get; init; }

    public static bool CanReview(ActivityStatus activity, RegistrationStatus registration) =>
        activity == ActivityStatus.Completed && registration == RegistrationStatus.Completed;
}
