using System.Globalization;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Application.Features.Notifications;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;

namespace StudentLabor.Application.Features.ClassRequests;

public sealed record ClassRequestInput(string? Title, DateOnly? PreferredDate, ClassRequestSession? PreferredSession,
    WorkCategory? PreferredWork, string? AvailabilityNote, string? Note, Guid[]? MemberIds);
public sealed record ClassRequestDecisionInput(string? Reason);
public sealed record RepresentativeInput(bool IsClassRepresentative);
/// <summary>Activity the organizer settles on, plus who may self-register for the slots the class does not use.</summary>
public sealed record ClassRequestApprovalInput(ActivityInput? Activity, ClassSupplementScope? Supplement);

public sealed record ClassmateDto(Guid Id, string StudentCode, string FullName, string ClassName);
public sealed record RepresentativeStatus(bool IsClassRepresentative, string ClassName, string Faculty,
    int SubmitLeadHours, int ApproveLeadHours);
public sealed record ClassRequestSummary(Guid Id, string Title, string ClassName, string Faculty,
    string RepresentativeCode, string RepresentativeName, DateOnly PreferredDate, ClassRequestSession PreferredSession,
    WorkCategory? PreferredWork, ClassRequestStatus Status, int MemberCount, DateTimeOffset UpdatedAt,
    DateTimeOffset? SubmittedAt, Guid? ActivityId);
public sealed record ClassRequestMemberDto(Guid StudentId, string StudentCode, string FullName, string ClassName,
    string? EnrollmentCode, string? EnrollmentMessage, RegistrationStatus? RegistrationStatus,
    StudentGender? Gender = null);
public sealed record ClassRequestEventDto(ClassRequestAction Action, string ActorName, int MemberCount, string? Reason,
    DateTimeOffset At);
public sealed record ClassRequestDetail(ClassRequestSummary Summary, string? AvailabilityNote, string? Note,
    string? DecisionReason, DateTimeOffset PreferredStartAt, DateTimeOffset SubmitDeadline,
    IReadOnlyList<ClassRequestMemberDto> Members, IReadOnlyList<ClassRequestEventDto> Events,
    ActivityDto? Activity, int? OutsideClassCount, bool CanEdit, bool CanSubmit, ClassSupplementScope? Supplement = null);
public sealed record ClassRequestApproval(ClassRequestDetail Request, IReadOnlyList<AssignmentOutcome> Outcomes);

/// <summary>Owner of the request an activity was created from; used to tell the representative about changes.</summary>
public sealed record ClassRequestOwner(Guid RequestId, Guid RepresentativeUserId, string ClassName);

/// <summary>
/// DEMO values awaiting group approval (docs/03): a class submits at least 72 hours before the preferred
/// session, an organizer approves at least 48 hours before the activity starts, and the class priority window
/// lasts 12 hours from approval. Read from configuration.
/// </summary>
public sealed record ClassRequestPolicy(int SubmitLeadHours, int ApproveLeadHours, int PriorityHours = 12)
{
    public static readonly ClassRequestPolicy Default = new(72, 48, 12);
}

/// <summary>Lookup used by registration and activity flows without depending on the request service.</summary>
public interface IClassRequestActivityReader
{
    Task<ClassRequestOwner?> FindByActivityAsync(Guid activityId, CancellationToken ct);
}

public interface IClassRequestRepository : IClassRequestActivityReader
{
    Task<ClassRegistrationRequest?> FindAsync(Guid id, bool lockRow, CancellationToken ct);
    Task AddAsync(ClassRegistrationRequest request, CancellationToken ct);
    Task<IReadOnlyList<ClassRequestMember>> MembersAsync(Guid requestId, CancellationToken ct);
    Task AddMembersAsync(IEnumerable<ClassRequestMember> members, CancellationToken ct);
    Task RemoveMembersAsync(IEnumerable<ClassRequestMember> members, CancellationToken ct);
    Task AddEventAsync(ClassRequestEvent item, CancellationToken ct);
    /// <summary>Students of the class among the given ids, with their codes for enrollment.</summary>
    Task<IReadOnlyList<Student>> FindClassmatesAsync(string className, IReadOnlyCollection<Guid> ids, CancellationToken ct);
    Task<Page<ClassmateDto>> SearchClassmatesAsync(string className, string? search, int page, CancellationToken ct);
    Task<Page<ClassRequestSummary>> ListAsync(Guid? representativeStudentId, ClassRequestStatus? status, int page,
        CancellationToken ct);
    Task<ClassRequestSummary?> SummaryAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<ClassRequestMemberDto>> MemberDetailsAsync(Guid requestId, Guid? activityId, CancellationToken ct);
    Task<IReadOnlyList<ClassRequestEventDto>> EventsAsync(Guid requestId, CancellationToken ct);
    Task<int> CountOutsideClassAsync(Guid activityId, string className, CancellationToken ct);
    Task<Student?> LockStudentAsync(Guid studentId, CancellationToken ct);
    Task<Student?> FindRepresentativeAsync(string className, Guid exceptStudentId, CancellationToken ct);
    /// <summary>Saves a representative change; a concurrent grant in the same class becomes CLASS_REPRESENTATIVE_EXISTS.</summary>
    Task SaveRepresentativeAsync(CancellationToken ct);
    Task FlushAsync(CancellationToken ct);
}

