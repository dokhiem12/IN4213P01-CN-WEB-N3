using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.Authentication;
using Xunit;

namespace StudentLabor.Tests.Unit;

public sealed class QrAttendanceTests
{
    private const string TestJwtKey = "test-jwt-signing-key-with-more-than-32-utf8-bytes";

    [Fact]
    public void Signer_GeneratesExpectedFormatAndAcceptsCurrentAndPreviousBucket()
    {
        var signer = new QrTokenSigner(TestJwtKey);
        var activityId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var issuedAt = new DateTimeOffset(2030, 1, 2, 1, 0, 10, TimeSpan.Zero); // bucket N

        var signed = signer.Sign(activityId, AttendanceVisitKind.CheckIn, adminId, issuedAt);
        var parts = signed.Token.Split('.');

        Assert.Equal(6, parts.Length);
        Assert.Equal("v1", parts[0]);
        Assert.Equal(activityId.ToString("N"), parts[1]);
        Assert.Equal("in", parts[2]);
        Assert.Equal(adminId.ToString("N"), parts[3]);
        Assert.Equal((issuedAt.ToUnixTimeSeconds() / 30).ToString(), parts[4]);
        Assert.Equal(64, parts[5].Length);
        Assert.Equal(30, signed.RotateSeconds);
        Assert.Equal(new DateTimeOffset(2030, 1, 2, 1, 0, 30, TimeSpan.Zero), signed.ExpiresAt);

        // Same bucket succeeds.
        var sameBucket = signer.Verify(signed.Token, issuedAt.AddSeconds(15));
        Assert.Equal(QrTokenStatus.Valid, sameBucket.Status);
        Assert.Equal(activityId, sameBucket.Payload!.ActivityId);
        Assert.Equal(AttendanceVisitKind.CheckIn, sameBucket.Payload.Mode);
        Assert.Equal(adminId, sameBucket.Payload.AdminId);

        // Next bucket (bucket - 1 grace window) succeeds.
        var graceWindow = signer.Verify(signed.Token, issuedAt.AddSeconds(35));
        Assert.Equal(QrTokenStatus.Valid, graceWindow.Status);

        // Two buckets later (> 1 bucket old) is rejected as Expired.
        var expired = signer.Verify(signed.Token, issuedAt.AddSeconds(65));
        Assert.Equal(QrTokenStatus.Expired, expired.Status);
        Assert.Null(expired.Payload);
    }

    [Fact]
    public void Signer_RejectsTamperedTokensAndSupportsCustomKeyOverride()
    {
        var derivedSigner = new QrTokenSigner(TestJwtKey);
        var customSigner = new QrTokenSigner(TestJwtKey, "custom-qr-signing-key-with-more-than-32-utf8-bytes");
        var now = new DateTimeOffset(2030, 1, 2, 1, 0, 10, TimeSpan.Zero);

        var signed = derivedSigner.Sign(Guid.NewGuid(), AttendanceVisitKind.CheckOut, Guid.NewGuid(), now);

        // Signed with derived key must not verify under custom override key.
        Assert.Equal(QrTokenStatus.Invalid, customSigner.Verify(signed.Token, now).Status);

        // Tampering with mode or signature fails verification.
        var tamperedMode = signed.Token.Replace(".out.", ".in.");
        Assert.Equal(QrTokenStatus.Invalid, derivedSigner.Verify(tamperedMode, now).Status);

        var lastChar = signed.Token[^1] == 'a' ? 'b' : 'a';
        var tamperedSig = signed.Token[..^1] + lastChar;
        Assert.Equal(QrTokenStatus.Invalid, derivedSigner.Verify(tamperedSig, now).Status);

        // Malformed tokens fail verification.
        Assert.Equal(QrTokenStatus.Invalid, derivedSigner.Verify("not-a-valid-token", now).Status);
        Assert.Equal(QrTokenStatus.Invalid, derivedSigner.Verify("", now).Status);
    }

