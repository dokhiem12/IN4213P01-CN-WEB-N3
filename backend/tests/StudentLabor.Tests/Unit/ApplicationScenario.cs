using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.AI;
using StudentLabor.Application.Features.Completion;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Application.Features.Registrations;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.Authentication;

namespace StudentLabor.Tests.Unit;

// Typed fake ports for Application unit tests only. No EF, DB, HTTP or provider calls.
// Pass-through transactions do not simulate rollback/locking/concurrency; those
// guarantees remain covered separately by real PostgreSQL integration tests.
internal sealed class ApplicationScenario
{
    public ControlledClock Clock { get; } = new();
    public MemoryPorts Store { get; } = new();
    public UnitAiProvider Provider { get; } = new();
    public UnitDiagnostics Diagnostics { get; } = new();
    public AiSettings Settings { get; set; } = new(true, "test-embedding", 3, 5, .45, 5, 1, 4, 4000);
    public IdentityService Identity { get; }
    public ActivityService Activities { get; }
    public RegistrationService Registrations { get; }
    public ParticipationService Participation { get; }
    public QrAttendanceService QrAttendance { get; }
    public CompletionService Completion { get; }
    public AiActions Actions => new(Store, Registrations, Store, Clock, Settings);
    public KnowledgeService Knowledge => new(Provider, Store, Settings);
    public ChatService Chat => new(Store, Provider, new(Activities, Registrations, Actions, Knowledge),
        Actions, Diagnostics, Identity, Settings, Clock);

    public ApplicationScenario(int? demoRequiredSessions = null)
    {
        Identity = new(Store, Store, new UnusedIdentityAdapter(), new UnusedIdentityAdapter(), Clock);
        Activities = new(Store, Store, Clock);
        Completion = new(Store, Store, Identity, Store, Clock, new(demoRequiredSessions));
        Registrations = new(Activities, Store, Store, Store, Identity, Store, Clock, Completion);
        Participation = new(Activities, Store, Store, Store, Clock);
        QrAttendance = new(Activities, Store, Identity, Store,
            new QrTokenSigner("unit-test-jwt-signing-key-32-bytes-minimum-value"), Clock);
    }
}

