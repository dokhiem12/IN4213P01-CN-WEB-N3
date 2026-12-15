using Microsoft.EntityFrameworkCore;

namespace StudentLabor.Infrastructure.Persistence;

/// <summary>
/// Copies confirmed session results that have no ledger entry yet. The unique source index makes it idempotent,
/// so it is safe to run again after converting a legacy hour-based activity to sessions.
/// </summary>
internal static class SessionLedgerSql
{
    private const string Insert = """
        INSERT INTO session_credit_entries ("Id", "StudentId", "Sessions", "SourceKind", "SourceId", "RecordedBy", "RecordedAt")
        SELECT gen_random_uuid(), r."StudentId", res."RecognizedSessions", 'ActivityResult', res."RegistrationId",
               res."ConfirmedBy", res."ConfirmedAt"
        FROM labor_results res
        JOIN labor_registrations r ON r."Id" = res."RegistrationId"
        WHERE res."RecognizedSessions" IS NOT NULL AND r."Status" = 'Completed'
        """;

    private const string OnConflict = """ ON CONFLICT ("SourceKind", "SourceId") DO NOTHING""";

    internal static Task BackfillActivityResultsAsync(LaborDbContext db, Guid activityId, CancellationToken ct) =>
        db.Database.ExecuteSqlRawAsync(Insert + """ AND r."ActivityId" = {0}""" + OnConflict, [activityId], ct);
}