    [Fact]
    public async Task IssueQrToken_RejectsBeforeStartOrLockedActivityStatus()
    {
        var scenario = new ApplicationScenario();
        var adminId = Guid.NewGuid();
        scenario.Clock.Now = scenario.Store.Activity.StartAt.AddMinutes(-1);

        var notStarted = await Assert.ThrowsAsync<AppException>(() =>
            scenario.QrAttendance.IssueQrTokenAsync(scenario.Store.Activity.Id, adminId, AttendanceVisitKind.CheckIn, default));
        Assert.Equal("ACTIVITY_NOT_STARTED", notStarted.Code);

        scenario.Clock.Now = scenario.Store.Activity.StartAt;
        foreach (var blockedStatus in new[] { ActivityStatus.Draft, ActivityStatus.Completed, ActivityStatus.Cancelled })
        {
            scenario.Store.Activity.Status = blockedStatus;
            var locked = await Assert.ThrowsAsync<AppException>(() =>
                scenario.QrAttendance.IssueQrTokenAsync(scenario.Store.Activity.Id, adminId, AttendanceVisitKind.CheckIn, default));
            Assert.Equal("ATTENDANCE_LOCKED", locked.Code);
        }

        // Closed activity after start is allowed for attendance.
        scenario.Store.Activity.Status = ActivityStatus.Closed;
        var issued = await scenario.QrAttendance.IssueQrTokenAsync(scenario.Store.Activity.Id, adminId, AttendanceVisitKind.CheckIn, default);
        Assert.StartsWith("v1.", issued.Token);
        Assert.Equal(30, issued.RotateSeconds);
    }

    [Fact]
    public async Task StudentQrCheckIn_RecordsOnTimeAndIdempotentlyReusesFirstTimestamp()
    {
        var scenario = new ApplicationScenario();
        var adminId = Guid.NewGuid();
        scenario.Store.Registrations.Add(new LaborRegistration
        {
            ActivityId = scenario.Store.Activity.Id,
            StudentId = scenario.Store.Student.Id,
            Status = RegistrationStatus.Registered,
            RegisteredAt = scenario.Store.Activity.StartAt.AddDays(-1)
        });

        scenario.Clock.Now = scenario.Store.Activity.StartAt.AddMinutes(5);
        var issued = await scenario.QrAttendance.IssueQrTokenAsync(scenario.Store.Activity.Id, adminId, AttendanceVisitKind.CheckIn, default);

        var first = await scenario.QrAttendance.RedeemQrTokenAsync(issued.Token, scenario.Store.Student.UserId, default);
        Assert.Equal(scenario.Store.Activity.Id, first.ActivityId);
        Assert.Equal(scenario.Store.Activity.Title, first.ActivityTitle);
        Assert.Equal(AttendanceVisitKind.CheckIn, first.Mode);
        Assert.Equal(scenario.Clock.Now, first.RecordedAt);
        Assert.False(first.IsLate);
        Assert.False(first.AlreadyRecorded);

        var attendance = Assert.Single(scenario.Store.Attendances);
        Assert.Equal(AttendanceStatus.Present, attendance.Status);
        Assert.Equal(adminId, attendance.MarkedBy);
        Assert.Equal(scenario.Store.Student.UserId, attendance.CheckedInBy);
        Assert.Equal(scenario.Clock.Now, attendance.CheckedInAt);

        // Scanning again later is idempotent and keeps the original check-in timestamp.
        var initialCheckIn = scenario.Clock.Now;
        scenario.Clock.Now = scenario.Store.Activity.StartAt.AddMinutes(25);
        var freshToken = await scenario.QrAttendance.IssueQrTokenAsync(scenario.Store.Activity.Id, adminId, AttendanceVisitKind.CheckIn, default);
        var repeat = await scenario.QrAttendance.RedeemQrTokenAsync(freshToken.Token, scenario.Store.Student.UserId, default);
        Assert.True(repeat.AlreadyRecorded);
        Assert.Equal(initialCheckIn, repeat.RecordedAt);
        Assert.False(repeat.IsLate);
    }

    [Fact]
    public async Task StudentQrCheckIn_MarksLateAfter15MinuteGracePeriod()
    {
        var scenario = new ApplicationScenario();
        var adminId = Guid.NewGuid();
        scenario.Store.Registrations.Add(new LaborRegistration
        {
            ActivityId = scenario.Store.Activity.Id,
            StudentId = scenario.Store.Student.Id,
            Status = RegistrationStatus.Registered,
            RegisteredAt = scenario.Store.Activity.StartAt.AddDays(-1)
        });

        scenario.Clock.Now = scenario.Store.Activity.StartAt.AddMinutes(16);
        var issued = await scenario.QrAttendance.IssueQrTokenAsync(scenario.Store.Activity.Id, adminId, AttendanceVisitKind.CheckIn, default);

        var result = await scenario.QrAttendance.RedeemQrTokenAsync(issued.Token, scenario.Store.Student.UserId, default);
        Assert.True(result.IsLate);
        Assert.False(result.AlreadyRecorded);
    }

