using System.Text.Json.Serialization;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Audit;
using StudentLabor.Application.Features.Completion;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Application.Features.Notifications;
using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Registrations;

public sealed record AttendanceDto(Guid RegistrationId, RegistrationStatus Status, AttendanceStatus Attendance,
    DateTimeOffset MarkedAt, DateTimeOffset? CheckedInAt, DateTimeOffset? CheckedOutAt);
public sealed record AttendanceVisitInput(AttendanceVisitKind? Kind, DateTimeOffset? OccurredAt);
public sealed record AttendanceResetInput(AttendanceVisitKind? Kind);
public sealed record LaborResultInput(decimal? RecognizedSessions, string? Reason);
public sealed record BulkAbsenceDto(int MarkedCount) : IUnchangedResult
{
    [JsonIgnore]
    public bool Unchanged => MarkedCount == 0;
}
public sealed record BulkConfirmDto(int ConfirmedCount) : IUnchangedResult
{
    [JsonIgnore]
    public bool Unchanged => ConfirmedCount == 0;
}
public sealed record WeatherInput(WeatherCondition? Condition, string? Note);
public sealed record WeatherDto(int ConfirmedCount, DateTimeOffset? EndedEarlyAt, WeatherCondition Condition);
public sealed record WorkAreaInput(Guid[]? RegistrationIds, string? WorkArea);
public sealed record WorkAreaDto(int UpdatedCount) : IUnchangedResult
{
    [JsonIgnore]
    public bool Unchanged { get; init; }
}
public sealed record InspectWorkAreaInput(string? WorkArea);
public sealed record InspectionDto(int CheckedOutCount) : IUnchangedResult
{
    [JsonIgnore]
    public bool Unchanged => CheckedOutCount == 0;
}
public sealed record WeatherUndoDto(int RemovedCount);
public sealed record AreaLeaderInput(bool? IsLeader);
public sealed record AreaLeaderDto(Guid RegistrationId, string WorkArea, bool IsLeader) : IUnchangedResult
{
    [JsonIgnore]
    public bool Unchanged { get; init; }
}
public sealed record ResultDto(Guid RegistrationId, RegistrationStatus Status, decimal? RecognizedHours,
    DateTimeOffset ConfirmedAt, decimal TotalRecognizedHours, decimal? RecognizedSessions, decimal TotalRecognizedSessions,
    string? Reason) : IUnchangedResult
{
    /// <summary>True when the result had already been confirmed.</summary>
    [JsonIgnore]
    public bool Unchanged { get; init; }
}

