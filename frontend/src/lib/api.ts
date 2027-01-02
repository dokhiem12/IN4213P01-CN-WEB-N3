export type Account = {
  id: string;
  username: string;
  role: "Student" | "Admin";
  fullName?: string | null;
};
export type Session = {
  accessToken: string;
  expiresAt: string;
  account: Account;
};
export type Page<T> = { items: T[]; pageNumber: number; hasMore: boolean; totalCount?: number | null };
export const enrollmentModes = {
  SelfRegistration: "Sinh viên tự đăng ký",
  Assigned: "Cán bộ gán danh sách",
  Mixed: "Tự đăng ký và gán danh sách",
};
export const workCategories = {
  CampusCleaning: "Vệ sinh khuôn viên, phòng ban",
  EventSupport: "Phục vụ sự kiện",
};
export const workIntensities = {
  Light: "Nhẹ",
  Heavy: "Nặng",
  Mixed: "Hỗn hợp",
};
export const studentGenders = {
  Male: "Nam",
  Female: "Nữ",
};
export const genderEligibilities = {
  All: "Tất cả sinh viên",
  MaleOnly: "Chỉ nam",
  FemaleOnly: "Chỉ nữ",
};
export const weatherConditions = {
  LightRain: "Mưa nhỏ",
  HeavyRain: "Mưa lớn",
};
// Display phase computed by the backend from status and time (spec MO_RONG 3.2).
export const activityPhases = {
  Draft: "Nháp",
  Open: "Mở đăng ký",
  RosterLocked: "Chốt danh sách",
  InProgress: "Đang diễn ra",
  AwaitingResults: "Chờ xử lý kết quả",
  Completed: "Hoàn thành",
  Cancelled: "Đã hủy",
};
export type Activity = {
  id: string;
  title: string;
  description: string;
  location: string;
  startAt: string;
  endAt: string;
  registrationDeadline?: string | null;
  enrollmentMode?: keyof typeof enrollmentModes;
  eligibleFaculty?: string | null;
  eligibleClassName?: string | null;
  completionCriteria?: string | null;
  canAssign?: boolean;
  canCancel?: boolean;
  cancelledAt?: string | null;
  cancellationReason?: string | null;
  creditSessions: number | null;
  capacity: number;
  registeredCount: number;
  remainingSlots: number;
  status: string;
  phase?: keyof typeof activityPhases;
  /** Server time used for the derived fields; compare deadlines with this, not the browser clock. */
  observedAt?: string;
  selfCancellationDeadline?: string | null;
  workCategory?: keyof typeof workCategories;
  workIntensity?: keyof typeof workIntensities;
  genderEligibility?: keyof typeof genderEligibilities;
  weather?: keyof typeof weatherConditions | null;
  weatherNote?: string | null;
  endedEarlyAt?: string | null;
  registrationBlockCode: string | null;
  priorityClassName?: string | null;
  priorityUntil?: string | null;
  latitude?: number | null;
  longitude?: number | null;
  allowedRadiusMeters?: number | null;
};
export type AcademicFaculty = {
  id: string;
  name: string;
  isActive: boolean;
  createdAt: string;
  classCount?: number;
  usageCount?: number;
  canDelete?: boolean;
};
export type AcademicClass = {
  id: string;
  facultyId: string;
  facultyName: string;
  name: string;
  isActive: boolean;
  createdAt: string;
  usageCount?: number;
  canDelete?: boolean;
  facultyIsActive?: boolean;
};
export type CatalogMismatch = {
  sourceType: "Student" | "ActivityEligible" | "ActivityPriority" | string;
  faculty: string | null;
  className: string | null;
  affectedCount: number;
  reason: string;
};
export type StudentImportRowError = {
  rowNumber: number;
  field: string;
  reason: string;
};
export type StudentImportPreviewRow = {
  rowNumber: number;
  studentCode: string;
  username: string;
  fullName: string;
  faculty: string;
  className: string;
  major?: string | null;
  cohort?: string | null;
  gender?: keyof typeof studentGenders | null;
  schoolEmail?: string | null;
  phone?: string | null;
  isValid: boolean;
};
export type StudentImportPreview = {
  totalRows: number;
  validRows: number;
  errorRows: number;
  canConfirm: boolean;
  rows: StudentImportPreviewRow[];
  errors: StudentImportRowError[];
};
export type StudentImportCredential = {
  studentCode: string;
  fullName: string;
  username: string;
  initialPassword: string;
  faculty: string;
  className: string;
};
export type StudentImportConfirm = {
  createdCount: number;
  credentials: StudentImportCredential[];
};
export type Student = {
  id: string;
  studentCode: string;
  fullName: string;
  className: string;
  faculty: string;
  major?: string | null;
  cohort?: string | null;
  schoolEmail?: string | null;
  schoolEmailVerifiedAt?: string | null;
  phone?: string | null;
  gender?: keyof typeof studentGenders | null;
  totalRecognizedSessions: number;
  isClassRepresentative?: boolean;
  lockedAt?: string | null;
  lockReason?: string | null;
};
export type AttendanceVisitKind = "CheckIn" | "CheckOut";
export type LocationCheckStatus = "Verified" | "OutOfRange" | "Unavailable" | "NotConfigured";
export type QrTokenResponse = {
  token: string;
  mode: AttendanceVisitKind;
  expiresAt: string;
  rotateSeconds: number;
};
export type QrCheckInLocation = {
  latitude?: number | null;
  longitude?: number | null;
  accuracyMeters?: number | null;
};
export type QrCheckInResponse = {
  activityId: string;
  activityTitle: string;
  mode: AttendanceVisitKind;
  recordedAt: string;
  isLate: boolean;
  alreadyRecorded: boolean;
  locationStatus?: LocationCheckStatus;
  distanceMeters?: number | null;
};
export type History = {
  id: string;
  activityId: string;
  title: string;
  location: string;
  startAt: string;
  endAt: string;
  /** Sessions the activity can credit; recognizedSessions holds what was actually recognized. */
  creditSessions?: number | null;
  registeredAt: string;
  cancelledAt?: string | null;
  cancellationDeadline?: string | null;
  canCancel?: boolean;
  isAssigned?: boolean;
  canReview?: boolean;
  review?: { rating: number; comment: string | null; reviewedAt: string } | null;
  activityCancellationReason?: string | null;
  removalReason?: string | null;
  status: string;
  attendance: string | null;
  checkedInAt?: string | null;
  checkedOutAt?: string | null;
  checkInLocationStatus?: LocationCheckStatus | null;
  checkInDistanceMeters?: number | null;
  checkInAccuracyMeters?: number | null;
  checkOutLocationStatus?: LocationCheckStatus | null;
  checkOutDistanceMeters?: number | null;
  checkOutAccuracyMeters?: number | null;
  recognizedSessions: number | null;
  recognitionReason?: string | null;
  workArea?: string | null;
  isAreaLeader?: boolean;
  isLate?: boolean;
  studentId?: string;
  studentCode?: string;
  fullName?: string;
  className?: string;
};
export type AdminStudentHistory = Page<History> & {
  reviewCount: number;
  averageRating: number | null;
};
export const completionStatuses = {
  NoPolicy: "Chưa cấu hình số buổi phải đạt",
  InProgress: "Chưa đủ buổi",
  AwaitingCertificate: "Đủ buổi, chờ cấp giấy xác nhận",
  ReadyForPickup: "Đã cấp giấy, chờ nhận",
  Collected: "Đã nhận giấy xác nhận",
};
export type Certificate = {
  id: string;
  number: string;
  totalSessions: number;
  requiredSessions: number;
  issuedAt: string;
  pickupFrom: string;
  collectedAt: string | null;
  revokedAt?: string | null;
  revocationReason?: string | null;
};
export type CertificatePrint = {
  certificate: Certificate;
  studentCode: string;
  fullName: string;
  className: string;
  faculty: string;
  isReduced: boolean;
  gender?: keyof typeof studentGenders | null;
};
export type ReductionDecision = {
  action: "Set" | "Removed";
  requiredSessions: number | null;
  evidenceReference: string | null;
  decidedAt: string;
};
export type LaborProgress = {
  totalRecognizedSessions: number;
  completedCount: number;
  requiredSessions: number | null;
  remainingSessions: number | null;
  standardRequiredSessions: number | null;
  isReduced: boolean;
  status: keyof typeof completionStatuses;
  certificate: Certificate | null;
  reduction: { requiredSessions: number; evidenceReference: string; decidedAt: string } | null;
};
export type CompletionRow = {
  studentId: string;
  studentCode: string;
  fullName: string;
  className: string;
  faculty: string;
  totalSessions: number;
  requiredSessions: number;
  isReduced: boolean;
  certificate: Certificate | null;
};
export type StudentDashboard = {
  totalRecognizedSessions: number;
  completedCount: number;
  registrationCount: number;
  upcomingCount: number;
  upcoming: History[];
  cancelledActivities?: History[];
};
export type ActivityPhaseCounts = {
  draft: number;
  open: number;
  rosterLocked: number;
  inProgress: number;
  awaitingResults: number;
  completed: number;
  cancelled: number;
};
export type AdminDashboard = {
  studentCount: number;
  activityCount: number;
  registrationCount: number;
  completedCount: number;
  recentActivities: Activity[];
  awaitingResultsCount?: number;
  awaitingCertificateCount?: number;
  phaseCounts?: ActivityPhaseCounts | null;
};
export type NotificationType =
  | "AssignedToActivity"
  | "ActivityCancelled"
  | "ResultConfirmed"
  | "FeedbackOrReviewReceived"
  | "CertificateEligible"
  | "PasswordResetRequested"
  | "NewFeedbackReceived"
  | "ActivityAwaitingResults"
  | "StudentCertificateEligible"
  | "ClassRequestSubmitted"
  | "ClassRequestRevisionRequested"
  | "ClassRequestRejected"
  | "ClassRequestApproved"
  | "ClassMemberCancelled"
  | "ClassRepresentativeChanged"
  | "ActivityReminder"
  | "ResultCorrected"
  | "CorrectionSubmitted"
  | "ActivityAnnouncement";