    [Fact]
    public async Task StudentQrCheckOut_RequiresCheckInFirstAndRecordsCheckOut()
    {
        var scenario = new ApplicationScenario();
        var adminId = Guid.NewGuid();
        scenario.Store.Registrations.Add(new LaborRegistration
        {
            ActivityId = scenario.Store.Activity.Id,
            StudentId = scenario.Store.Student.Id,
            Status = RegistrationStatus.Registered,
            RegisteredAt = scenario.Store.Activity.StartAt.AddDays(-1)
        });

        scenario.Clock.Now = scenario.Store.Activity.StartAt.AddMinutes(10);
        var checkOutToken = await scenario.QrAttendance.IssueQrTokenAsync(scenario.Store.Activity.Id, adminId, AttendanceVisitKind.CheckOut, default);

        var beforeCheckIn = await Assert.ThrowsAsync<AppException>(() =>
            scenario.QrAttendance.RedeemQrTokenAsync(checkOutToken.Token, scenario.Store.Student.UserId, default));
        Assert.Equal("CHECKIN_REQUIRED", beforeCheckIn.Code);

        // Now check in first.
        var checkInToken = await scenario.QrAttendance.IssueQrTokenAsync(scenario.Store.Activity.Id, adminId, AttendanceVisitKind.CheckIn, default);
        await scenario.QrAttendance.RedeemQrTokenAsync(checkInToken.Token, scenario.Store.Student.UserId, default);

        // Then check out.
        scenario.Clock.Now = scenario.Store.Activity.StartAt.AddHours(2);
        var freshOutToken = await scenario.QrAttendance.IssueQrTokenAsync(scenario.Store.Activity.Id, adminId, AttendanceVisitKind.CheckOut, default);
        var checkedOut = await scenario.QrAttendance.RedeemQrTokenAsync(freshOutToken.Token, scenario.Store.Student.UserId, default);
        Assert.Equal(AttendanceVisitKind.CheckOut, checkedOut.Mode);
        Assert.Equal(scenario.Clock.Now, checkedOut.RecordedAt);
        Assert.False(checkedOut.AlreadyRecorded);

        var attendance = Assert.Single(scenario.Store.Attendances);
        Assert.Equal(scenario.Store.Student.UserId, attendance.CheckedOutBy);
        Assert.Equal(scenario.Clock.Now, attendance.CheckedOutAt);
        Assert.True(attendance.CheckedInAt <= attendance.CheckedOutAt);

        // Repeated checkout is idempotent.
        var repeatOut = await scenario.QrAttendance.RedeemQrTokenAsync(freshOutToken.Token, scenario.Store.Student.UserId, default);
        Assert.True(repeatOut.AlreadyRecorded);
        Assert.Equal(checkedOut.RecordedAt, repeatOut.RecordedAt);
    }

