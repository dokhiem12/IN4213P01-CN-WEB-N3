using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Registrations;

public sealed record AttendanceDto(Guid RegistrationId, RegistrationStatus Status, AttendanceStatus Attendance,
    DateTimeOffset MarkedAt, DateTimeOffset? CheckedInAt, DateTimeOffset? CheckedOutAt);
public sealed record AttendanceVisitInput(AttendanceVisitKind? Kind, DateTimeOffset? OccurredAt);
public sealed record AttendanceResetInput(AttendanceVisitKind? Kind);
public sealed record LaborResultInput(decimal? RecognizedSessions, string? Reason);
public sealed record BulkAbsenceDto(int MarkedCount);
public sealed record ResultDto(Guid RegistrationId, RegistrationStatus Status, decimal? RecognizedHours,
    DateTimeOffset ConfirmedAt, decimal TotalRecognizedHours, decimal? RecognizedSessions, decimal TotalRecognizedSessions,
    string? Reason);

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
            EnsureAttendanceEditable(activity, registration, now);

            var attendance = await repository.FindAttendanceAsync(registrationId, token);
            if (status == AttendanceStatus.Absent && (attendance?.CheckedInAt is not null || attendance?.CheckedOutAt is not null))
                throw new AppException("ATTENDANCE_HAS_VISIT", "Đăng ký đã có thời điểm tham gia được ghi nhận.");
            if (attendance is null)
            {
                attendance = new Attendance { RegistrationId = registrationId };
                await repository.AddAttendanceAsync(attendance, token);
            }
            attendance.Status = status;
            attendance.MarkedBy = adminId;
            attendance.MarkedAt = now;
            registration.Status = status == AttendanceStatus.Present ? RegistrationStatus.Registered : RegistrationStatus.Absent;
            return DescribeAttendance(registration, attendance);
        }, ct);

    /// <summary>
    /// After the activity has ended, records every registration that still has no attendance entry
    /// (no check-in, check-out or manual mark) as absent, so the organizer can close the activity.
    /// Registrations that already have any attendance entry are left untouched.
    /// </summary>
    public Task<BulkAbsenceDto> MarkUnrecordedAbsentAsync(Guid adminId, Guid activityId, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            var activity = await activities.RequireAsync(activityId, false, true, token);
            var now = clock.GetUtcNow();
            if (activity.Status is ActivityStatus.Draft or ActivityStatus.Completed or ActivityStatus.Cancelled)
                throw new AppException("ATTENDANCE_LOCKED", "Không thể sửa điểm danh của đợt này.");
            if (now < activity.EndAt) throw RegistrationRules.NotEnded();

            var pending = await repository.FindUnrecordedRegistrationsAsync(activityId, token);
            foreach (var registration in pending)
            {
                await repository.AddAttendanceAsync(new Attendance
                {
                    RegistrationId = registration.Id,
                    Status = AttendanceStatus.Absent,
                    MarkedBy = adminId,
                    MarkedAt = now
                }, token);
                registration.Status = RegistrationStatus.Absent;
            }
            return new BulkAbsenceDto(pending.Count);
        }, ct);

    public Task<AttendanceDto> RecordVisitAsync(Guid adminId, Guid activityId, Guid registrationId,
        AttendanceVisitInput input, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            if (input.Kind is not { } kind || !Enum.IsDefined(kind))
                throw AppException.Invalid(new() { ["kind"] = ["Chọn check-in hoặc check-out."] });
            var (activity, registration) = await LoadAsync(activityId, registrationId, token);
            var now = clock.GetUtcNow();
            EnsureAttendanceEditable(activity, registration, now);

            var attendance = await repository.FindAttendanceAsync(registrationId, token);
            var isCheckIn = kind == AttendanceVisitKind.CheckIn;
            var recordedAt = isCheckIn ? attendance?.CheckedInAt : attendance?.CheckedOutAt;
            if (attendance is not null && recordedAt is not null && (input.OccurredAt is null || input.OccurredAt == recordedAt))
                return DescribeAttendance(registration, attendance);

            // DEMO scope: once the activity has started the organizer may enter any past time.
            var occurredAt = input.OccurredAt?.ToUniversalTime() ?? now;
            if (occurredAt > now || occurredAt.Year < 2000)
                throw AppException.Invalid(new() { ["occurredAt"] = ["Thời điểm tham gia không được ở tương lai."] });
            if ((isCheckIn && occurredAt > attendance?.CheckedOutAt) ||
                (!isCheckIn && occurredAt < attendance?.CheckedInAt))
                throw AppException.Invalid(new() { ["occurredAt"] = ["Check-out phải từ thời điểm check-in trở đi."] });

            if (attendance is null)
            {
                attendance = new Attendance { RegistrationId = registrationId };
                await repository.AddAttendanceAsync(attendance, token);
            }
            if (isCheckIn)
            {
                attendance.CheckedInAt = occurredAt;
                attendance.CheckedInBy = adminId;
            }
            else
            {
                attendance.CheckedOutAt = occurredAt;
                attendance.CheckedOutBy = adminId;
            }
            attendance.Status = AttendanceStatus.Present;
            attendance.MarkedAt = now;
            attendance.MarkedBy = adminId;
            registration.Status = RegistrationStatus.Registered;
            return DescribeAttendance(registration, attendance);
        }, ct);

    /// <summary>
    /// Undoes attendance entered by mistake. With a kind only that check-in/check-out is cleared;
    /// without one the whole entry (including an absence mark) is removed and the registration is
    /// back to "not recorded yet". Registrations with a confirmed result stay locked.
    /// </summary>
    public Task<AttendanceDto?> ResetAsync(Guid adminId, Guid activityId, Guid registrationId,
        AttendanceResetInput input, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            if (input.Kind is { } requested && !Enum.IsDefined(requested))
                throw AppException.Invalid(new() { ["kind"] = ["Chọn check-in, check-out hoặc để trống để hủy toàn bộ."] });
            var (activity, registration) = await LoadAsync(activityId, registrationId, token);
            var now = clock.GetUtcNow();
            EnsureAttendanceEditable(activity, registration, now);

            var attendance = await repository.FindAttendanceAsync(registrationId, token);
            if (attendance is null) return null;
            if (input.Kind == AttendanceVisitKind.CheckIn)
            {
                attendance.CheckedInAt = null;
                attendance.CheckedInBy = null;
            }
            else if (input.Kind == AttendanceVisitKind.CheckOut)
            {
                attendance.CheckedOutAt = null;
                attendance.CheckedOutBy = null;
            }
            registration.Status = RegistrationStatus.Registered;
            if (input.Kind is null || attendance is { CheckedInAt: null, CheckedOutAt: null })
            {
                await repository.RemoveAttendanceAsync(attendance, token);
                return null;
            }
            attendance.MarkedAt = now;
            attendance.MarkedBy = adminId;
            return DescribeAttendance(registration, attendance);
        }, ct);

    public async Task<ResultDto> ConfirmAsync(Guid adminId, Guid activityId, Guid registrationId, CancellationToken ct,
        LaborResultInput? input = null)
    {
        var (result, studentId) = await transaction.RunAsync(async token =>
        {
            var (activity, registration) = await LoadAsync(activityId, registrationId, token);
            var previous = await repository.FindResultAsync(registrationId, token);
            var reason = string.IsNullOrWhiteSpace(input?.Reason) ? null : input.Reason.Trim();
            if (previous is not null)
            {
                if ((input?.RecognizedSessions is decimal requested && requested != previous.RecognizedSessions) ||
                    (input?.Reason is not null && reason != previous.RecognitionReason))
                    throw new AppException("RESULT_ALREADY_CONFIRMED", "Kết quả đã được công nhận trước đó.");
                return (previous, registration.StudentId);
            }

            var now = clock.GetUtcNow();
            if (now < activity.EndAt) throw RegistrationRules.NotEnded();
            if (activity.Status != ActivityStatus.Closed)
                throw new AppException("ACTIVITY_NOT_CLOSED", "Hãy đóng đăng ký trước khi xác nhận kết quả.");
            var attendance = await repository.FindAttendanceAsync(registrationId, token);
            if (attendance is null) throw new AppException("ATTENDANCE_REQUIRED", "Cần điểm danh trước khi xác nhận.");
            if (attendance.Status != AttendanceStatus.Present || registration.Status != RegistrationStatus.Registered)
                throw new AppException("NOT_PRESENT", "Chỉ xác nhận kết quả cho sinh viên đã có mặt.");
            if (activity.CreditSessions is not int maximum)
                throw new AppException("ACTIVITY_SESSIONS_REQUIRED", "Đợt cần có mức công nhận theo buổi trước khi xác nhận kết quả.");

            var sessions = input?.RecognizedSessions ?? maximum;
            var validation = new InputValidation();
            if (sessions < 0 || sessions > maximum || decimal.Round(sessions, 2) != sessions)
                validation.Add("recognizedSessions", $"Nhập từ 0 đến {maximum} buổi, tối đa hai chữ số thập phân.");
            if (sessions < maximum && reason is null)
                validation.Add("reason", "Ghi lý do khi công nhận một phần hoặc 0 buổi.");
            if (reason?.Length > 1000)
                validation.Add("reason", "Lý do không được vượt quá 1000 ký tự.");
            validation.Check();

            var created = new LaborResult
            {
                RegistrationId = registrationId,
                RecognizedSessions = sessions,
                RecognitionReason = reason,
                ConfirmedAt = now,
                ConfirmedBy = adminId
            };
            await repository.AddResultAsync(created, token);
            registration.Status = RegistrationStatus.Completed;
            return (created, registration.StudentId);
        }, ct);
        var totals = await results.GetTotalsAsync(studentId, ct);
        return new(registrationId, RegistrationStatus.Completed, result.RecognizedHours, result.ConfirmedAt,
            totals.TotalRecognizedHours, result.RecognizedSessions, totals.TotalRecognizedSessions, result.RecognitionReason);
    }

    private static void EnsureAttendanceEditable(LaborActivity activity, LaborRegistration registration, DateTimeOffset now)
    {
        if (now < activity.StartAt) throw new AppException("ACTIVITY_NOT_STARTED", "Đợt lao động chưa bắt đầu.");
        if (activity.Status is ActivityStatus.Draft or ActivityStatus.Completed or ActivityStatus.Cancelled ||
            registration.Status is RegistrationStatus.Completed or RegistrationStatus.Cancelled)
            throw new AppException("ATTENDANCE_LOCKED", "Không thể sửa điểm danh của đăng ký này.");
    }

    private static AttendanceDto DescribeAttendance(LaborRegistration registration, Attendance attendance) =>
        new(registration.Id, registration.Status, attendance.Status, attendance.MarkedAt,
            attendance.CheckedInAt, attendance.CheckedOutAt);

    private async Task<(LaborActivity, LaborRegistration)> LoadAsync(Guid activityId, Guid registrationId,
        CancellationToken ct)
    {
        var activity = await activities.RequireAsync(activityId, false, true, ct);
        var registration = await repository.FindRegistrationAsync(activityId, registrationId, ct)
            ?? throw AppException.Missing("REGISTRATION_NOT_FOUND", "Không tìm thấy đăng ký thuộc đợt này.");
        return (activity, registration);
    }
}