export type Notice = {
  id: string;
  title: string;
  content: string;
  isPinned: boolean;
  publishedAt: string;
  expiresOn: string;
};
export type AdminNotice = Notice & { isExpired: boolean; createdByName: string };
export type AnnouncementInput = {
  kind: "Invitation" | "Participants";
  faculty?: string;
  className?: string;
  onlyMissingSessions?: boolean;
  note?: string;
};
export type Announcement = {
  id: string;
  kind: AnnouncementInput["kind"];
  faculty: string | null;
  className: string | null;
  onlyMissingSessions: boolean;
  note: string | null;
  recipientCount: number;
  sentByName: string;
  sentAt: string;
};
export type AnnouncementOverview = {
  remaining: number;
  maxPerActivity: number;
  minHoursBetween: number;
  nextAllowedAt: string | null;
  invitationBlock: string | null;
  canFilterMissingSessions: boolean;
  items: Announcement[];
};
export type NotificationItem = {
  id: string;
  type: NotificationType;
  title: string;
  message: string;
  referenceType: string | null;
  referenceId: string | null;
  isRead: boolean;
  createdAt: string;
};
export type NotificationPage = Page<NotificationItem> & {
  unreadCount: number;
};
export type UnreadCount = {
  unreadCount: number;
};
export type Pending = {
  id: string;
  state: string;
  expiresAt: string;
  activity: Pick<Activity, "id" | "title" | "location" | "startAt" | "endAt" | "creditSessions">;
};
export type Chat = {
  messageId: string;
  question: string;
  answer: string | null;
  errorCode: string | null;
  pendingAction: Pending | null;
  cardsJson: string | null;
  citations: {
    chunkId: string;
    title: string;
    section: string;
    version: string;
    isDemo: boolean;
  }[];
  createdAt: string;
};
export const labels: Record<string, string> = {
  Draft: "Bản nháp",
  Open: "Đang mở",
  Closed: "Đã đóng",
  AwaitingResults: "Đợt chờ xử lý kết quả",
  Completed: "Hoàn thành",
  Registered: "Đã đăng ký",
  Absent: "Vắng mặt",
  Cancelled: "Đã hủy",
  Present: "Có mặt",
  Pending: "Chờ xác nhận",
  Confirmed: "Đã xác nhận",
  Declined: "Đã từ chối",
  Expired: "Hết hạn",
  ALREADY_REGISTERED: "Bạn đã đăng ký",
  SCHEDULE_CONFLICT: "Trùng lịch",
  ACTIVITY_FULL: "Đã hết chỗ",
  ACTIVITY_STARTED: "Đã bắt đầu",
  ACTIVITY_CANCELLED: "Đợt đã hủy",
  REGISTRATION_CLOSED: "Đã đóng đăng ký",
  REGISTRATION_DEADLINE_PASSED: "Đã hết hạn đăng ký",
  ASSIGNMENT_ONLY: "Nhận theo danh sách",
  REMOVED_BY_ORGANIZER: "Đã bị loại khỏi đợt",
  PARTICIPANT_NOT_ELIGIBLE: "Không thuộc đối tượng tham gia",
  STUDENT_LOCKED: "Tài khoản đang bị khóa",
  GENDER_PROFILE_MISSING: "Chưa cập nhật giới tính",
  GENDER_NOT_ELIGIBLE: "Không thuộc đối tượng giới tính",
  CLASS_PRIORITY_WINDOW: "Đang ưu tiên lớp tổ chức",
};
export function time(value: string) {
  return new Intl.DateTimeFormat("vi-VN", {
    dateStyle: "medium",
    timeStyle: "short",
    timeZone: "Asia/Ho_Chi_Minh",
  }).format(new Date(value));
}
const activityRange = new Intl.DateTimeFormat("vi-VN", {
  day: "2-digit", month: "2-digit", year: "numeric",
  hour: "2-digit", minute: "2-digit", hourCycle: "h23", timeZone: "Asia/Ho_Chi_Minh",
});