    [Fact]
    public async Task StudentQrRedeem_RejectsUnregisteredCancelledCompletedExpiredAndTampered()
    {
        var scenario = new ApplicationScenario();
        var adminId = Guid.NewGuid();
        scenario.Clock.Now = scenario.Store.Activity.StartAt.AddMinutes(5);
        var issued = await scenario.QrAttendance.IssueQrTokenAsync(scenario.Store.Activity.Id, adminId, AttendanceVisitKind.CheckIn, default);

        // Unregistered student is rejected.
        var unregistered = await Assert.ThrowsAsync<AppException>(() =>
            scenario.QrAttendance.RedeemQrTokenAsync(issued.Token, scenario.Store.Student.UserId, default));
        Assert.Equal("NOT_REGISTERED", unregistered.Code);

        // Cancelled registration is also treated as not registered.
        scenario.Store.Registrations.Add(new LaborRegistration
        {
            ActivityId = scenario.Store.Activity.Id,
            StudentId = scenario.Store.Student.Id,
            Status = RegistrationStatus.Cancelled,
            RegisteredAt = scenario.Store.Activity.StartAt.AddDays(-2),
            CancelledAt = scenario.Store.Activity.StartAt.AddDays(-1)
        });
        var cancelled = await Assert.ThrowsAsync<AppException>(() =>
            scenario.QrAttendance.RedeemQrTokenAsync(issued.Token, scenario.Store.Student.UserId, default));
        Assert.Equal("NOT_REGISTERED", cancelled.Code);

        // Completed registration cannot be overwritten.
        scenario.Store.Registrations.Add(new LaborRegistration
        {
            ActivityId = scenario.Store.Activity.Id,
            StudentId = scenario.Store.Student.Id,
            Status = RegistrationStatus.Completed,
            RegisteredAt = scenario.Store.Activity.StartAt.AddDays(-1)
        });
        var completed = await Assert.ThrowsAsync<AppException>(() =>
            scenario.QrAttendance.RedeemQrTokenAsync(issued.Token, scenario.Store.Student.UserId, default));
        Assert.Equal("ATTENDANCE_LOCKED", completed.Code);

        // Tampered token is rejected.
        var tampered = await Assert.ThrowsAsync<AppException>(() =>
            scenario.QrAttendance.RedeemQrTokenAsync(issued.Token[..^1] + (issued.Token[^1] == '0' ? '1' : '0'),
                scenario.Store.Student.UserId, default));
        Assert.Equal("QR_TOKEN_INVALID", tampered.Code);

        // Expired token (> 1 bucket old) is rejected.
        scenario.Clock.Now = scenario.Clock.Now.AddSeconds(70);
        var expired = await Assert.ThrowsAsync<AppException>(() =>
            scenario.QrAttendance.RedeemQrTokenAsync(issued.Token, scenario.Store.Student.UserId, default));
        Assert.Equal("QR_TOKEN_EXPIRED", expired.Code);
    }

    [Fact]
    public void GeoDistance_ComputesAccurateHaversineMeters()
    {
        // Same point is 0m.
        Assert.Equal(0.0, GeoDistance.MetersBetween(10.0299337, 105.7706153, 10.0299337, 105.7706153), 6);

        // ~0.001 deg latitude is ~111.2m.
        var north111m = GeoDistance.MetersBetween(10.0299337, 105.7706153, 10.0309337, 105.7706153);
        Assert.InRange(north111m, 110.0, 112.5);

        // ~0.01 deg latitude is ~1112m.
        var north1km = GeoDistance.MetersBetween(10.0299337, 105.7706153, 10.0399337, 105.7706153);
        Assert.InRange(north1km, 1105.0, 1120.0);
    }

    [Fact]
    public async Task StudentQrGps_HandlesNotConfiguredUnavailableVerifiedAndOutOfRange()
    {
        var scenario = new ApplicationScenario();
        var adminId = Guid.NewGuid();
        scenario.Store.Registrations.Add(new LaborRegistration
        {
            ActivityId = scenario.Store.Activity.Id,
            StudentId = scenario.Store.Student.Id,
            Status = RegistrationStatus.Registered,
            RegisteredAt = scenario.Store.Activity.StartAt.AddDays(-1)
        });

        // 1) Activity without coordinates -> NotConfigured even if student sends coordinates.
        scenario.Clock.Now = scenario.Store.Activity.StartAt.AddMinutes(5);
        var token1 = await scenario.QrAttendance.IssueQrTokenAsync(scenario.Store.Activity.Id, adminId, AttendanceVisitKind.CheckIn, default);
        var notConfigured = await scenario.QrAttendance.RedeemQrTokenAsync(
            new QrCheckInInput(token1.Token, 10.0299337, 105.7706153, 15), scenario.Store.Student.UserId, default);
        Assert.Equal(LocationCheckStatus.NotConfigured, notConfigured.LocationStatus);
        Assert.Null(notConfigured.DistanceMeters);

        // Reset attendance to test configured activity scenarios.
        scenario.Store.Attendances.Clear();
        scenario.Store.Activity.Latitude = 10.0299337;
        scenario.Store.Activity.Longitude = 105.7706153;
        scenario.Store.Activity.AllowedRadiusMeters = 150;

        // 2) Configured activity, student has no GPS -> Unavailable (non-blocking).
        var unavailable = await scenario.QrAttendance.RedeemQrTokenAsync(
            new QrCheckInInput(token1.Token), scenario.Store.Student.UserId, default);
        Assert.Equal(LocationCheckStatus.Unavailable, unavailable.LocationStatus);
        Assert.Null(unavailable.DistanceMeters);
        var storedUnavailable = Assert.Single(scenario.Store.Attendances);
        Assert.Equal(LocationCheckStatus.Unavailable, storedUnavailable.CheckInLocationStatus);
        Assert.Null(storedUnavailable.CheckInLatitude);

        // 3) Configured activity, student within radius (~55m) -> Verified.
        scenario.Store.Attendances.Clear();
        var verified = await scenario.QrAttendance.RedeemQrTokenAsync(
            new QrCheckInInput(token1.Token, 10.0304337, 105.7706153, 12), scenario.Store.Student.UserId, default);
        Assert.Equal(LocationCheckStatus.Verified, verified.LocationStatus);
        Assert.NotNull(verified.DistanceMeters);
        Assert.InRange(verified.DistanceMeters!.Value, 50, 60);

        // 4) Configured activity, student outside radius (~333m) with large client accuracy (500m) -> STILL OutOfRange (no accuracy widening).
        scenario.Store.Attendances.Clear();
        var outOfRange = await scenario.QrAttendance.RedeemQrTokenAsync(
            new QrCheckInInput(token1.Token, 10.0329337, 105.7706153, 500), scenario.Store.Student.UserId, default);
        Assert.Equal(LocationCheckStatus.OutOfRange, outOfRange.LocationStatus);
        Assert.NotNull(outOfRange.DistanceMeters);
        Assert.InRange(outOfRange.DistanceMeters!.Value, 325, 340);
        var storedOut = Assert.Single(scenario.Store.Attendances);
        Assert.Equal(500, storedOut.CheckInAccuracyMeters);
        Assert.Equal(LocationCheckStatus.OutOfRange, storedOut.CheckInLocationStatus);
    }