internal sealed class MemoryPorts : IIdentityRepository, IActivityRepository, IRegistrationRepository,
    ILaborResultsReader, ITransaction, IAiRepository, IKnowledgeRepository, ICompletionRepository
{
    public Student Student { get; } = new() { UserId = Guid.NewGuid(), StudentCode = "UNIT-DEMO", FullName = "UNIT DEMO", ClassName = "UNIT", Faculty = "DEMO" };
    public LaborActivity Activity { get; } = new() { Title = "UNIT DEMO", Description = "UNIT DEMO", Location = "DEMO",
        StartAt = new(2030, 1, 2, 1, 0, 0, TimeSpan.Zero), EndAt = new(2030, 1, 2, 4, 0, 0, TimeSpan.Zero),
        Capacity = 2, CreditSessions = 3, Status = ActivityStatus.Open };
    public List<LaborRegistration> Registrations { get; } = [];
    public List<LaborActivity> ExtraActivities { get; } = [];
    public List<Attendance> Attendances { get; } = [];
    public List<LaborResult> Results { get; } = [];
    public List<ParticipationReview> Reviews { get; } = [];
    public List<PendingAction> Actions { get; } = [];
    public List<Conversation> Conversations { get; } = [];
    public List<ChatTurn> Turns { get; } = [];
    public List<string> LockOrder { get; } = [];
    public bool StudentLockSucceeds { get; set; } = true;
    public bool Conflict { get; set; }
    public KnowledgeIndex? PublishedIndex { get; private set; }
    public List<EmbeddedPiece> PublishedPieces { get; private set; } = [];
    public IReadOnlyList<KnowledgeHit> SearchHits { get; set; } = [];
    public int PublishCalls { get; private set; }

    public Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct) => operation(ct);
    public Task<UserAccount?> FindAccountAsync(string username, CancellationToken ct) => throw Unused();
    public Task<UserAccount?> FindAccountAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(id == Student.UserId ? new UserAccount
        {
            Id = id, Role = UserRole.Student, Username = "unit.demo", PasswordHash = "unused"
        } : null);
    public Task<UserAccount?> FindTrackedAccountAsync(Guid id, CancellationToken ct) => FindAccountAsync(id, ct);
    public Task<Student?> FindStudentByUserAsync(Guid userId, CancellationToken ct) => Task.FromResult(userId == Student.UserId ? Student : null);
    public Task<Student?> FindStudentAsync(Guid id, CancellationToken ct) => Task.FromResult(id == Student.Id ? Student : null);
    public Task<Page<StudentDto>> ListStudentsAsync(string? search, int page, CancellationToken ct) => throw Unused();
    public Task AddStudentAsync(UserAccount account, Student student, CancellationToken ct) => throw Unused();
    public Task SaveStudentAsync(CancellationToken ct) => Task.CompletedTask;
    public Task<LaborActivity?> FindActivityAsync(Guid id, bool lockRow, CancellationToken ct)
    {
        if (lockRow) LockOrder.Add("activity");
        return Task.FromResult(id == Activity.Id ? Activity : ExtraActivities.FirstOrDefault(x => x.Id == id));
    }
    public Task<Page<ActivityDto>> ListActivitiesAsync(ActivityFilter filter, bool publishedOnly, bool availableOnly,
        DateTimeOffset now, DateTimeOffset? from, DateTimeOffset? to, Guid? eligibleStudentId, CancellationToken ct,
        StudentViewerContext? viewer = null) =>
        Task.FromResult(new Page<ActivityDto>([ActivityService.Describe(Activity, Registrations.Count, now, viewer)], 1, false));
    public List<LaborActivity> AddedActivities { get; } = [];
    public Task AddActivityAsync(LaborActivity activity, CancellationToken ct) { AddedActivities.Add(activity); return Task.CompletedTask; }
    public Task<int> CountRegistrationsAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Registrations.Count(x => x.ActivityId == id && x.Status != RegistrationStatus.Cancelled));
    public Task<bool> HasRegistrationHistoryAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Registrations.Any(x => x.ActivityId == id));
    public Task<bool> IsEligibleAsync(Guid activityId, Guid studentId, CancellationToken ct)
    {
        var activity = activityId == Activity.Id ? Activity : ExtraActivities.First(x => x.Id == activityId);
        var student = studentId == Student.Id ? Student : ExtraStudents.First(x => x.Id == studentId);
        return Task.FromResult(
            (activity.EligibleFaculty == null || string.Equals(activity.EligibleFaculty, student.Faculty, StringComparison.OrdinalIgnoreCase)) &&
            (activity.EligibleClassName == null || string.Equals(activity.EligibleClassName, student.ClassName, StringComparison.OrdinalIgnoreCase)) &&
            RegistrationRules.GenderBlock(activity.GenderEligibility, student.Gender) is null);
    }
    public Task<int> CountUnresolvedAsync(Guid id, CancellationToken ct) => Task.FromResult(Registrations.Count(x => x.ActivityId == id && x.Status == RegistrationStatus.Registered));
    public Task CancelRegistrationsAsync(Guid activityId, DateTimeOffset cancelledAt, CancellationToken ct) => throw Unused();
    public Task<OpenActivityCounts> CountOpenAsync(DateTimeOffset now, CancellationToken ct)
    {
        var open = ExtraActivities.Prepend(Activity).Where(activity =>
            activity.Status == ActivityStatus.Open && activity.StartAt > now).ToList();
        return Task.FromResult(new OpenActivityCounts(open.Count,
            open.Count(activity => Registrations.Count(item => item.ActivityId == activity.Id) < activity.Capacity)));
    }
    public Task ApplySessionsToLegacyResultsAsync(Guid activityId, int sessions, CancellationToken ct) => throw Unused();
    public List<Student> ExtraStudents { get; } = [];
    public Task<bool> LockStudentAsync(Guid id, CancellationToken ct) { LockOrder.Add("student"); return Task.FromResult(StudentLockSucceeds); }
    public Task<IReadOnlyList<Student>> LockStudentsByCodesAsync(string[] codes, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Student>>(ExtraStudents.Prepend(Student).Where(x => codes.Contains(x.StudentCode)).ToArray());
    public Task<bool> AlreadyRegisteredAsync(Guid activityId, Guid studentId, CancellationToken ct) =>
        Task.FromResult(Registrations.Any(x => x.ActivityId == activityId && x.StudentId == studentId &&
            x.Status != RegistrationStatus.Cancelled));
    public Task<bool> HasCancellationNoticeAsync(Guid activityId, Guid studentId, CancellationToken ct) => throw Unused();
    public Task<bool> ScheduleConflictAsync(Guid studentId, DateTimeOffset start, DateTimeOffset end, DateTimeOffset now, CancellationToken ct) => Task.FromResult(Conflict);
    public Task AddRegistrationAsync(LaborRegistration item, CancellationToken ct) { Registrations.Add(item); return Task.CompletedTask; }
    public Task<bool> StudentExistsAsync(Guid studentId, CancellationToken ct) => Task.FromResult(studentId == Student.Id);
    public Task<Page<HistoryItem>> HistoryAsync(Guid studentId, RegistrationStatus? status, int page,
        DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct) =>
        Task.FromResult(PageOf(History(studentId).Where(x => (status == null || x.Status == status) &&
            (from == null || x.EndAt > from) && (to == null || x.StartAt < to)), page));
    public Task<Page<HistoryItem>> ReviewedHistoryAsync(Guid studentId, int page, CancellationToken ct) =>
        Task.FromResult(PageOf(History(studentId).Where(x => x.Review != null), page));
    public Task<ReviewSummary> ReviewSummaryAsync(Guid studentId, CancellationToken ct)
    {
        var ratings = History(studentId).Where(x => x.Review != null).Select(x => (decimal)x.Review!.Rating).ToArray();
        return Task.FromResult(new ReviewSummary(ratings.Length, ratings.Length == 0 ? null : ratings.Average()));
    }
    private static Page<HistoryItem> PageOf(IEnumerable<HistoryItem> rows, int page) =>
        Page<HistoryItem>.From(rows.OrderByDescending(x => x.StartAt).ThenBy(x => x.Id)
            .Skip(Page<HistoryItem>.Offset(page)).Take(Page<HistoryItem>.Size + 1).ToList(), page);
    private IEnumerable<HistoryItem> History(Guid studentId) =>
        from registration in Registrations
        where registration.StudentId == studentId
        let activity = ExtraActivities.Prepend(Activity).Single(x => x.Id == registration.ActivityId)
        let attendance = Attendances.SingleOrDefault(x => x.RegistrationId == registration.Id)
        let review = Reviews.SingleOrDefault(x => x.RegistrationId == registration.Id)
        select new HistoryItem
        {
            Id = registration.Id, ActivityId = activity.Id, Title = activity.Title, Location = activity.Location,
            StartAt = activity.StartAt, EndAt = activity.EndAt, Status = registration.Status,
            CheckedInAt = attendance?.CheckedInAt,
            Review = review == null ? null : new ParticipationReviewDto(review.Rating, review.Comment, review.ReviewedAt)
        };
    public Task<Page<ActivityRegistration>> ActivityRegistrationsAsync(Guid activityId, int page, DateTimeOffset? checkedInAfter, CancellationToken ct) => throw Unused();
    public Task<LaborRegistration?> FindRegistrationAsync(Guid activityId, Guid id, CancellationToken ct) =>
        Task.FromResult(Registrations.SingleOrDefault(x => x.ActivityId == activityId && x.Id == id));
    public Task<LaborRegistration?> FindActiveRegistrationAsync(Guid activityId, Guid studentId, CancellationToken ct) =>
        Task.FromResult(Registrations.SingleOrDefault(x => x.ActivityId == activityId && x.StudentId == studentId &&
            x.Status != RegistrationStatus.Cancelled));
    public Task<Attendance?> FindAttendanceAsync(Guid id, CancellationToken ct) => Task.FromResult(Attendances.SingleOrDefault(x => x.RegistrationId == id));
    public Task<bool> WasRemovedAsync(Guid activityId, Guid studentId, CancellationToken ct) =>
        Task.FromResult(Registrations.LastOrDefault(x => x.ActivityId == activityId && x.StudentId == studentId)?.RemovedBy != null);
    public Task<IReadOnlyList<LaborRegistration>> FindPresentWithoutResultAsync(Guid activityId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<LaborRegistration>>(Registrations.Where(x => x.ActivityId == activityId &&
            x.Status == RegistrationStatus.Registered &&
            Attendances.Any(a => a.RegistrationId == x.Id && a.Status == AttendanceStatus.Present) &&
            Results.All(r => r.RegistrationId != x.Id)).ToArray());
    public Task<Guid?> FindRegistrationStudentAsync(Guid activityId, Guid registrationId, CancellationToken ct) =>
        Task.FromResult(Registrations.SingleOrDefault(x => x.ActivityId == activityId && x.Id == registrationId)?.StudentId);
    public Task RemoveAttendanceAsync(Attendance item, CancellationToken ct) { Attendances.Remove(item); return Task.CompletedTask; }
    public Task<IReadOnlyList<LaborRegistration>> FindUnrecordedRegistrationsAsync(Guid activityId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<LaborRegistration>>(Registrations.Where(x => x.ActivityId == activityId &&
            x.Status == RegistrationStatus.Registered && Attendances.All(a => a.RegistrationId != x.Id)).ToArray());
    public Task<LaborResult?> FindResultAsync(Guid id, CancellationToken ct) => Task.FromResult(Results.SingleOrDefault(x => x.RegistrationId == id));
    public Task AddAttendanceAsync(Attendance item, CancellationToken ct) { Attendances.Add(item); return Task.CompletedTask; }
    public Task AddResultAsync(LaborResult item, CancellationToken ct) { Results.Add(item); return Task.CompletedTask; }
    public List<SessionCreditEntry> Credits { get; } = [];
    public Task AddCreditAsync(SessionCreditEntry item, CancellationToken ct) { Credits.Add(item); return Task.CompletedTask; }
    public Task<LaborTotals> GetTotalsAsync(Guid id, CancellationToken ct) => Task.FromResult(new LaborTotals(
        Results.Where(x => x.RecognizedSessions is null).Sum(x => x.RecognizedHours) ?? 0,
        Results.Count(x => x.RecognizedSessions != 0), Credits.Where(x => x.StudentId == id).Sum(x => x.Sessions)));
    public Task<IReadOnlyList<LaborRegistration>> FindRegistrationsAsync(Guid activityId, IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<LaborRegistration>>(Registrations.Where(x => x.ActivityId == activityId && ids.Contains(x.Id)).ToArray());
    public Task<IReadOnlyList<LaborRegistration>> FindByWorkAreaAsync(Guid activityId, string workArea, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<LaborRegistration>>(Registrations.Where(x => x.ActivityId == activityId &&
            x.WorkArea == workArea && x.Status != RegistrationStatus.Cancelled).ToArray());
    public Task<IReadOnlyList<(LaborRegistration Registration, LaborResult Result)>> FindWeatherResultsAsync(Guid activityId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<(LaborRegistration, LaborResult)>>((from registration in Registrations
            join result in Results on registration.Id equals result.RegistrationId
            where registration.ActivityId == activityId && result.ByWeather select (registration, result)).ToArray());
    public Task<bool> AnyActiveCertificateAsync(IReadOnlyCollection<Guid> studentIds, CancellationToken ct) =>
        Task.FromResult(Certificates.Any(x => studentIds.Contains(x.StudentId) && x.RevokedAt == null));
    public Task RemoveResultAsync(LaborResult item, CancellationToken ct) { Results.Remove(item); return Task.CompletedTask; }
    public Task RemoveCreditAsync(CreditSourceKind kind, Guid sourceId, CancellationToken ct)
    { Credits.RemoveAll(x => x.SourceKind == kind && x.SourceId == sourceId); return Task.CompletedTask; }
    public Task FlushAsync(CancellationToken ct) => Task.CompletedTask;
    public List<LaborReductionDecision> ReductionDecisions { get; } = [];
    public Task<int> CountCertificatesAsync(Guid studentId, CancellationToken ct) => Task.FromResult(Certificates.Count(x => x.StudentId == studentId));
    public Task<int> CountAwaitingAsync(int defaultRequired, CancellationToken ct) => Task.FromResult(0);
    public Task AddReductionDecisionAsync(LaborReductionDecision item, CancellationToken ct) { ReductionDecisions.Add(item); return Task.CompletedTask; }
    public Task<IReadOnlyList<ReductionDecisionDto>> ReductionHistoryAsync(Guid studentId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ReductionDecisionDto>>(ReductionDecisions.Where(x => x.StudentId == studentId)
            .OrderByDescending(x => x.DecidedAt).Select(x => new ReductionDecisionDto(x.Action, x.RequiredSessions, x.EvidenceReference, x.DecidedAt)).ToArray());
    public Task<CertificatePrintDto?> FindCertificateForPrintAsync(Guid certificateId, CancellationToken ct) => throw Unused();
    public List<LaborReduction> Reductions { get; } = [];
    public List<CompletionCertificate> Certificates { get; } = [];
    public Task<LaborReduction?> FindReductionAsync(Guid studentId, CancellationToken ct) => Task.FromResult(Reductions.SingleOrDefault(x => x.StudentId == studentId));
    public Task AddReductionAsync(LaborReduction item, CancellationToken ct) { Reductions.Add(item); return Task.CompletedTask; }
    public Task RemoveReductionAsync(LaborReduction item, CancellationToken ct) { Reductions.Remove(item); return Task.CompletedTask; }
    public Task<CompletionCertificate?> FindCertificateAsync(Guid studentId, CancellationToken ct) => Task.FromResult(Certificates.SingleOrDefault(x => x.StudentId == studentId && x.RevokedAt == null));
    public Task<CompletionCertificate?> FindCertificateByIdAsync(Guid id, CancellationToken ct) => Task.FromResult(Certificates.SingleOrDefault(x => x.Id == id));
    public Task AddCertificateAsync(CompletionCertificate item, CancellationToken ct) { Certificates.Add(item); return Task.CompletedTask; }
    public Task<Page<CompletionRow>> ListAsync(CompletionFilter filter, int defaultRequired, int page, CancellationToken ct) => throw Unused();
    public Task<StudentDashboard> StudentDashboardAsync(Guid id, DateTimeOffset now, CancellationToken ct) => throw Unused();
    public Task<AdminDashboard> AdminDashboardAsync(DateTimeOffset now, CancellationToken ct) => throw Unused();
    public Task<Conversation?> GetConversationAsync(Guid userId, Guid id, CancellationToken ct) => Task.FromResult(Conversations.SingleOrDefault(x => x.Id == id && x.UserId == userId));
    public Task<Page<ConversationDto>> ListConversationsAsync(Guid userId, int page, CancellationToken ct) => throw Unused();
    public Task AddConversationAsync(Conversation conversation, CancellationToken ct) { Conversations.Add(conversation); return Task.CompletedTask; }
    public Task<Page<ChatTurn>> ListTurnsAsync(Guid id, int page, CancellationToken ct) => Task.FromResult(new Page<ChatTurn>(Turns.Where(x => x.ConversationId == id).OrderByDescending(x => x.CreatedAt).ToArray(), page, false));
    public Task<IReadOnlyList<ChatTurn>> GetContextAsync(Guid id, Guid excluded, CancellationToken ct) => Task.FromResult<IReadOnlyList<ChatTurn>>(
        Turns.Where(x => x.ConversationId == id && x.Id != excluded && x.Answer is not null).OrderByDescending(x => x.CreatedAt).ToArray());
    public Task AddTurnAsync(ChatTurn turn, CancellationToken ct) { Turns.Add(turn); return Task.CompletedTask; }
    public Task<PendingAction?> GetActionAsync(Guid userId, Guid id, bool lockRow, CancellationToken ct) => Task.FromResult(Actions.SingleOrDefault(x => x.UserId == userId && x.Id == id));
    public Task<IReadOnlyDictionary<Guid, PendingAction>> GetActionsAsync(Guid userId, IReadOnlyList<Guid> ids, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<Guid, PendingAction>>(Actions.Where(x => x.UserId == userId && ids.Contains(x.Id)).ToDictionary(x => x.Id));
    public Task AddActionAsync(PendingAction item, CancellationToken ct) { Actions.Add(item); return Task.CompletedTask; }
    public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    public Task<bool> IsActiveAsync(KnowledgeIndex index, CancellationToken ct) => Task.FromResult(PublishedIndex is { } active &&
        active.ContentHash == index.ContentHash && active.Model == index.Model && active.Dimensions == index.Dimensions &&
        (active.Input with { Markdown = "" }) == (index.Input with { Markdown = "" }));
    public Task PublishAsync(KnowledgeIndex index, IReadOnlyList<EmbeddedPiece> pieces, CancellationToken ct)
    { PublishCalls++; PublishedIndex = index; PublishedPieces = pieces.ToList(); return Task.CompletedTask; }
    public Task<IReadOnlyList<KnowledgeHit>> SearchAsync(string model, float[] vector, int topK, CancellationToken ct) => Task.FromResult(SearchHits);
    private static NotSupportedException Unused() => new("This port is outside the current unit scenario.");
}

internal sealed class UnusedIdentityAdapter : IPasswordAdapter, ITokenIssuer
{
    public string Hash(UserAccount account, string password) => throw new NotSupportedException();
    public bool Verify(UserAccount? account, string password) => throw new NotSupportedException();
    public LoginDto Issue(UserAccount account) => throw new NotSupportedException();
}
internal sealed class UnitDiagnostics : IAiDiagnostics
{
    public List<string> Names { get; } = [];
    public List<string> RecommendationStatuses { get; } = [];
    public void Tool(Guid requestId, string name, string status) => Names.Add(name);
    public void Recommendation(Guid requestId, string status) => RecommendationStatuses.Add(status);
}
internal sealed class UnitAiProvider : IAiProvider
{
    public async Task<AiReply> StreamChatAsync(IReadOnlyList<AiMessage> messages, IReadOnlyList<AiTool> tools,
        Guid requestId, Func<CancellationToken, Task> onUpdate, CancellationToken ct)
    {
        var reply = await ChatAsync(messages, tools, requestId, ct);
        await onUpdate(ct);
        return reply;
    }

    public Queue<AiReply> Replies { get; } = new();
    public List<(AiMessage[] Messages, AiTool[] Tools)> Requests { get; } = [];
    public Func<string, float[]> Embedding { get; set; } = _ => [1, 0, 0];
    public bool BlockInput { get; set; }
    public int BlockAt { get; set; }
    public int Moderations { get; private set; }
    public bool Timeout { get; set; }
    public Func<AiReply>? OnChat { get; set; }
    public async Task<AiReply> ChatAsync(IReadOnlyList<AiMessage> messages, IReadOnlyList<AiTool> tools, Guid requestId, CancellationToken ct)
    {
        Requests.Add((messages.ToArray(), tools.ToArray()));
        if (Timeout) await Task.Delay(System.Threading.Timeout.Infinite, ct);
        if (OnChat is not null) return OnChat();
        return Replies.Count > 0 ? Replies.Dequeue() : new("""{"answer":"UNIT DEMO","citationChunkIds":[]}""", []);
    }
    public Task<bool> FlaggedAsync(string text, Guid requestId, CancellationToken ct)
    { Moderations++; return Task.FromResult(BlockInput || Moderations == BlockAt); }
    public Task<float[]> EmbedAsync(string text, Guid requestId, CancellationToken ct) => Task.FromResult(Embedding(text));
}