export function activityTime(start: string, end: string) {
  if (!end || Date.parse(end) < Date.parse(start)) return time(start);
  return activityRange.formatRange(new Date(start), new Date(end));
}

export function laborCreditLabel(sessions: number | null) {
  return sessions != null ? `${formatSessions(sessions)} buổi` : "Chưa có số buổi";
}
export function dateParts(value: string) {
  const parts = new Intl.DateTimeFormat("vi-VN", {
    day: "2-digit",
    month: "short",
    timeZone: "Asia/Ho_Chi_Minh",
  }).formatToParts(new Date(value));
  return {
    day: parts.find((p) => p.type === "day")?.value ?? "",
    month: parts.find((p) => p.type === "month")?.value ?? "",
  };
}
export function formatSessions(sessions: number) {
  return sessions.toLocaleString("vi-VN", { maximumFractionDigits: 2 });
}
export class ApiError extends Error {
  constructor(
    message: string,
    public readonly status: number,
    public readonly code: string | undefined,
    public readonly fieldErrors: Record<string, string[]> = {},
    public readonly retryAfterSeconds?: number,
  ) {
    super(message);
    this.name = "ApiError";
  }
}

function parseRetryAfterSeconds(
  response: Response,
  problem: Record<string, unknown> | null,
): number | undefined {
  const fromBody = problem?.retryAfterSeconds;
  if (typeof fromBody === "number" && Number.isFinite(fromBody) && fromBody > 0) {
    return Math.ceil(fromBody);
  }
  const header = response.headers.get("Retry-After");
  if (!header) return undefined;
  const numeric = Number(header.trim());
  if (Number.isFinite(numeric) && numeric > 0) return Math.ceil(numeric);
  const parsedDate = Date.parse(header);
  if (!Number.isNaN(parsedDate)) {
    const diff = Math.ceil((parsedDate - Date.now()) / 1000);
    if (diff > 0) return diff;
  }
  return undefined;
}

