using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Registrations;

public sealed record AttendanceDto(Guid RegistrationId, RegistrationStatus Status, AttendanceStatus Attendance,
    DateTimeOffset MarkedAt);
public sealed record ResultDto(Guid RegistrationId, RegistrationStatus Status, decimal? RecognizedHours,
    DateTimeOffset ConfirmedAt, decimal TotalRecognizedHours, int? RecognizedSessions, long TotalRecognizedSessions);

public sealed class ParticipationService(ActivityService activities, IRegistrationRepository repository, ILaborResultsReader results,
    ITransaction transaction, TimeProvider clock)
{
    public Task<AttendanceDto> MarkAsync(Guid adminId, Guid activityId, Guid registrationId,
        AttendanceStatus status, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            if (!Enum.IsDefined(status))
                throw AppException.Invalid(new() { ["status"] = ["Chọn Có mặt hoặc Vắng mặt."] });
            var (activity, registration) = await LoadAsync(activityId, registrationId, token);
            var now = clock.GetUtcNow();
            if (now < activity.StartAt) throw new AppException("ACTIVITY_NOT_STARTED", "Đợt lao động chưa bắt đầu.");
            if (activity.Status is ActivityStatus.Draft or ActivityStatus.Completed ||
                registration.Status == RegistrationStatus.Completed)
                throw new AppException("ATTENDANCE_LOCKED", "Không thể sửa điểm danh của đăng ký này.");

            var attendance = await repository.FindAttendanceAsync(registrationId, token);
            if (attendance is null)
            {
                attendance = new Attendance { RegistrationId = registrationId };
                await repository.AddAttendanceAsync(attendance, token);
            }
            attendance.Status = status;
            attendance.MarkedBy = adminId;
            attendance.MarkedAt = now;
            registration.Status = status == AttendanceStatus.Present ? RegistrationStatus.Registered : RegistrationStatus.Absent;
            return new AttendanceDto(registrationId, registration.Status, status, now);
        }, ct);

    public async Task<ResultDto> ConfirmAsync(Guid adminId, Guid activityId, Guid registrationId, CancellationToken ct)
    {
        var (result, studentId) = await transaction.RunAsync(async token =>
        {
            var (activity, registration) = await LoadAsync(activityId, registrationId, token);
            var previous = await repository.FindResultAsync(registrationId, token);
            if (previous is not null) return (previous, registration.StudentId);

            var now = clock.GetUtcNow();
            if (now < activity.EndAt) throw RegistrationRules.NotEnded();
            if (activity.Status != ActivityStatus.Closed)
                throw new AppException("ACTIVITY_NOT_CLOSED", "Hãy đóng đăng ký trước khi xác nhận kết quả.");
            var attendance = await repository.FindAttendanceAsync(registrationId, token);
            if (attendance is null) throw new AppException("ATTENDANCE_REQUIRED", "Cần điểm danh trước khi xác nhận.");
            if (attendance.Status != AttendanceStatus.Present || registration.Status != RegistrationStatus.Registered)
                throw new AppException("NOT_PRESENT", "Chỉ xác nhận kết quả cho sinh viên đã có mặt.");
            if (activity.CreditSessions is not int sessions)
                throw new AppException("ACTIVITY_SESSIONS_REQUIRED", "Đợt cần có mức công nhận theo buổi trước khi xác nhận kết quả.");

            var created = new LaborResult
            {
                RegistrationId = registrationId,
                RecognizedSessions = sessions,
                ConfirmedAt = now,
                ConfirmedBy = adminId
            };
            await repository.AddResultAsync(created, token);
            registration.Status = RegistrationStatus.Completed;
            return (created, registration.StudentId);
        }, ct);
        var totals = await results.GetTotalsAsync(studentId, ct);
        return new(registrationId, RegistrationStatus.Completed, result.RecognizedHours, result.ConfirmedAt,
            totals.TotalRecognizedHours, result.RecognizedSessions, totals.TotalRecognizedSessions);
    }

    private async Task<(LaborActivity, LaborRegistration)> LoadAsync(Guid activityId, Guid registrationId,
        CancellationToken ct)
    {
        var activity = await activities.RequireAsync(activityId, false, true, ct);
        var registration = await repository.FindRegistrationAsync(activityId, registrationId, ct)
            ?? throw AppException.Missing("REGISTRATION_NOT_FOUND", "Không tìm thấy đăng ký thuộc đợt này.");
        return (activity, registration);
    }
}