    [Fact]
    public async Task StudentQrGps_CheckOutTracksGpsIndependentlyAndIdempotentRescanPreservesOriginalGps()
    {
        var scenario = new ApplicationScenario();
        var adminId = Guid.NewGuid();
        scenario.Store.Activity.Latitude = 10.0299337;
        scenario.Store.Activity.Longitude = 105.7706153;
        scenario.Store.Activity.AllowedRadiusMeters = 150;
        scenario.Store.Registrations.Add(new LaborRegistration
        {
            ActivityId = scenario.Store.Activity.Id,
            StudentId = scenario.Store.Student.Id,
            Status = RegistrationStatus.Registered,
            RegisteredAt = scenario.Store.Activity.StartAt.AddDays(-1)
        });

        // Initial check-in is OutOfRange (~333m).
        scenario.Clock.Now = scenario.Store.Activity.StartAt.AddMinutes(5);
        var inToken = await scenario.QrAttendance.IssueQrTokenAsync(scenario.Store.Activity.Id, adminId, AttendanceVisitKind.CheckIn, default);
        var firstIn = await scenario.QrAttendance.RedeemQrTokenAsync(
            new QrCheckInInput(inToken.Token, 10.0329337, 105.7706153, 25), scenario.Store.Student.UserId, default);
        Assert.False(firstIn.AlreadyRecorded);
        Assert.Equal(LocationCheckStatus.OutOfRange, firstIn.LocationStatus);

        // Idempotent re-scan from exact activity coordinates must NOT overwrite original OutOfRange GPS.
        scenario.Clock.Now = scenario.Store.Activity.StartAt.AddMinutes(10);
        var inToken2 = await scenario.QrAttendance.IssueQrTokenAsync(scenario.Store.Activity.Id, adminId, AttendanceVisitKind.CheckIn, default);
        var repeatIn = await scenario.QrAttendance.RedeemQrTokenAsync(
            new QrCheckInInput(inToken2.Token, 10.0299337, 105.7706153, 5), scenario.Store.Student.UserId, default);
        Assert.True(repeatIn.AlreadyRecorded);
        Assert.Equal(LocationCheckStatus.OutOfRange, repeatIn.LocationStatus);
        Assert.Equal(firstIn.DistanceMeters, repeatIn.DistanceMeters);

        // Independent Check-out from exact coordinates -> Verified.
        scenario.Clock.Now = scenario.Store.Activity.StartAt.AddHours(2);
        var outToken = await scenario.QrAttendance.IssueQrTokenAsync(scenario.Store.Activity.Id, adminId, AttendanceVisitKind.CheckOut, default);
        var firstOut = await scenario.QrAttendance.RedeemQrTokenAsync(
            new QrCheckInInput(outToken.Token, 10.0299337, 105.7706153, 8), scenario.Store.Student.UserId, default);
        Assert.False(firstOut.AlreadyRecorded);
        Assert.Equal(LocationCheckStatus.Verified, firstOut.LocationStatus);
        Assert.Equal(0.0, firstOut.DistanceMeters);

        // Idempotent Check-out re-scan from far away preserves original Verified GPS.
        var repeatOut = await scenario.QrAttendance.RedeemQrTokenAsync(
            new QrCheckInInput(outToken.Token, 10.0400000, 105.7706153, 10), scenario.Store.Student.UserId, default);
        Assert.True(repeatOut.AlreadyRecorded);
        Assert.Equal(LocationCheckStatus.Verified, repeatOut.LocationStatus);
        Assert.Equal(0.0, repeatOut.DistanceMeters);

        // Verify both Check-in and Check-out GPS are stored independently.
        var attendance = Assert.Single(scenario.Store.Attendances);
        Assert.Equal(LocationCheckStatus.OutOfRange, attendance.CheckInLocationStatus);
        Assert.Equal(LocationCheckStatus.Verified, attendance.CheckOutLocationStatus);
    }