export async function api<T>(
  path: string,
  session: Session | null,
  method = "GET",
  body?: unknown,
  signal?: AbortSignal,
): Promise<T> {
  const response = await apiRequest(path, session, method, body, signal);
  return response.status === 204 ? (undefined as T) : response.json();
}

export function issueQrToken(
  activityId: string,
  mode: AttendanceVisitKind,
  session: Session,
): Promise<QrTokenResponse> {
  return api<QrTokenResponse>(
    `admin/activities/${activityId}/qr-token`,
    session,
    "POST",
    { mode },
  );
}

export function redeemQrCheckIn(
  token: string,
  session: Session,
  location?: QrCheckInLocation,
): Promise<QrCheckInResponse> {
  const body: Record<string, unknown> = { token };
  if (location?.latitude != null && location?.longitude != null) {
    body.latitude = location.latitude;
    body.longitude = location.longitude;
    if (location.accuracyMeters != null) {
      body.accuracyMeters = location.accuracyMeters;
    }
  }
  return api<QrCheckInResponse>("activities/qr-check-in", session, "POST", body);
}

let cachedCsrfToken: string | null = null;

// The server extends the session of a user who is still working. Keyed by the token received at login,
// so every component can keep using the session object it already holds.
const renewedTokens = new Map<string, string>();

