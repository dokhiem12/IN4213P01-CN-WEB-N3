using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Domain;

namespace StudentLabor.Application.Features.Registrations;

public enum QrTokenStatus { Valid, Invalid, Expired }

public sealed record QrTokenPayload(Guid ActivityId, AttendanceVisitKind Mode, Guid AdminId, long Bucket);
public sealed record QrSignedToken(string Token, DateTimeOffset ExpiresAt, int RotateSeconds);
public sealed record QrTokenVerificationResult(QrTokenStatus Status, QrTokenPayload? Payload = null);

public interface IQrTokenSigner
{
    int RotateSeconds { get; }
    QrSignedToken Sign(Guid activityId, AttendanceVisitKind mode, Guid adminId, DateTimeOffset now);
    QrTokenVerificationResult Verify(string token, DateTimeOffset now);
}

public sealed record IssueQrTokenInput(AttendanceVisitKind? Mode);
public sealed record QrTokenDto(string Token, AttendanceVisitKind Mode, DateTimeOffset ExpiresAt, int RotateSeconds);
public sealed record QrCheckInInput(string? Token, double? Latitude = null, double? Longitude = null,
    double? AccuracyMeters = null);
public sealed record QrCheckInResultDto(Guid ActivityId, string ActivityTitle, AttendanceVisitKind Mode,
    DateTimeOffset RecordedAt, bool IsLate, bool AlreadyRecorded,
    LocationCheckStatus LocationStatus = LocationCheckStatus.NotConfigured, double? DistanceMeters = null);