    [Fact]
    public async Task StudentQrGps_AndActivityCoordinates_RejectInvalidCoordinateInputs()
    {
        var scenario = new ApplicationScenario();
        var adminId = Guid.NewGuid();
        scenario.Clock.Now = scenario.Store.Activity.StartAt.AddMinutes(5);
        var token = await scenario.QrAttendance.IssueQrTokenAsync(scenario.Store.Activity.Id, adminId, AttendanceVisitKind.CheckIn, default);

        // Unpaired latitude without longitude.
        var unpaired = await Assert.ThrowsAsync<AppException>(() =>
            scenario.QrAttendance.RedeemQrTokenAsync(new QrCheckInInput(token.Token, 10.0, null), scenario.Store.Student.UserId, default));
        Assert.Equal("VALIDATION_ERROR", unpaired.Code);
        Assert.Contains("longitude", unpaired.FieldErrors!.Keys);

        // Out-of-bounds latitude / longitude and negative accuracy.
        var outOfBounds = await Assert.ThrowsAsync<AppException>(() =>
            scenario.QrAttendance.RedeemQrTokenAsync(new QrCheckInInput(token.Token, 95.0, -181.0, -5.0), scenario.Store.Student.UserId, default));
        Assert.Equal("VALIDATION_ERROR", outOfBounds.Code);
        Assert.Contains("latitude", outOfBounds.FieldErrors!.Keys);
        Assert.Contains("longitude", outOfBounds.FieldErrors!.Keys);
        Assert.Contains("accuracyMeters", outOfBounds.FieldErrors!.Keys);

        // Non-finite coordinate.
        var nanCoord = await Assert.ThrowsAsync<AppException>(() =>
            scenario.QrAttendance.RedeemQrTokenAsync(new QrCheckInInput(token.Token, double.NaN, 105.7), scenario.Store.Student.UserId, default));
        Assert.Equal("VALIDATION_ERROR", nanCoord.Code);

        // Activity creation with coordinates defaults radius to 200m and validates bounds.
        var futureStart = scenario.Clock.Now.AddDays(2);
        var created = await scenario.Activities.CreateAsync(adminId, new ActivityInput(
            "GPS TEST DEMO", "Mô tả DEMO", "Khu A", futureStart, futureStart.AddHours(2), 2, 10,
            Latitude: 10.0299337, Longitude: 105.7706153), default);
        Assert.Equal(10.0299337, created.Latitude);
        Assert.Equal(105.7706153, created.Longitude);
        Assert.Equal(200, created.AllowedRadiusMeters);

        // Invalid radius (< 20 or > 5000) is rejected.
        var badRadius = await Assert.ThrowsAsync<AppException>(() => scenario.Activities.CreateAsync(adminId, new ActivityInput(
            "GPS BAD RADIUS DEMO", "Mô tả DEMO", "Khu A", futureStart, futureStart.AddHours(2), 2, 10,
            Latitude: 10.0299337, Longitude: 105.7706153, AllowedRadiusMeters: 10), default));
        Assert.Equal("VALIDATION_ERROR", badRadius.Code);
        Assert.Contains("allowedRadiusMeters", badRadius.FieldErrors!.Keys);
    }
}