function currentToken(session: Session): string {
  return renewedTokens.get(session.accessToken) ?? session.accessToken;
}

function keepRenewedToken(response: Response, session: Session | null) {
  const token = response.headers.get("X-Renewed-Token");
  if (token && session?.accessToken) renewedTokens.set(session.accessToken, token);
}

function readCookie(name: string): string | null {
  if (typeof document === "undefined") return null;
  const prefix = name + "=";
  for (const part of document.cookie.split(";")) {
    const trimmed = part.trim();
    if (trimmed.startsWith(prefix)) {
      return decodeURIComponent(trimmed.slice(prefix.length));
    }
  }
  return null;
}

export function listCatalogFaculties(
  session: Session,
  includeInactive = false,
): Promise<AcademicFaculty[]> {
  const query = includeInactive ? "?includeInactive=true" : "";
  return api<AcademicFaculty[]>(`admin/catalog/faculties${query}`, session);
}

export function createCatalogFaculty(name: string, session: Session): Promise<AcademicFaculty> {
  return api<AcademicFaculty>("admin/catalog/faculties", session, "POST", { name });
}

export function setCatalogFacultyStatus(
  id: string,
  isActive: boolean,
  session: Session,
): Promise<AcademicFaculty> {
  return api<AcademicFaculty>(`admin/catalog/faculties/${id}/status`, session, "PUT", { isActive });
}

export function deleteCatalogFaculty(id: string, session: Session): Promise<void> {
  return api<void>(`admin/catalog/faculties/${id}`, session, "DELETE");
}

export function listCatalogClasses(
  session: Session,
  facultyId?: string,
  includeInactive = false,
): Promise<AcademicClass[]> {
  const params = new URLSearchParams();
  if (facultyId) params.set("facultyId", facultyId);
  if (includeInactive) params.set("includeInactive", "true");
  const query = params.size ? `?${params.toString()}` : "";
  return api<AcademicClass[]>(`admin/catalog/classes${query}`, session);
}

export function createCatalogClass(
  facultyId: string,
  name: string,
  session: Session,
): Promise<AcademicClass> {
  return api<AcademicClass>("admin/catalog/classes", session, "POST", { facultyId, name });
}

export function setCatalogClassStatus(
  id: string,
  isActive: boolean,
  session: Session,
): Promise<AcademicClass> {
  return api<AcademicClass>(`admin/catalog/classes/${id}/status`, session, "PUT", { isActive });
}

export function deleteCatalogClass(id: string, session: Session): Promise<void> {
  return api<void>(`admin/catalog/classes/${id}`, session, "DELETE");
}

export function deleteStudent(id: string, session: Session): Promise<void> {
  return api<void>(`admin/students/${id}`, session, "DELETE");
}

export function listCatalogMismatches(session: Session): Promise<CatalogMismatch[]> {
  return api<CatalogMismatch[]>("admin/catalog/mismatches", session);
}

export async function downloadStudentImportTemplate(session: Session): Promise<Blob> {
  const response = await apiRequest(
    "admin/students/import/template",
    session,
    "GET",
    undefined,
    undefined,
    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
  );
  return response.blob();
}