public sealed class ParticipationService(ActivityService activities, IRegistrationRepository repository, ILaborResultsReader results,
    ITransaction transaction, TimeProvider clock, CompletionService? completion = null,
    NotificationService? notifications = null)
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
            if (!activity.HasEndedAt(now)) throw RegistrationRules.NotEnded();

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

    /// <summary>
    /// Recognizes the full session credit for every present registration that has no result yet.
    /// Same preconditions as a single confirmation; partial or zero credit stays a per-student decision.
    /// </summary>
    public Task<BulkConfirmDto> ConfirmPresentAsync(Guid adminId, Guid activityId, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            var activity = await activities.RequireAsync(activityId, false, true, token);
            var now = clock.GetUtcNow();
            if (!activity.HasEndedAt(now)) throw RegistrationRules.NotEnded();
            EnsureResultsOpen(activity);
            var maximum = RequireSessions(activity);

            var pending = await repository.FindPresentWithoutResultAsync(activityId, token);
            foreach (var registration in pending)
                await RecordResultAsync(registration, maximum, null, adminId, now, token);
            if (notifications is not null && pending.Count > 0)
            {
                await NotifyConfirmedAsync(activity, pending.Select(x => x.StudentId).ToArray(), token);
            }
            return new BulkConfirmDto(pending.Count);
        }, ct);

    /// <summary>
    /// Rain rule of the current process. Light rain: students do light work, get the session and leave.
    /// Heavy rain: students already at the gathering point still get the session and leave. Both credit the
    /// full activity sessions to every present registration without a result, once per activity. Before the
    /// planned end the activity ends early, so remaining registrations can be closed right away.
    /// </summary>
    public Task<WeatherDto> RecordWeatherAsync(Guid adminId, Guid activityId, WeatherInput input, CancellationToken ct)
    {
        var validation = new InputValidation();
        if (input.Condition is not { } condition || !Enum.IsDefined(condition))
            validation.Add("condition", "Chọn mưa nhỏ hoặc mưa lớn.");
        var note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim();
        if (note?.Length > 500) validation.Add("note", "Ghi chú tối đa 500 ký tự.");
        validation.Check();
        var weather = input.Condition!.Value;

        return transaction.RunAsync(async token =>
        {
            var activity = await activities.RequireAsync(activityId, false, true, token);
            var now = clock.GetUtcNow();
            EnsureResultsOpen(activity);
            if (now < activity.StartAt) throw new AppException("ACTIVITY_NOT_STARTED", "Đợt lao động chưa bắt đầu.");
            if (activity.Weather is not null)
                throw new AppException("WEATHER_ALREADY_RECORDED", "Đợt đã được ghi nhận xử lý do mưa.");
            var maximum = RequireSessions(activity);

            var endsEarly = now < activity.EndAt;
            activity.Weather = weather;
            activity.WeatherNote = note;
            activity.EndedEarlyAt = endsEarly ? now : null;
            activity.UpdatedAt = now;

            var reason = (weather == WeatherCondition.HeavyRain
                ? "Mưa lớn: đã có mặt tại nơi tập trung, ghi nhận hoàn thành buổi và cho ra về."
                : "Mưa nhỏ: đã làm công việc nhẹ, ghi nhận buổi và cho nghỉ.") + (note is null ? "" : " " + note);
            var pending = await repository.FindPresentWithoutResultAsync(activityId, token);
            foreach (var registration in pending)
            {
                var attendance = await repository.FindAttendanceAsync(registration.Id, token);
                if (endsEarly && attendance is { CheckedInAt: not null, CheckedOutAt: null })
                {
                    attendance.CheckedOutAt = now;
                    attendance.CheckedOutBy = adminId;
                }
                await RecordResultAsync(registration, maximum, reason, adminId, now, token, byWeather: true);
            }
            if (notifications is not null && pending.Count > 0)
            {
                await NotifyConfirmedAsync(activity, pending.Select(x => x.StudentId).ToArray(), token);
            }
            return new WeatherDto(pending.Count, activity.EndedEarlyAt, weather);
        }, ct);
    }

    /// <summary>
    /// Undoes a rain record entered by mistake while the activity is not finalized: results credited by the rain
    /// rule and their ledger entries are removed, check-outs made at the early end are cleared and the planned
    /// end applies again. Blocked once any affected student has an active completion certificate.
    /// </summary>
    public Task<WeatherUndoDto> UndoWeatherAsync(Guid activityId, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            var activity = await activities.RequireAsync(activityId, false, true, token);
            if (activity.Weather is null)
                throw new AppException("WEATHER_NOT_RECORDED", "Đợt chưa được ghi nhận xử lý do mưa.");
            EnsureResultsOpen(activity);

            var credited = await repository.FindWeatherResultsAsync(activityId, token);
            if (await repository.AnyActiveCertificateAsync(credited.Select(x => x.Registration.StudentId).ToArray(), token))
                throw new AppException("WEATHER_UNDO_LOCKED",
                    "Có sinh viên đã được cấp giấy xác nhận dựa trên kết quả này; hãy thu hồi giấy trước.");
            foreach (var (registration, result) in credited)
            {
                await repository.RemoveResultAsync(result, token);
                await repository.RemoveCreditAsync(CreditSourceKind.ActivityResult, registration.Id, token);
                registration.Status = RegistrationStatus.Registered;
                if (activity.EndedEarlyAt is { } endedAt &&
                    await repository.FindAttendanceAsync(registration.Id, token) is { } attendance &&
                    attendance.CheckedOutAt == endedAt)
                {
                    attendance.CheckedOutAt = null;
                    attendance.CheckedOutBy = null;
                    attendance.CheckOutLatitude = null;
                    attendance.CheckOutLongitude = null;
                    attendance.CheckOutAccuracyMeters = null;
                    attendance.CheckOutDistanceMeters = null;
                    attendance.CheckOutLocationStatus = null;
                }
            }
            activity.Weather = null;
            activity.WeatherNote = null;
            activity.EndedEarlyAt = null;
            activity.UpdatedAt = clock.GetUtcNow();
            return new WeatherUndoDto(credited.Count);
        }, ct);

    /// <summary>
    /// Marks (or unmarks) the student in charge of a work area, such as the class activity officer.
    /// One leader per area; the database enforces it as well.
    /// </summary>
    public Task<AreaLeaderDto> SetAreaLeaderAsync(Guid activityId, Guid registrationId, AreaLeaderInput input,
        CancellationToken ct)
    {
        if (input.IsLeader is not { } isLeader)
            throw AppException.Invalid(new() { ["isLeader"] = ["Chọn đặt hoặc bỏ phụ trách khu vực."] });
        return transaction.RunAsync(async token =>
        {
            var (activity, registration) = await LoadAsync(activityId, registrationId, token);
            if (activity.Status is not (ActivityStatus.Open or ActivityStatus.Closed))
                throw new AppException("WORK_AREA_LOCKED", "Chỉ cập nhật khu vực cho đợt đã công bố và chưa hoàn tất.");
            if (registration.WorkArea is not { } area || registration.Status == RegistrationStatus.Cancelled)
                throw new AppException("WORK_AREA_REQUIRED", "Hãy phân khu vực cho sinh viên trước khi đặt phụ trách.");
            if (registration.IsAreaLeader == isLeader)
                return new AreaLeaderDto(registration.Id, area, isLeader) { Unchanged = true };
            if (isLeader)
            {
                var previous = (await repository.FindByWorkAreaAsync(activityId, area, token))
                    .Where(x => x.Id != registration.Id && x.IsAreaLeader).ToArray();
                foreach (var member in previous) member.IsAreaLeader = false;
                // The one-leader-per-area index is checked per row, so the old leader must be cleared first.
                if (previous.Length > 0) await repository.FlushAsync(token);
            }
            registration.IsAreaLeader = isLeader;
            return new AreaLeaderDto(registration.Id, area, isLeader);
        }, ct);
    }

    /// <summary>Gives (or clears) the work area of registrations at the gathering point.</summary>
    public Task<WorkAreaDto> AssignWorkAreaAsync(Guid activityId, WorkAreaInput input, CancellationToken ct)
    {
        const int maxBatchSize = 200;
        var validation = new InputValidation();
        var ids = input.RegistrationIds?.Distinct().ToArray() ?? [];
        if (ids.Length is < 1 or > maxBatchSize)
            validation.Add("registrationIds", $"Chọn từ 1 đến {maxBatchSize} sinh viên.");
        var area = string.IsNullOrWhiteSpace(input.WorkArea) ? null : input.WorkArea.Trim();
        if (area?.Length > 100) validation.Add("workArea", "Tên khu vực tối đa 100 ký tự.");
        validation.Check();

        return transaction.RunAsync(async token =>
        {
            var activity = await activities.RequireAsync(activityId, false, true, token);
            if (activity.Status is not (ActivityStatus.Open or ActivityStatus.Closed))
                throw new AppException("WORK_AREA_LOCKED", "Chỉ phân khu vực cho đợt đã công bố và chưa hoàn tất.");
            var registrations = await repository.FindRegistrationsAsync(activityId, ids, token);
            if (registrations.Count != ids.Length)
                throw AppException.Missing("REGISTRATION_NOT_FOUND", "Có đăng ký không thuộc đợt này.");
            if (registrations.Any(x => x.Status != RegistrationStatus.Registered))
                throw new AppException("WORK_AREA_LOCKED", "Chỉ phân khu vực cho đăng ký đang hiệu lực, chưa có kết quả.");
            var changed = registrations.Any(x => x.WorkArea != area);
            foreach (var registration in registrations)
            {
                if (registration.WorkArea != area) registration.IsAreaLeader = false;
                registration.WorkArea = area;
            }
            return new WorkAreaDto(registrations.Count) { Unchanged = !changed };
        }, ct);
    }

    /// <summary>
    /// Inspection of a work area: once the area is clean the organizer lets its students leave, so every
    /// checked-in student of the area without a check-out is checked out now.
    /// </summary>
    public Task<InspectionDto> InspectWorkAreaAsync(Guid adminId, Guid activityId, InspectWorkAreaInput input,
        CancellationToken ct)
    {
        var validation = new InputValidation();
        var area = validation.Required(input.WorkArea, 100, "workArea");
        validation.Check();

        return transaction.RunAsync(async token =>
        {
            var activity = await activities.RequireAsync(activityId, false, true, token);
            var now = clock.GetUtcNow();
            if (now < activity.StartAt) throw new AppException("ACTIVITY_NOT_STARTED", "Đợt lao động chưa bắt đầu.");
            if (activity.Status is not (ActivityStatus.Open or ActivityStatus.Closed))
                throw new AppException("ATTENDANCE_LOCKED", "Không thể sửa điểm danh của đợt này.");
            var members = await repository.FindByWorkAreaAsync(activityId, area, token);
            if (members.Count == 0)
                throw AppException.Missing("WORK_AREA_NOT_FOUND", "Không có sinh viên nào thuộc khu vực này.");

            var checkedOut = 0;
            foreach (var registration in members.Where(x => x.Status == RegistrationStatus.Registered))
            {
                var attendance = await repository.FindAttendanceAsync(registration.Id, token);
                if (attendance is not { CheckedInAt: not null, CheckedOutAt: null }) continue;
                attendance.CheckedOutAt = now;
                attendance.CheckedOutBy = adminId;
                attendance.MarkedAt = now;
                attendance.MarkedBy = adminId;
                checkedOut++;
            }
            return new InspectionDto(checkedOut);
        }, ct);
    }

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
                attendance.CheckInLatitude = null;
                attendance.CheckInLongitude = null;
                attendance.CheckInAccuracyMeters = null;
                attendance.CheckInDistanceMeters = null;
                attendance.CheckInLocationStatus = null;
            }
            else if (input.Kind == AttendanceVisitKind.CheckOut)
            {
                attendance.CheckedOutAt = null;
                attendance.CheckedOutBy = null;
                attendance.CheckOutLatitude = null;
                attendance.CheckOutLongitude = null;
                attendance.CheckOutAccuracyMeters = null;
                attendance.CheckOutDistanceMeters = null;
                attendance.CheckOutLocationStatus = null;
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
        var (result, studentId, repeated) = await transaction.RunAsync(async token =>
        {
            var (activity, registration) = await LoadAsync(activityId, registrationId, token);
            var previous = await repository.FindResultAsync(registrationId, token);
            var reason = string.IsNullOrWhiteSpace(input?.Reason) ? null : input.Reason.Trim();
            if (previous is not null)
            {
                if ((input?.RecognizedSessions is decimal requested && requested != previous.RecognizedSessions) ||
                    (input?.Reason is not null && reason != previous.RecognitionReason))
                    throw new AppException("RESULT_ALREADY_CONFIRMED", "Kết quả đã được công nhận trước đó.");
                return (previous, registration.StudentId, true);
            }

            var now = clock.GetUtcNow();
            if (!activity.HasEndedAt(now)) throw RegistrationRules.NotEnded();
            EnsureResultsOpen(activity);
            var attendance = await repository.FindAttendanceAsync(registrationId, token);
            if (attendance is null) throw new AppException("ATTENDANCE_REQUIRED", "Cần điểm danh trước khi xác nhận.");
            if (attendance.Status != AttendanceStatus.Present || registration.Status != RegistrationStatus.Registered)
                throw new AppException("NOT_PRESENT", "Chỉ xác nhận kết quả cho sinh viên đã có mặt.");
            var maximum = RequireSessions(activity);

            var sessions = input?.RecognizedSessions ?? maximum;
            var validation = new InputValidation();
            if (sessions < 0 || sessions > maximum || decimal.Round(sessions, 2) != sessions)
                validation.Add("recognizedSessions", $"Nhập từ 0 đến {maximum} buổi, tối đa hai chữ số thập phân.");
            if (sessions < maximum && reason is null)
                validation.Add("reason", "Ghi lý do khi công nhận một phần hoặc 0 buổi.");
            if (reason?.Length > 1000)
                validation.Add("reason", "Lý do không được vượt quá 1000 ký tự.");
            validation.Check();

            var created = await RecordResultAsync(registration, sessions, reason, adminId, now, token);
            if (notifications is not null)
            {
                await NotifyConfirmedAsync(activity, [registration.StudentId], token);
            }
            return (created, registration.StudentId, false);
        }, ct);
        var totals = await results.GetTotalsAsync(studentId, ct);
        return new(registrationId, RegistrationStatus.Completed, result.RecognizedHours, result.ConfirmedAt,
            totals.TotalRecognizedHours, result.RecognizedSessions, totals.TotalRecognizedSessions, result.RecognitionReason) { Unchanged = repeated };
    }

    private async Task NotifyConfirmedAsync(LaborActivity activity, IReadOnlyCollection<Guid> studentIds, CancellationToken ct)
    {
        if (notifications is null || studentIds.Count == 0) return;
        await notifications.NotifyStudentsAsync(
            studentIds,
            NotificationType.ResultConfirmed,
            "Đã công nhận kết quả lao động",
            $"Kết quả tham gia đợt \"{activity.Title}\" đã được xác nhận.",
            "registration",
            activity.Id,
            ct);

        if (completion is null) return;
        foreach (var studentId in studentIds.Distinct())
        {
            var progress = await completion.ForStudentAsync(studentId, ct);
            if (progress.Status == CompletionStatus.AwaitingCertificate)
            {
                await notifications.NotifyStudentsAsync(
                    [studentId],
                    NotificationType.CertificateEligible,
                    "Đủ điều kiện cấp giấy xác nhận",
                    "Bạn đã tích lũy đủ số buổi lao động và đang chờ cấp giấy xác nhận.",
                    "completion",
                    studentId,
                    ct);
                await notifications.NotifyAdminsAsync(
                    NotificationType.StudentCertificateEligible,
                    "Sinh viên đủ điều kiện cấp giấy",
                    "Có sinh viên vừa tích lũy đủ số buổi lao động và đang chờ cấp giấy xác nhận.",
                    "student",
                    studentId,
                    ct);
            }
        }
    }

    // The result and its ledger entry are written together in the caller's transaction.
    private async Task<LaborResult> RecordResultAsync(LaborRegistration registration, decimal sessions, string? reason,
        Guid adminId, DateTimeOffset now, CancellationToken ct, bool byWeather = false)
    {
        var result = new LaborResult
        {
            RegistrationId = registration.Id,
            RecognizedSessions = sessions,
            RecognitionReason = reason,
            ConfirmedAt = now,
            ConfirmedBy = adminId,
            ByWeather = byWeather
        };
        await repository.AddResultAsync(result, ct);
        await repository.AddCreditAsync(new SessionCreditEntry
        {
            StudentId = registration.StudentId,
            Sessions = sessions,
            SourceKind = CreditSourceKind.ActivityResult,
            SourceId = registration.Id,
            RecordedBy = adminId,
            RecordedAt = now
        }, ct);
        registration.Status = RegistrationStatus.Completed;
        return result;
    }

    private static void EnsureResultsOpen(LaborActivity activity)
    {
        // Results are recorded after the end (checked by the caller) while the activity is published and not finalized.
        if (activity.Status is not (ActivityStatus.Open or ActivityStatus.Closed))
            throw new AppException("RESULTS_LOCKED", "Đợt chưa công bố, đã hoàn tất hoặc đã hủy.");
    }

    private static int RequireSessions(LaborActivity activity) => activity.CreditSessions ??
        throw new AppException("ACTIVITY_SESSIONS_REQUIRED", "Đợt cần có mức công nhận theo buổi trước khi xác nhận kết quả.");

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