public sealed class ClassRequestService(IClassRequestRepository repository, IdentityService identity,
    ActivityService activities, RegistrationService registrations, NotificationService notifications,
    ITransaction transaction, TimeProvider clock, ClassRequestPolicy policy)
{
    public const int MaxMembers = 200;
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");

    // Representative (student) side ---------------------------------------------------------------

    public async Task<RepresentativeStatus> StatusAsync(Guid userId, CancellationToken ct)
    {
        var student = await identity.RequireStudentAsync(userId, ct);
        return new(student.IsClassRepresentative, student.ClassName, student.Faculty, policy.SubmitLeadHours,
            policy.ApproveLeadHours);
    }

    public async Task<Page<ClassmateDto>> ClassmatesAsync(Guid userId, string? search, int page, CancellationToken ct)
    {
        if (search?.Length > 100) throw AppException.Invalid(new() { ["search"] = ["Tìm kiếm tối đa 100 ký tự."] });
        Page<ClassmateDto>.Offset(page);
        var student = await RequireRepresentativeAsync(userId, ct);
        return await repository.SearchClassmatesAsync(student.ClassName, search?.Trim(), page, ct);
    }

    /// <summary>A representative keeps read access to their own requests after the role is revoked.</summary>
    public async Task<Page<ClassRequestSummary>> MineAsync(Guid userId, ClassRequestStatus? status, int page,
        CancellationToken ct)
    {
        CheckStatus(status);
        var student = await identity.RequireStudentAsync(userId, ct);
        return await repository.ListAsync(student.Id, status, page, ct);
    }

    public async Task<ClassRequestDetail> GetMineAsync(Guid userId, Guid id, CancellationToken ct)
    {
        var student = await identity.RequireStudentAsync(userId, ct);
        var request = await RequireOwnedAsync(student.Id, id, false, ct);
        return await DetailAsync(request, student, ct);
    }

    public Task<ClassRequestDetail> CreateAsync(Guid userId, ClassRequestInput input, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            var student = await RequireRepresentativeAsync(userId, token);
            var data = Validate(input);
            var members = await RequireClassmatesAsync(student.ClassName, data.MemberIds, token);
            var now = clock.GetUtcNow();
            var request = new ClassRegistrationRequest
            {
                RepresentativeStudentId = student.Id,
                ClassName = student.ClassName,
                Faculty = student.Faculty,
                Title = data.Title,
                CreatedAt = now
            };
            Apply(request, data, now);
            await repository.AddAsync(request, token);
            await repository.AddMembersAsync(members.Select(x => new ClassRequestMember { RequestId = request.Id, StudentId = x }), token);
            await AddEventAsync(request.Id, ClassRequestAction.Created, userId, members.Count, null, now, token);
            await repository.FlushAsync(token);
            return await DetailAsync(request, student, token);
        }, ct);

    public Task<ClassRequestDetail> UpdateAsync(Guid userId, Guid id, ClassRequestInput input, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            var student = await RequireRepresentativeAsync(userId, token);
            var data = Validate(input);
            var request = await RequireOwnedAsync(student.Id, id, true, token);
            RequireEditable(request, student);
            var members = await RequireClassmatesAsync(request.ClassName, data.MemberIds, token);
            var now = clock.GetUtcNow();
            Apply(request, data, now);
            var current = await repository.MembersAsync(id, token);
            await repository.RemoveMembersAsync(current.Where(x => !members.Contains(x.StudentId)), token);
            var kept = current.Select(x => x.StudentId).ToHashSet();
            await repository.AddMembersAsync(members.Where(x => !kept.Contains(x))
                .Select(x => new ClassRequestMember { RequestId = id, StudentId = x }), token);
            await AddEventAsync(id, ClassRequestAction.Updated, userId, members.Count, null, now, token);
            await repository.FlushAsync(token);
            return await DetailAsync(request, student, token);
        }, ct);

    public Task<ClassRequestDetail> SubmitAsync(Guid userId, Guid id, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            var student = await RequireRepresentativeAsync(userId, token);
            var request = await RequireOwnedAsync(student.Id, id, true, token);
            RequireEditable(request, student);
            var members = await repository.MembersAsync(id, token);
            if (members.Count == 0)
                throw new AppException("CLASS_REQUEST_EMPTY", "Chọn ít nhất một thành viên trước khi gửi.");
            var now = clock.GetUtcNow();
            var deadline = SubmitDeadline(request);
            if (now > deadline)
                throw new AppException("CLASS_REQUEST_TOO_LATE",
                    $"Yêu cầu phải gửi trước buổi mong muốn ít nhất {policy.SubmitLeadHours} giờ (DEMO), " +
                    $"tức chậm nhất {Format(deadline)}. Hãy chọn ngày muộn hơn.");

            request.Status = ClassRequestStatus.Pending;
            request.SubmittedAt = now;
            request.UpdatedAt = now;
            request.DecisionReason = null;
            await AddEventAsync(id, ClassRequestAction.Submitted, userId, members.Count, null, now, token);
            await notifications.NotifyUserAsync(userId, NotificationType.ClassRequestSubmitted,
                "Đã gửi yêu cầu đăng ký theo lớp",
                $"Yêu cầu \"{request.Title}\" của lớp {request.ClassName} đã được gửi tới cán bộ. Chưa có suất nào được giữ.",
                "class-request", id, token);
            await notifications.NotifyAdminsAsync(NotificationType.ClassRequestSubmitted,
                "Yêu cầu đăng ký theo lớp mới",
                $"Lớp {request.ClassName} gửi yêu cầu \"{request.Title}\" với {members.Count} sinh viên, " +
                $"buổi mong muốn {SessionText(request.PreferredSession)} ngày {request.PreferredDate:dd/MM/yyyy}.",
                "class-request", id, token);
            await repository.FlushAsync(token);
            return await DetailAsync(request, student, token);
        }, ct);

    // Organizer side ------------------------------------------------------------------------------

    /// <summary>Drafts stay private to the representative.</summary>
    public Task<Page<ClassRequestSummary>> ListAsync(ClassRequestStatus? status, int page, CancellationToken ct)
    {
        CheckStatus(status);
        if (status == ClassRequestStatus.Draft)
            throw AppException.Invalid(new() { ["status"] = ["Bản nháp chỉ lớp phó xem được."] });
        return repository.ListAsync(null, status, page, ct);
    }

    public async Task<ClassRequestDetail> GetAsync(Guid id, CancellationToken ct) =>
        await DetailAsync(await RequireSubmittedAsync(id, false, ct), null, ct);

    public Task<ClassRequestDetail> RequestRevisionAsync(Guid adminId, Guid id, ClassRequestDecisionInput input,
        CancellationToken ct) => DecideAsync(adminId, id, input, ClassRequestStatus.NeedsRevision,
            ClassRequestAction.RevisionRequested, NotificationType.ClassRequestRevisionRequested,
            "Yêu cầu theo lớp cần chỉnh sửa", ct);

    public Task<ClassRequestDetail> RejectAsync(Guid adminId, Guid id, ClassRequestDecisionInput input,
        CancellationToken ct) => DecideAsync(adminId, id, input, ClassRequestStatus.Rejected,
            ClassRequestAction.Rejected, NotificationType.ClassRequestRejected, "Yêu cầu theo lớp bị từ chối", ct);

    /// <summary>
    /// Creates the activity and enrolls valid members in one transaction. The request row is locked first, so two
    /// organizers cannot create two activities; the unique activity id on the request backs this up.
    /// Every member is checked again by the shared assignment use case (eligibility, duplicates, schedule, capacity).
    /// </summary>
    public Task<ClassRequestApproval> ApproveAsync(Guid adminId, Guid id, ClassRequestApprovalInput approval,
        CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            var request = await RequireSubmittedAsync(id, true, token);
            if (request.Status == ClassRequestStatus.ActivityCreated)
                throw new AppException("CLASS_REQUEST_ALREADY_APPROVED", "Yêu cầu này đã được tạo đợt.");
            RequirePending(request);

            var members = await repository.MembersAsync(id, token);
            var now = clock.GetUtcNow();
            var input = approval.Activity ?? throw AppException.Invalid(new() { ["activity"] = ["Nhập thông tin đợt."] });
            var supplement = approval.Supplement ?? ClassSupplementScope.None;
            var validation = new InputValidation();
            if (!Enum.IsDefined(supplement))
                validation.Add("supplement", "Chọn cách bổ sung suất trống hợp lệ.");
            if (input.StartAt is { } start && start - now < TimeSpan.FromHours(policy.ApproveLeadHours))
                validation.Add("startAt", $"Đợt theo lớp phải được duyệt trước giờ bắt đầu ít nhất {policy.ApproveLeadHours} giờ (DEMO).");
            if (input.Capacity > 0 && input.Capacity < members.Count)
                validation.Add("capacity", $"Sức chứa thấp hơn danh sách {members.Count} người. Hãy trả lại lớp để thống nhất.");
            var priority = supplement == ClassSupplementScope.ClassPriorityThenSchool && policy.PriorityHours > 0
                ? new ClassPriorityWindow(request.ClassName, now.AddHours(policy.PriorityHours))
                : null;
            if (priority is not null && input.RegistrationDeadline <= priority.Until)
                validation.Add("registrationDeadline",
                    $"Hạn tự đăng ký phải sau khi hết {policy.PriorityHours} giờ ưu tiên lớp (DEMO).");
            if (priority is not null && input.StartAt <= priority.Until)
                validation.Add("startAt", $"Đợt phải bắt đầu sau khi hết {policy.PriorityHours} giờ ưu tiên lớp (DEMO).");
            validation.Check();

            var students = await repository.FindClassmatesAsync(request.ClassName,
                members.Select(x => x.StudentId).ToArray(), token);
            if (input.GenderEligibility is { } targetGender && targetGender != GenderEligibility.All &&
                Enum.IsDefined(targetGender))
            {
                var mismatchCount = students.Count(student =>
                    RegistrationRules.GenderBlock(targetGender, student.Gender) is not null);
                if (mismatchCount > 0)
                {
                    var label = targetGender == GenderEligibility.MaleOnly ? "Chỉ nam" : "Chỉ nữ";
                    throw new AppException("CLASS_REQUEST_GENDER_MISMATCH",
                        $"Có {mismatchCount} thành viên trong danh sách không đáp ứng điều kiện giới tính ({label}). " +
                        "Hãy điều chỉnh đối tượng tham gia hoặc trả lại lớp phó trước khi duyệt.");
                }
            }

            var created = await activities.CreateAsync(adminId, SupplementRules(input, supplement, request), token, priority);
            await repository.FlushAsync(token);
            var activity = await activities.TransitionAsync(created.Id, ActivityStatus.Open, token);

            var codes = students.ToDictionary(x => x.StudentCode, x => x.Id);
            IReadOnlyList<AssignmentOutcome> outcomes = codes.Count == 0 ? [] : await registrations.AssignAsync(adminId,
                activity.Id, new AssignRegistrationsInput(codes.Keys.ToArray()), token, EnrollmentNotice(request, activity));
            var byStudent = outcomes.Where(x => codes.ContainsKey(x.StudentCode))
                .ToDictionary(x => codes[x.StudentCode]);
            foreach (var member in members)
                member.EnrollmentCode = byStudent.TryGetValue(member.StudentId, out var outcome)
                    ? outcome.Code ?? ClassRequestMember.Enrolled
                    // The member changed class after submitting; the request only covers its own class.
                    : "PARTICIPANT_NOT_ELIGIBLE";

            var enrolled = members.Count(x => x.EnrollmentCode == ClassRequestMember.Enrolled);
            request.Status = ClassRequestStatus.ActivityCreated;
            request.ActivityId = activity.Id;
            request.Supplement = supplement;
            request.DecidedAt = now;
            request.DecidedBy = adminId;
            request.UpdatedAt = now;
            await AddEventAsync(id, ClassRequestAction.Approved, adminId, enrolled, null, now, token);
            await NotifyRepresentativeAsync(request, NotificationType.ClassRequestApproved, "Yêu cầu theo lớp đã được tạo đợt",
                $"Cán bộ đã tạo đợt \"{activity.Title}\" từ yêu cầu \"{request.Title}\". " +
                $"Ghi danh {enrolled}/{members.Count} bạn; xem lý do từng trường hợp trong yêu cầu.", token);
            await repository.FlushAsync(token);
            return new ClassRequestApproval(await DetailAsync(request, null, token), outcomes);
        }, ct);

    public Task<StudentDto> SetRepresentativeAsync(Guid id, RepresentativeInput input, CancellationToken ct) =>
        transaction.RunAsync(async token =>
        {
            var student = await repository.LockStudentAsync(id, token)
                ?? throw AppException.Missing("STUDENT_NOT_FOUND", "Không tìm thấy sinh viên.");
            if (student.IsClassRepresentative == input.IsClassRepresentative) return await identity.FindAsync(id, token);
            if (input.IsClassRepresentative && student.LockedAt is not null)
                throw RegistrationRules.Error("STUDENT_LOCKED");
            if (input.IsClassRepresentative &&
                await repository.FindRepresentativeAsync(student.ClassName, student.Id, token) is { } current)
                throw new AppException("CLASS_REPRESENTATIVE_EXISTS",
                    $"Lớp {student.ClassName} đã có lớp phó {current.FullName} ({current.StudentCode}). Hãy thu hồi quyền trước.");

            student.IsClassRepresentative = input.IsClassRepresentative;
            student.UpdatedAt = clock.GetUtcNow();
            await repository.SaveRepresentativeAsync(token);
            await notifications.NotifyStudentsAsync([student.Id], NotificationType.ClassRepresentativeChanged,
                input.IsClassRepresentative ? "Bạn được cấp quyền lớp phó" : "Quyền lớp phó đã được thu hồi",
                input.IsClassRepresentative
                    ? $"Bạn có thể lập yêu cầu đăng ký theo lớp cho lớp {student.ClassName}."
                    : "Bạn vẫn xem được các yêu cầu đã lập nhưng không sửa hoặc gửi mới.",
                null, null, token);
            return await identity.FindAsync(id, token);
        }, ct);

    // Shared ---------------------------------------------------------------------------------------

    private async Task<ClassRequestDetail> DecideAsync(Guid adminId, Guid id, ClassRequestDecisionInput input,
        ClassRequestStatus target, ClassRequestAction action, NotificationType type, string title, CancellationToken ct)
    {
        var validation = new InputValidation();
        var reason = validation.Required(input.Reason, 1000, "reason");
        validation.Check();
        return await transaction.RunAsync(async token =>
        {
            var request = await RequireSubmittedAsync(id, true, token);
            RequirePending(request);
            var now = clock.GetUtcNow();
            request.Status = target;
            request.DecisionReason = reason;
            request.DecidedAt = now;
            request.DecidedBy = adminId;
            request.UpdatedAt = now;
            var members = await repository.MembersAsync(id, token);
            await AddEventAsync(id, action, adminId, members.Count, reason, now, token);
            await NotifyRepresentativeAsync(request, type, title, $"Yêu cầu \"{request.Title}\": {reason}", token);
            await repository.FlushAsync(token);
            return await DetailAsync(request, null, token);
        }, ct);
    }

    private async Task<ClassRequestDetail> DetailAsync(ClassRegistrationRequest request, Student? viewer, CancellationToken ct)
    {
        var summary = await repository.SummaryAsync(request.Id, ct)
            ?? throw AppException.Missing("CLASS_REQUEST_NOT_FOUND", "Không tìm thấy yêu cầu.");
        var members = (await repository.MemberDetailsAsync(request.Id, request.ActivityId, ct))
            .Select(x => x with { EnrollmentMessage = EnrollmentMessage(x.EnrollmentCode) }).ToArray();
        var events = await repository.EventsAsync(request.Id, ct);
        ActivityDto? activity = null;
        int? outside = null;
        if (request.ActivityId is { } activityId)
        {
            activity = await activities.GetAsync(activityId, false, ct);
            outside = await repository.CountOutsideClassAsync(activityId, request.ClassName, ct);
        }
        var editable = viewer is { IsClassRepresentative: true } && viewer.ClassName == request.ClassName && request.IsEditable;
        var deadline = SubmitDeadline(request);
        return new(summary, request.AvailabilityNote, request.Note, request.DecisionReason, request.PreferredStartAt,
            deadline, members, events, activity, outside, editable,
            editable && members.Length > 0 && clock.GetUtcNow() <= deadline, request.Supplement);
    }

    /// <summary>
    /// Maps the supplementary scope onto the activity's own enrollment rules, so free and returned slots go through
    /// the same self-registration checks (open, deadline, capacity, eligibility) as any other activity.
    /// </summary>
    private static ActivityInput SupplementRules(ActivityInput input, ClassSupplementScope supplement,
        ClassRegistrationRequest request) => supplement switch
    {
        ClassSupplementScope.None => input with
        {
            EnrollmentMode = EnrollmentMode.Assigned, EligibleFaculty = null, EligibleClassName = null,
            RegistrationDeadline = null
        },
        ClassSupplementScope.SameClass => input with
            { EnrollmentMode = EnrollmentMode.Mixed, EligibleFaculty = request.Faculty, EligibleClassName = request.ClassName },
        ClassSupplementScope.SameFaculty => input with
            { EnrollmentMode = EnrollmentMode.Mixed, EligibleFaculty = request.Faculty, EligibleClassName = null },
        _ => input with { EnrollmentMode = EnrollmentMode.Mixed, EligibleFaculty = null, EligibleClassName = null }
    };

    private DateTimeOffset SubmitDeadline(ClassRegistrationRequest request) =>
        request.PreferredStartAt.AddHours(-policy.SubmitLeadHours);

    private async Task<Student> RequireRepresentativeAsync(Guid userId, CancellationToken ct)
    {
        var student = await identity.RequireStudentAsync(userId, ct);
        if (!student.IsClassRepresentative)
            throw new AppException("NOT_CLASS_REPRESENTATIVE", "Chỉ lớp phó được cán bộ cấp quyền mới lập yêu cầu theo lớp.", 403);
        return student;
    }

    private async Task<ClassRegistrationRequest> RequireOwnedAsync(Guid studentId, Guid id, bool lockRow, CancellationToken ct)
    {
        var request = await repository.FindAsync(id, lockRow, ct);
        if (request is null || request.RepresentativeStudentId != studentId)
            throw AppException.Missing("CLASS_REQUEST_NOT_FOUND", "Không tìm thấy yêu cầu.");
        return request;
    }

    private async Task<ClassRegistrationRequest> RequireSubmittedAsync(Guid id, bool lockRow, CancellationToken ct)
    {
        var request = await repository.FindAsync(id, lockRow, ct);
        if (request is null || request.Status == ClassRequestStatus.Draft)
            throw AppException.Missing("CLASS_REQUEST_NOT_FOUND", "Không tìm thấy yêu cầu.");
        return request;
    }

    private static void RequireEditable(ClassRegistrationRequest request, Student student)
    {
        if (student.ClassName != request.ClassName) throw AppException.Forbidden();
        if (!request.IsEditable)
            throw new AppException("CLASS_REQUEST_LOCKED", "Chỉ sửa hoặc gửi được bản nháp và yêu cầu cần chỉnh sửa.");
    }

    private static void RequirePending(ClassRegistrationRequest request)
    {
        if (request.Status != ClassRequestStatus.Pending)
            throw new AppException("CLASS_REQUEST_NOT_PENDING", "Yêu cầu không còn ở trạng thái chờ duyệt.");
    }

    private async Task<HashSet<Guid>> RequireClassmatesAsync(string className, Guid[] ids, CancellationToken ct)
    {
        var found = await repository.FindClassmatesAsync(className, ids, ct);
        if (found.Count != ids.Length)
            throw AppException.Invalid(new() { ["memberIds"] = [$"Chỉ chọn được sinh viên thuộc lớp {className}."] });
        if (found.Where(x => x.LockedAt is not null).Select(x => x.StudentCode).ToArray() is { Length: > 0 } locked)
            throw AppException.Invalid(new() { ["memberIds"] = [$"Tài khoản đang bị khóa, hãy bỏ chọn: {string.Join(", ", locked)}."] });
        return found.Select(x => x.Id).ToHashSet();
    }

    private sealed record ValidInput(string Title, DateOnly PreferredDate, ClassRequestSession Session,
        WorkCategory? Work, string? Availability, string? Note, Guid[] MemberIds);

    private ValidInput Validate(ClassRequestInput input)
    {
        var validation = new InputValidation();
        var title = validation.Required(input.Title, 200, "title");
        if (input.PreferredDate is not { } date || date.Year is < 2000 or > 2099)
            validation.Add("preferredDate", "Chọn ngày mong muốn hợp lệ.");
        else if (date <= DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(LaborCalendar.LocalOffset).DateTime))
            validation.Add("preferredDate", "Ngày mong muốn phải sau hôm nay.");
        if (input.PreferredSession is not { } session || !Enum.IsDefined(session))
            validation.Add("preferredSession", "Chọn buổi sáng hoặc buổi chiều.");
        if (input.PreferredWork is { } work && !Enum.IsDefined(work))
            validation.Add("preferredWork", "Chọn công việc hợp lệ hoặc để linh hoạt.");
        var availability = Optional(input.AvailabilityNote, 500, "availabilityNote", validation);
        var note = Optional(input.Note, 1000, "note", validation);
        var ids = (input.MemberIds ?? []).Distinct().ToArray();
        if (ids.Length > MaxMembers || ids.Contains(Guid.Empty))
            validation.Add("memberIds", $"Chọn tối đa {MaxMembers} sinh viên hợp lệ.");
        validation.Check();
        return new(title, input.PreferredDate!.Value, input.PreferredSession!.Value, input.PreferredWork, availability,
            note, ids);
    }

    private static string? Optional(string? value, int max, string field, InputValidation validation)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return validation.Required(value, max, field);
    }

    private static void Apply(ClassRegistrationRequest request, ValidInput data, DateTimeOffset now)
    {
        request.Title = data.Title;
        request.PreferredDate = data.PreferredDate;
        request.PreferredSession = data.Session;
        request.PreferredWork = data.Work;
        request.AvailabilityNote = data.Availability;
        request.Note = data.Note;
        request.UpdatedAt = now;
    }

    private static void CheckStatus(ClassRequestStatus? status)
    {
        if (status is { } value && !Enum.IsDefined(value))
            throw AppException.Invalid(new() { ["status"] = ["Trạng thái không hợp lệ."] });
    }

    private Task AddEventAsync(Guid requestId, ClassRequestAction action, Guid actor, int count, string? reason,
        DateTimeOffset now, CancellationToken ct) =>
        repository.AddEventAsync(new ClassRequestEvent
        {
            RequestId = requestId, Action = action, ActorUserId = actor, MemberCount = count, Reason = reason, At = now
        }, ct);

    private Task NotifyRepresentativeAsync(ClassRegistrationRequest request, NotificationType type, string title,
        string message, CancellationToken ct) =>
        notifications.NotifyStudentsAsync([request.RepresentativeStudentId], type, title, message, "class-request",
            request.Id, ct);

    private static AssignmentNotice EnrollmentNotice(ClassRegistrationRequest request, ActivityDto activity)
    {
        var start = activity.StartAt.ToOffset(LaborCalendar.LocalOffset);
        var end = activity.EndAt.ToOffset(LaborCalendar.LocalOffset);
        var credit = activity.CreditSessions is { } sessions ? $" Mức công nhận là {sessions} buổi nếu hoàn thành đầy đủ." : "";
        return new AssignmentNotice("Bạn được ghi danh cùng lớp",
            $"Bạn đã được ghi danh cùng lớp {request.ClassName} vào đợt \"{activity.Title}\" tại {activity.Location}, " +
            $"từ {start:HH:mm} đến {end:HH:mm} ngày {start:dd/MM/yyyy}.{credit} Nếu không thể tham gia, bạn có thể tự hủy " +
            $"chậm nhất lúc {Format(LaborActivity.SelfCancellationDeadlineFor(activity.StartAt))}.");
    }

    private static string? EnrollmentMessage(string? code) => code switch
    {
        null => null,
        ClassRequestMember.Enrolled => "Đã ghi danh",
        "STUDENT_NOT_FOUND" => "Không tìm thấy sinh viên",
        _ => TryRuleMessage(code)
    };

    private static string TryRuleMessage(string code)
    {
        try { return RegistrationRules.ErrorForStaff(code).Message; }
        catch (ArgumentOutOfRangeException) { return "Không ghi danh được"; }
    }

    private static string SessionText(ClassRequestSession session) =>
        session == ClassRequestSession.Afternoon ? "buổi chiều" : "buổi sáng";

    private static string Format(DateTimeOffset value) =>
        value.ToOffset(LaborCalendar.LocalOffset).ToString("HH:mm 'ngày' dd/MM/yyyy", Vietnamese);
}