async function apiUpload<T>(path: string, file: File, session: Session): Promise<T> {
  const formData = new FormData();
  formData.append("file", file);
  const csrfToken = readCookie("sl_csrf") ?? cachedCsrfToken;
  const response = await fetch(
    (process.env.NEXT_PUBLIC_API_BASE_URL ?? "http://localhost:5080") +
      "/api/" +
      path,
    {
      method: "POST",
      credentials: "include",
      headers: {
        ...(session.accessToken ? { Authorization: "Bearer " + currentToken(session) } : {}),
        ...(csrfToken ? { "X-CSRF-Token": csrfToken } : {}),
      },
      body: formData,
      cache: "no-store",
    },
  );
  const headerCsrf = response.headers.get("X-CSRF-Token");
  if (headerCsrf) cachedCsrfToken = headerCsrf;
  keepRenewedToken(response, session);
  if (!response.ok) {
    if (response.status === 401)
      window.dispatchEvent(new Event("session-expired"));
    const problem = await response.json().catch(() => null);
    throw new ApiError(
      problem?.message ??
        problem?.title ??
        (response.status === 403
          ? "Bạn không có quyền truy cập."
          : "Yêu cầu thất bại (" + response.status + ")."),
      response.status,
      problem?.code,
      problem?.fieldErrors ?? {},
      parseRetryAfterSeconds(response, problem),
    );
  }
  return response.json();
}

export function previewStudentImport(
  file: File,
  session: Session,
): Promise<StudentImportPreview> {
  return apiUpload<StudentImportPreview>("admin/students/import/preview", file, session);
}

export function confirmStudentImport(
  file: File,
  session: Session,
): Promise<StudentImportConfirm> {
  return apiUpload<StudentImportConfirm>("admin/students/import/confirm", file, session);
}

export type EmailOtpVerifyResponse = {
  resetToken: string;
  expiresAt: string;
};

export async function requestEmailPasswordReset(
  studentCode: string,
  signal?: AbortSignal,
): Promise<void> {
  await apiRequest(
    "auth/password-recovery/email/request",
    null,
    "POST",
    { studentCode },
    signal,
  );
}

export async function verifyEmailPasswordResetOtp(
  studentCode: string,
  otp: string,
  signal?: AbortSignal,
): Promise<EmailOtpVerifyResponse> {
  const response = await apiRequest(
    "auth/password-recovery/email/verify",
    null,
    "POST",
    { studentCode, otp },
    signal,
  );
  return response.json();
}

export async function completeEmailPasswordReset(
  resetToken: string,
  newPassword: string,
  signal?: AbortSignal,
): Promise<void> {
  await apiRequest(
    "auth/password-recovery/email/complete",
    null,
    "POST",
    { resetToken, newPassword },
    signal,
  );
}

export function verifyStudentSchoolEmail(
  studentId: string,
  session: Session,
): Promise<Student> {
  return api<Student>(`admin/students/${studentId}/verify-school-email`, session, "POST");
}

export function unverifyStudentSchoolEmail(
  studentId: string,
  session: Session,
): Promise<Student> {
  return api<Student>(`admin/students/${studentId}/verify-school-email`, session, "DELETE");
}

export async function apiRequest(
  path: string,
  session: Session | null,
  method: string,
  body?: unknown,
  signal?: AbortSignal,
  accept?: string,
): Promise<Response> {
  const upperMethod = method.toUpperCase();
  const needsCsrf = ["POST", "PUT", "PATCH", "DELETE"].includes(upperMethod);
  const csrfToken = needsCsrf ? (readCookie("sl_csrf") ?? cachedCsrfToken) : null;
  const response = await fetch(
    (process.env.NEXT_PUBLIC_API_BASE_URL ?? "http://localhost:5080") +
      "/api/" +
      path,
    {
      method,
      credentials: "include",
      headers: {
        ...(session?.accessToken ? { Authorization: "Bearer " + currentToken(session) } : {}),
        ...(csrfToken ? { "X-CSRF-Token": csrfToken } : {}),
        ...(body ? { "Content-Type": "application/json" } : {}),
        ...(accept ? { Accept: accept } : {}),
      },
      body: body ? JSON.stringify(body) : undefined,
      cache: "no-store",
      signal,
    },
  );
  const headerCsrf = response.headers.get("X-CSRF-Token");
  if (headerCsrf) cachedCsrfToken = headerCsrf;
  keepRenewedToken(response, session);
  if (!response.ok) {
    if (response.status === 401 && session)
      window.dispatchEvent(new Event("session-expired"));
    const problem = await response.json().catch(() => null);
    throw new ApiError(
      problem?.message ??
        problem?.title ??
        (response.status === 403
          ? "Bạn không có quyền truy cập."
          : "Yêu cầu thất bại (" + response.status + ")."),
      response.status,
      problem?.code,
      problem?.fieldErrors ?? {},
      parseRetryAfterSeconds(response, problem),
    );
  }
  return response;
}