public sealed class QrAttendanceService(ActivityService activities, IRegistrationRepository repository,
    IdentityService identity, ITransaction transaction, IQrTokenSigner signer, TimeProvider clock)
{
    public const int DefaultAllowedRadiusMeters = 200;

    public async Task<QrTokenDto> IssueQrTokenAsync(Guid activityId, Guid adminUserId,
        AttendanceVisitKind? mode, CancellationToken ct)
    {
        if (mode is not { } visitMode || !Enum.IsDefined(visitMode))
            throw AppException.Invalid(new() { ["mode"] = ["Chọn điểm danh vào (CheckIn) hoặc điểm danh ra (CheckOut)."] });

        var activity = await activities.RequireAsync(activityId, false, false, ct);
        var now = clock.GetUtcNow();
        EnsureActivityOpenForQr(activity, now);

        var signed = signer.Sign(activity.Id, visitMode, adminUserId, now);
        return new QrTokenDto(signed.Token, visitMode, signed.ExpiresAt, signed.RotateSeconds);
    }

    public Task<QrCheckInResultDto> RedeemQrTokenAsync(string? token, Guid studentUserId, CancellationToken ct) =>
        RedeemQrTokenAsync(new QrCheckInInput(token), studentUserId, ct);

    public Task<QrCheckInResultDto> RedeemQrTokenAsync(QrCheckInInput input, Guid studentUserId, CancellationToken ct)
    {
        var validation = new InputValidation();
        var trimmed = input.Token?.Trim() ?? "";
        if (trimmed.Length is 0 or > 512)
            validation.Add("token", "Mã QR không hợp lệ hoặc bị trống.");

        var hasLat = input.Latitude.HasValue;
        var hasLng = input.Longitude.HasValue;
        if (hasLat != hasLng)
        {
            validation.Add(hasLat ? "longitude" : "latitude", "Cần gửi đầy đủ cả vĩ độ và kinh độ.");
        }
        else if (hasLat && hasLng)
        {
            if (!double.IsFinite(input.Latitude!.Value) || input.Latitude.Value is < -90 or > 90)
                validation.Add("latitude", "Vĩ độ phải nằm trong khoảng -90 đến 90.");
            if (!double.IsFinite(input.Longitude!.Value) || input.Longitude.Value is < -180 or > 180)
                validation.Add("longitude", "Kinh độ phải nằm trong khoảng -180 đến 180.");
        }
        if (input.AccuracyMeters.HasValue && (!double.IsFinite(input.AccuracyMeters.Value) || input.AccuracyMeters.Value < 0))
            validation.Add("accuracyMeters", "Độ chính xác GPS phải lớn hơn hoặc bằng 0.");
        validation.Check();

        var now = clock.GetUtcNow();
        var verification = signer.Verify(trimmed, now);
        if (verification.Status == QrTokenStatus.Expired)
            throw new AppException("QR_TOKEN_EXPIRED", "Mã QR đã hết hạn. Vui lòng quét lại mã mới trên màn hình cán bộ.", 400);
        if (verification.Status != QrTokenStatus.Valid || verification.Payload is not { } payload)
            throw new AppException("QR_TOKEN_INVALID", "Mã QR không hợp lệ.", 400);

        var studentLat = hasLat && hasLng ? input.Latitude : null;
        var studentLng = hasLat && hasLng ? input.Longitude : null;
        var studentAccuracy = hasLat && hasLng ? input.AccuracyMeters : null;

        return transaction.RunAsync(async ctToken =>
        {
            var student = await identity.RequireStudentAsync(studentUserId, ctToken);
            if (!await repository.LockStudentAsync(student.Id, ctToken))
                throw AppException.Forbidden();

            var activity = await activities.RequireAsync(payload.ActivityId, false, false, ctToken);
            EnsureActivityOpenForQr(activity, now);

            var registration = await repository.FindActiveRegistrationAsync(activity.Id, student.Id, ctToken);
            if (registration is null)
                throw new AppException("NOT_REGISTERED", "Bạn chưa đăng ký tham gia đợt lao động này.", 403);
            if (registration.Status is RegistrationStatus.Completed or RegistrationStatus.Cancelled)
                throw new AppException("ATTENDANCE_LOCKED", "Không thể điểm danh cho đăng ký đã hoàn tất hoặc đã hủy.");

            var attendance = await repository.FindAttendanceAsync(registration.Id, ctToken);
            if (payload.Mode == AttendanceVisitKind.CheckIn)
            {
                if (attendance?.CheckedInAt is { } existingIn)
                    return new QrCheckInResultDto(activity.Id, activity.Title, AttendanceVisitKind.CheckIn,
                        existingIn, activity.IsLateCheckIn(existingIn), true,
                        attendance.CheckInLocationStatus ?? LocationCheckStatus.NotConfigured,
                        attendance.CheckInDistanceMeters);

                if (attendance?.CheckedOutAt is { } existingOut && now > existingOut)
                    throw new AppException("CHECKIN_AFTER_CHECKOUT",
                        "Thời điểm check-in không hợp lệ so với check-out đã được ghi nhận trước đó.");

                if (attendance is null)
                {
                    attendance = new Attendance { RegistrationId = registration.Id };
                    await repository.AddAttendanceAsync(attendance, ctToken);
                }

                var (locationStatus, distanceMeters) = EvaluateLocation(activity, studentLat, studentLng);
                attendance.Status = AttendanceStatus.Present;
                attendance.MarkedBy = payload.AdminId;
                attendance.MarkedAt = now;
                attendance.CheckedInAt = now;
                attendance.CheckedInBy = studentUserId;
                attendance.CheckInLatitude = studentLat;
                attendance.CheckInLongitude = studentLng;
                attendance.CheckInAccuracyMeters = studentAccuracy;
                attendance.CheckInDistanceMeters = distanceMeters;
                attendance.CheckInLocationStatus = locationStatus;
                registration.Status = RegistrationStatus.Registered;

                return new QrCheckInResultDto(activity.Id, activity.Title, AttendanceVisitKind.CheckIn,
                    now, activity.IsLateCheckIn(now), false, locationStatus, distanceMeters);
            }

            if (attendance?.CheckedInAt is not { } checkedInAt)
                throw new AppException("CHECKIN_REQUIRED",
                    "Bạn cần điểm danh vào (Check-in) trước khi điểm danh ra (Check-out).");

            if (attendance.CheckedOutAt is { } recordedOut)
                return new QrCheckInResultDto(activity.Id, activity.Title, AttendanceVisitKind.CheckOut,
                    recordedOut, activity.IsLateCheckIn(checkedInAt), true,
                    attendance.CheckOutLocationStatus ?? LocationCheckStatus.NotConfigured,
                    attendance.CheckOutDistanceMeters);

            if (now < checkedInAt)
                throw new AppException("CHECKOUT_BEFORE_CHECKIN",
                    "Thời điểm check-out phải từ thời điểm check-in trở đi.");

            var (outLocationStatus, outDistanceMeters) = EvaluateLocation(activity, studentLat, studentLng);
            attendance.Status = AttendanceStatus.Present;
            attendance.MarkedBy = payload.AdminId;
            attendance.MarkedAt = now;
            attendance.CheckedOutAt = now;
            attendance.CheckedOutBy = studentUserId;
            attendance.CheckOutLatitude = studentLat;
            attendance.CheckOutLongitude = studentLng;
            attendance.CheckOutAccuracyMeters = studentAccuracy;
            attendance.CheckOutDistanceMeters = outDistanceMeters;
            attendance.CheckOutLocationStatus = outLocationStatus;
            registration.Status = RegistrationStatus.Registered;

            return new QrCheckInResultDto(activity.Id, activity.Title, AttendanceVisitKind.CheckOut,
                now, activity.IsLateCheckIn(checkedInAt), false, outLocationStatus, outDistanceMeters);
        }, ct);
    }

    private static (LocationCheckStatus Status, double? DistanceMeters) EvaluateLocation(
        LaborActivity activity, double? studentLat, double? studentLng)
    {
        if (activity.Latitude is not { } activityLat || activity.Longitude is not { } activityLng)
            return (LocationCheckStatus.NotConfigured, null);

        if (studentLat is not { } lat || studentLng is not { } lng)
            return (LocationCheckStatus.Unavailable, null);

        // Pure Haversine distance against configured radius (never widened by client-reported accuracy).
        var distance = Math.Round(GeoDistance.MetersBetween(activityLat, activityLng, lat, lng), 1);
        var radius = activity.AllowedRadiusMeters ?? DefaultAllowedRadiusMeters;
        var status = distance <= radius ? LocationCheckStatus.Verified : LocationCheckStatus.OutOfRange;
        return (status, distance);
    }

    private static void EnsureActivityOpenForQr(LaborActivity activity, DateTimeOffset now)
    {
        if (now < activity.StartAt)
            throw new AppException("ACTIVITY_NOT_STARTED", "Đợt lao động chưa bắt đầu.");
        if (activity.Status is ActivityStatus.Draft or ActivityStatus.Completed or ActivityStatus.Cancelled)
            throw new AppException("ATTENDANCE_LOCKED", "Không thể điểm danh cho đợt lao động này.");
    }
}
