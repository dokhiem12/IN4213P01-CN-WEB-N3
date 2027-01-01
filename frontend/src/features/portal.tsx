"use client";
import { activityTitle, activityLocation, activityDescription, studentName, facultyName } from "@/lib/display-labels";
import Link from "next/link";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { useEffect, useRef, useState, type FormEvent } from "react";
import {
  ArrowRight,
  Briefcase,
  BookOpen,
  Building2,
  CalendarDays,
  CheckCircle2,
  ChevronDown,
  ChevronRight,
  List,
  ListFilter,
  Clock,
  ClipboardList,
  Copy,
  FileSpreadsheet,
  FileText,
  MapPin,
  Menu,
  Plus,
  QrCode,
  ScanLine,
  Send,
  Search,
  UserPlus,
  Users,
  X,
  GraduationCap,
  LayoutDashboard,
  KeyRound,
  Lock,
  LogOut,
  MessageSquare,
  MessagesSquare,
  Star,
  Sparkles,
  Activity as UsageIcon,
  UserRound,
  type LucideIcon,
} from "lucide-react";
import { CampusFooter } from "@/components/campus-footer";
import {
  AdminClassRequests,
  AdminClassRequestView,
  ClassRequestEditor,
  StudentClassRequests,
  StudentClassRequestView,
} from "@/features/class-requests";
import { DashboardArt } from "@/components/dashboard-art";
import { CampusBrand } from "@/components/campus-brand";
import { ProgressRing, progressPercent } from "@/components/progress-ring";
import { BackLink } from "@/components/ui/back-link";
import { ChangePasswordCard } from "@/features/change-password";
import { DateTimeInput } from "@/components/ui/date-time-input";
import { Button } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeading } from "@/components/ui/page-heading";
import { useSession } from "@/features/auth-context";
import { PasswordResets } from "@/features/password-resets";
import { CorrectionDialog, Corrections } from "@/features/corrections";
import { AuditLog } from "@/features/audit-log";
import { FeedbackPanel, ParticipationReview, ReviewDialog } from "@/features/feedback";
import { Home } from "@/features/home";
import { StudentImportModal } from "@/features/student-import";
import { Recommendations } from "@/features/recommendations";
import { AiUsagePanel } from "@/features/ai-usage";
import { LaborReportPanel } from "@/features/labor-report";
import { ParticipationActions, type ParticipationAction } from "@/features/participation-actions";
import { RosterAssignment } from "@/features/roster-assignment";
import { ActivityCancellation } from "@/features/activity-cancellation";
import { CertificatePrintView, CertificatesPanel } from "@/features/completion";
import { StudentOverview } from "@/features/student-overview";
import { ActivityWeek } from "@/features/activity-week";
import { weekStart } from "@/features/activity-week-data";
import { registrationPrompt } from "@/lib/registration";
import { NotificationBell } from "@/features/notifications";
import { AcademicCatalogModal, FacultyClassPicker } from "@/features/academic-catalog";
import { AdminQrModal, StudentQrScannerModal } from "@/features/qr-attendance";
import { StudentDetail } from "@/features/student-detail";
import { WeatherAction, WeatherUndo, WorkAreaPanel } from "@/features/field-operations";
import { streamChat } from "@/lib/chat-stream";
import { useData } from "@/lib/use-data";
import {
  activityPhases,
  api,
  ApiError,
  dateParts,
  enrollmentModes,
  formatSessions,
  genderEligibilities,
  laborCreditLabel,
  labels,
  activityTime,
  studentGenders,
  time,
  weatherConditions,
  workCategories,
  workIntensities,
  type Session,
  type Page,
  type Activity,
  type Student,
  type History,
  type LocationCheckStatus,
  type Chat,
  type AdminDashboard,
} from "@/lib/api";

const navIcons: Record<string, LucideIcon> = {
  dashboard: LayoutDashboard,
  students: GraduationCap,
  activities: Briefcase,
  "ai-usage": UsageIcon,
  "labor-report": ClipboardList,
  certificates: FileText,
  registrations: ClipboardList,
  recommendations: Sparkles,
  profile: UserRound,
  chat: MessageSquare,
  feedback: MessagesSquare,
  "class-requests": Users,
  corrections: ClipboardList,
  "audit-logs": FileText,
};
export function Portal() {
  const { session, setSession, loading } = useSession();
  const router = useRouter();
  const path = usePathname();
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);
  const menuButtonRef = useRef<HTMLButtonElement>(null);
  useEffect(() => {
    const clear = () => {
      setSession(null);
      router.replace("/login");
    };
    window.addEventListener("session-expired", clear);
    return () => window.removeEventListener("session-expired", clear);
  }, [router, setSession]);
  useEffect(() => {
    if (!mobileMenuOpen) return;
    const prevOverflow = document.body.style.overflow;
    document.body.style.overflow = "hidden";
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        setMobileMenuOpen(false);
        menuButtonRef.current?.focus();
      }
    };
    window.addEventListener("keydown", onKeyDown);
    return () => {
      document.body.style.overflow = prevOverflow;
      window.removeEventListener("keydown", onKeyDown);
    };
  }, [mobileMenuOpen]);
  useEffect(() => {
    if (!loading && session && path === "/login") {
      router.replace("/" + session.account.role.toLowerCase() + "/dashboard");
    }
  }, [loading, path, router, session]);
  if (loading) {
    return (
      <div className="session-loading" role="status" aria-live="polite">
        Đang kiểm tra phiên đăng nhập…
      </div>
    );
  }
  if (!session) return <Home loginOpen />;
  if (path === "/login") {
    return (
      <div className="session-loading" role="status" aria-live="polite">
        Đang chuyển về Tổng quan…
      </div>
    );
  }
  const role = session.account.role.toLowerCase();
  const links =
    role === "admin"
      ? [
        ["dashboard", "Tổng quan"],
        ["students", "Sinh viên"],
        ["activities", "Đợt lao động"],
        ["certificates", "Giấy xác nhận"],
        ["class-requests", "Yêu cầu theo lớp"],
        ["feedback", "Góp ý & phản hồi"],
        ["ai-usage", "Thống kê AI"],
        ["labor-report", "Báo cáo & thống kê"],
        ["corrections", "Phiếu điều chỉnh"],
        ["audit-logs", "Nhật ký"],
      ]
      : [
        ["dashboard", "Tổng quan"],
        ["activities", "Đợt lao động"],
        ["registrations", "Lao động của tôi"],
        ["recommendations", "Gợi ý phù hợp"],
        ["profile", "Hồ sơ"],
        ["chat", "Trợ lý AI"],
        ["feedback", "Góp ý & phản hồi"],
      ];
  const valid = path.startsWith("/" + role + "/");
  const isChat = role === "student" && path === "/student/chat";
  return (
    <div id="trang-chu" data-role={role} className={isChat ? "shell shell--chat" : "shell"}>
      {mobileMenuOpen && (
        <div
          className="mobile-drawer-backdrop"
          aria-hidden="true"
          onClick={() => setMobileMenuOpen(false)}
        />
      )}
      <aside
        id="portal-mobile-drawer"
        className={"portal-sidebar" + (mobileMenuOpen ? " open" : "")}
      >
        <div className="sidebar-head">
          <CampusBrand />
          <button
            type="button"
            className="mobile-menu-close"
            aria-label="Đóng menu"
            onClick={() => {
              setMobileMenuOpen(false);
              menuButtonRef.current?.focus();
            }}
          >
            <X size={20} aria-hidden="true" />
          </button>
        </div>
        <div className="nav-section">{role === "admin" ? "Quản lý" : "Không gian sinh viên"}</div>
        <nav aria-label="Điều hướng chính" className={role === "admin" ? "portal-nav-admin" : undefined}>
          {links.map(([url, label]) => (
            <NavLink key={url} role={role} url={url} label={label} path={path} onNavigate={() => setMobileMenuOpen(false)} />
          ))}
          {role === "student" && (
            <RepresentativeNavLink session={session} path={path} onNavigate={() => setMobileMenuOpen(false)} />
          )}
        </nav>
        <p className="side-note">
          <Link href="/#hoi-dap" onClick={() => setMobileMenuOpen(false)}>
            <BookOpen size={17} /> Hướng dẫn & hỏi đáp
          </Link>
        </p>
      </aside>
      <div className="workspace-col">
        <header className="topbar">
          <div className="topbar-left">
            <button
              ref={menuButtonRef}
              type="button"
              className="mobile-menu-btn"
              aria-label="Mở menu điều hướng"
              aria-expanded={mobileMenuOpen}
              aria-controls="portal-mobile-drawer"
              onClick={() => setMobileMenuOpen(true)}
            >
              <Menu size={20} aria-hidden="true" />
            </button>
            <span className="portal-date"><CalendarDays size={17} />
              {new Intl.DateTimeFormat("vi-VN", { weekday: "long", day: "2-digit", month: "long", year: "numeric", timeZone: "Asia/Ho_Chi_Minh" }).format(new Date())}
            </span>
          </div>
            <div className="topbar-right">
            <NotificationBell session={session} />
            <span className="user">
              <span className="avatar" aria-hidden="true">
                {session.account.username.slice(0, 1).toUpperCase()}
              </span>
              <span>{session.account.username}
                  <small>{role === "admin" ? "Quản trị viên" : "Sinh viên"}</small>
                </span>
            </span>
            <Button
              variant="outline"
              className="sm"
              onClick={async () => {
                try {
                  await api("auth/logout", session, "POST");
                } finally {
                  setSession(null);
                  router.replace("/login");
                }
              }}
            >
              <LogOut size={14} strokeWidth={1.75} aria-hidden="true" />
              Đăng xuất
            </Button>
          </div>
        </header>
        <main key={path} className={isChat ? "chat-workspace" : undefined}>
          {valid ? (
            <Workspace path={path} session={session} />
          ) : (
            <p>Chọn một mục trong thanh điều hướng để tiếp tục.</p>
          )}
        </main>
        {!isChat && <CampusFooter />}
      </div>
    </div>
  );
}
function NavLink({
  role,
  url,
  label,
  path,
  onNavigate,
}: {
  role: string;
  url: string;
  label: string;
  path: string;
  onNavigate?: () => void;
}) {
  const Icon = navIcons[url] ?? LayoutDashboard;
  const href = "/" + role + "/" + url;
  const selected = path === href || path.startsWith(href + "/");
  return (
    <Link
      className={selected ? "active" : undefined}
      aria-current={selected ? "page" : undefined}
      href={href}
      onClick={onNavigate}
    >
      <Icon size={19} strokeWidth={1.8} aria-hidden="true" />
      {label}
    </Link>
  );
}
/** Class registration is a representative permission on a student account, so the entry follows that grant. */
function RepresentativeNavLink({
  session,
  path,
  onNavigate,
}: {
  session: Session;
  path: string;
  onNavigate?: () => void;
}) {
  const { data } = useData<{ isClassRepresentative: boolean }>("class-requests/status", session);
  if (!data?.isClassRepresentative && !path.startsWith("/student/class-requests")) return null;
  return <NavLink role="student" url="class-requests" label="Đăng ký theo lớp" path={path} onNavigate={onNavigate} />;
}
function Workspace({ path, session }: { path: string; session: Session }) {
  const parts = path.split("/").filter(Boolean);
  const admin = session.account.role === "Admin";
  const section = parts[1];
  const id = parts[2];
  if (section === "ai-usage" && admin) return <AiUsagePanel key={session.account.id} session={session} />;
  if (section === "labor-report" && admin) return <LaborReportPanel key={session.account.id} session={session} />;
  if (section === "certificates" && admin)
    return id ? <CertificatePrintView session={session} id={id} /> : <CertificatesPanel session={session} />;
  if (section === "recommendations" && !admin) return <Recommendations key={session.account.id} session={session} />;
  if (section === "chat") return <ChatPanel session={session} />;
  if (section === "class-requests" && admin)
    return id ? <AdminClassRequestView session={session} id={id} /> : <AdminClassRequests session={session} />;
  if (section === "class-requests") {
    if (!id) return <StudentClassRequests session={session} />;
    if (id === "new") return <ClassRequestEditor session={session} />;
    if (parts[3] === "edit") return <ClassRequestEditor session={session} id={id} />;
    return <StudentClassRequestView session={session} id={id} />;
  }
  if (section === "corrections" && admin) return <Corrections session={session} />;
  if (section === "audit-logs" && admin) return <AuditLog session={session} />;
  if (section === "feedback") return <FeedbackPanel key={session.account.id} session={session} />;
  if (section === "dashboard")
    return admin ? <AdminOverview session={session} /> : <StudentOverview key={session.account.id} session={session} />;
  if (section === "profile") return <Profile session={session} />;
  if (section === "registrations" || parts[3] === "registrations")
    return <Registrations session={session} activityId={id} />;
  if (admin && section === "students" && id === "password-resets") return <PasswordResets session={session} />;
  if (admin && section === "students" && id === "signups") return <Students session={session} />;
  if (section === "students") {
    if (!id) return <Students session={session} />;
    if (id === "new" || parts[3] === "edit")
      return <Editor session={session} kind="students" id={id} />;
    if (admin) return <StudentDetail session={session} studentId={id} />;
    return <p>Chọn một mục trong thanh điều hướng.</p>;
  }
  if (section === "activities" && (id === "new" || parts[3] === "edit"))
    return <Editor session={session} kind="activities" id={id} />;
  if (section === "activities")
    return id ? (
      <ActivityDetail session={session} id={id} />
    ) : (
      <Activities session={session} admin={admin} />
    );
  return <p>Chọn một mục trong thanh điều hướng.</p>;
}
function Feedback({ error, loading }: { error: string; loading: boolean }) {
  return error ? (
    <p role="alert" className="error">
      {error}
    </p>
  ) : loading ? (
    <p role="status">Đang tải dữ liệu…</p>
  ) : null;
}
function Pagination({
  page,
  hasMore,
  onChange,
}: {
  page: number;
  hasMore: boolean;
  onChange: (page: number) => void;
}) {
  return (
    <div className="pagination">
      <Button
        variant="outline"
        className="sm"
        disabled={page === 1}
        onClick={() => onChange(page - 1)}
      >
        Trang trước
      </Button>
      <span>Trang {page}</span>
      <Button
        variant="outline"
        className="sm"
        disabled={!hasMore}
        onClick={() => onChange(page + 1)}
      >
        Trang sau
      </Button>
    </div>
  );
}
// The server can report an active or ended phase before the organizer closes registration.
function stage(activity: Activity) {
  const phase = activity.phase;
  if (phase === "InProgress" || phase === "AwaitingResults" || phase === "RosterLocked") {
    return { title: activityPhases[phase], tone: phase === "InProgress" ? "registered" : "closed" };
  }
  return { title: labels[activity.status], tone: activity.status.toLowerCase() };
}

function ActivityBadge({ activity, availability = false }: { activity: Activity; availability?: boolean }) {
  const { title, tone } = stage(activity);
  const block = availability && activity.status === "Open" && (!activity.phase || activity.phase === "Open")
    ? activity.registrationBlockCode : null;
  return <span className={"badge activity-badge status-" + (block ? "closed" : tone)}>{block ? labels[block] : title}</span>;
}

function ActivityCard({
  activity,
  base,
  showAvailability,
}: {
  activity: Activity;
  base: string;
  showAvailability: boolean;
}) {
  const date = dateParts(activity.startAt);
  const genderLocked = showAvailability &&
    (activity.registrationBlockCode === "GENDER_PROFILE_MISSING" || activity.registrationBlockCode === "GENDER_NOT_ELIGIBLE");
  const lockReason = activity.registrationBlockCode === "GENDER_PROFILE_MISSING"
    ? "Hồ sơ của bạn chưa có thông tin giới tính. Vui lòng liên hệ Admin để cập nhật hồ sơ."
    : activity.registrationBlockCode === "GENDER_NOT_ELIGIBLE"
      ? (activity.genderEligibility === "MaleOnly"
        ? "Đợt lao động này chỉ dành cho sinh viên nam."
        : "Đợt lao động này chỉ dành cho sinh viên nữ.")
      : null;
  return (
    <article className={"card activity-card" + (genderLocked ? " activity-card-locked" : "")}>
      <div className="activity-head">
        <ActivityBadge activity={activity} availability={showAvailability} />
        <span className="hours-chip">{laborCreditLabel(activity.creditSessions)}</span>
      </div>
      <div className="activity-title">
        <div className="date-tile" aria-hidden="true">
          <span>{date.month}</span>
          <strong>{date.day}</strong>
        </div>
        <h2><Link href={base + "/" + activity.id}>{activityTitle(activity.title)}</Link></h2>
      </div>
      <ul className="meta">
        <li>
          <CalendarDays size={14} strokeWidth={1.75} aria-hidden="true" />
          <span>{activityTime(activity.startAt, activity.endAt)}</span>
        </li>
        <li>
          <MapPin size={14} strokeWidth={1.75} aria-hidden="true" />
          <span>{activityLocation(activity.location)}</span>
        </li>
        {(activity.genderEligibility && activity.genderEligibility !== "All") || activity.workIntensity ? (
          <li>
            <Users size={14} strokeWidth={1.75} aria-hidden="true" />
            <span>
              {genderEligibilities[activity.genderEligibility ?? "All"]}
              {activity.workIntensity ? ` · Mức độ: ${workIntensities[activity.workIntensity]}` : ""}
            </span>
          </li>
        ) : null}
      </ul>
      {lockReason && (
        <p className="activity-lock-note" role="note">
          <Lock size={14} aria-hidden="true" />
          <span>{lockReason}</span>
        </p>
      )}
      <div className="activity-foot">
        <div
          className="meter"
          aria-hidden="true"
          title="Tỷ lệ chỗ đã đăng ký"
        >
          <span
            style={{
              width:
                Math.min(
                  100,
                  Math.max(
                    0,
                    ((activity.capacity - activity.remainingSlots) /
                      Math.max(1, activity.capacity)) *
                    100,
                  ),
                ) + "%",
            }}
          />
        </div>
        <div className="row between">
          <small>
            {activity.remainingSlots} / {activity.capacity} chỗ còn lại
          </small>
        </div>
        <div className="row between" style={{ gap: 8 }}>
          <Link
            className="btn sm"
            href={base + "/" + activity.id}
          >
            Xem chi tiết
          </Link>
          {!showAvailability && (
            <Link
              className="btn sm"
              href={"/admin/activities/new?clone=" + activity.id}
            >
              <Copy size={14} aria-hidden="true" />
              Nhân bản
            </Link>
          )}
        </div>
      </div>
    </article>
  );
}
function Activities({ session, admin }: { session: Session; admin: boolean }) {
  const searchParams = useSearchParams();
  const weekly = !admin && searchParams.get("view") === "week";
  const start = weekStart(searchParams.get("from"));
  const initialQuery = weekly ? searchParams.get("search") ?? "" : "";
  const initialStatus = admin && searchParams.get("phase") === "AwaitingResults"
    ? "AwaitingResults"
    : (searchParams.get("status") ?? "");
  const [search, setSearch] = useState(initialQuery),
    [query, setQuery] = useState(initialQuery),
    [status, setStatus] = useState(initialStatus),
    [page, setPage] = useState(1);
  const base = admin ? "admin/activities" : "activities";
  const statusQuery = status === "AwaitingResults"
    ? "&phase=AwaitingResults"
    : (status ? "&status=" + encodeURIComponent(status) : "");
  const { data, error } = useData<Page<Activity>>(
    weekly ? null : base +
    "?search=" +
    encodeURIComponent(query) +
    "&page=" +
    page +
    statusQuery,
    session,
  );
  function changeView(showWeek: boolean, from = start, term = query, state = status) {
    const params = new URLSearchParams();
    if (showWeek) {
      params.set("view", "week");
      params.set("from", from);
      if (term) params.set("search", term);
    }
    if (state) params.set("status", state);
    window.history.replaceState(null, "", "/student/activities" + (params.size ? "?" + params : ""));
  }
  return (
    <>
      <PageHeading
        className={admin ? "activity-list-heading" : undefined}
        title="Đợt lao động"
        description={admin ? "Quản lý lịch, sức chứa và trạng thái các đợt lao động." : "Tra cứu lịch, địa điểm và số chỗ hiện tại."}
        icon={Briefcase}
        actions={admin ? (
          <Link className="btn create-activity" href="/admin/activities/new">
            <span aria-hidden="true"><Plus size={18} strokeWidth={2.5} /></span>
            Tạo đợt
          </Link>
        ) : (
          <div className="activity-view-switch" role="group" aria-label="Cách xem đợt lao động">
            <button type="button" aria-pressed={!weekly} onClick={() => changeView(false)}>
              <List size={16} aria-hidden="true" /> Danh sách
            </button>
            <button type="button" aria-pressed={weekly} onClick={() => changeView(true)}>
              <CalendarDays size={16} aria-hidden="true" /> Lịch tuần
            </button>
          </div>
        )}
      />
      <div className="filter-card">
        <form
          className="filter activity-filter"
          onSubmit={(e) => {
            e.preventDefault();
            setQuery(search);
            if (weekly) changeView(true, start, search);
            setPage(1);
          }}
        >
          <div className="input-icon activity-search">
            <Search size={17} aria-hidden="true" />
            <input
              type="search"
              aria-label="Tìm tên đợt"
              placeholder="Tìm tên đợt lao động"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
            />
          </div>
          <div className="activity-status" data-activity-status={status}>
            {status ? <span className="status-dot" aria-hidden="true" /> : <ListFilter size={17} aria-hidden="true" />}
            <select
              aria-label="Trạng thái"
              value={status}
              onChange={(event) => {
                setStatus(event.target.value);
                if (weekly) changeView(true, start, query, event.target.value);
                setPage(1);
              }}
            >
              <option value="" data-activity-status="">Mọi trạng thái</option>
              {(admin
                ? ["Draft", "Open", "Closed", "AwaitingResults", "Completed", "Cancelled"]
                : ["Open", "Closed", "Completed", "Cancelled"]
              ).map((value) => (
                <option key={value} value={value} data-activity-status={value}>{labels[value]}</option>
              ))}
            </select>
            <ChevronDown size={16} aria-hidden="true" />
          </div>
          <Button>Tìm kiếm</Button>
        </form>
      </div>
      {weekly ? (
        <ActivityWeek session={session} start={start} query={query} status={status}
          onNavigate={day => changeView(true, day)} />
      ) : (
        <>
          <Feedback error={error} loading={!data} />
          <div className="grid">
            {data?.items.map((x) => (
              <ActivityCard
                key={x.id}
                activity={x}
                showAvailability={!admin}
                base={admin ? "/admin/activities" : "/student/activities"}
              />
            ))}
          </div>
          {data && !data.items.length && <EmptyState icon={Search}>Chưa có đợt phù hợp.</EmptyState>}
          {data && (page > 1 || data.hasMore) && (
            <Pagination page={page} hasMore={data.hasMore} onChange={setPage} />
          )}
        </>
      )}
    </>
  );
}
function ActivityDetail({ session, id }: { session: Session; id: string }) {
  const admin = session.account.role === "Admin";
  const params = useSearchParams();
  const fromWeek = !admin && params.get("view") === "week";
  const base = admin ? "admin/activities" : "activities";
  const { data, error, reload } = useData<Activity>(base + "/" + id, session);
  const description = data && activityDescription(data.description);
  const [message, setMessage] = useState(""),
    [failure, setFailure] = useState(""),
    [busy, setBusy] = useState(false);
  async function action(name: string, creditSessions?: number) {
    if (
      !window.confirm(
        creditSessions !== undefined
          ? `Áp dụng ${creditSessions} buổi cho toàn bộ kết quả đã duyệt của đợt này?`
          : name === "registrations"
          ? registrationPrompt(data)
          : "Xác nhận thay đổi trạng thái đợt?",
      )
    )
      return;
    setBusy(true);
    setFailure("");
    setMessage("");
    try {
      await api(base + "/" + id + "/" + name, session,
        creditSessions === undefined ? "POST" : "PUT",
        creditSessions === undefined ? undefined : { creditSessions });
      setMessage("Đã lưu thành công.");
      reload();
    } catch (error) {
      setFailure((error as Error).message);
    } finally {
      setBusy(false);
    }
  }
  return (
    <>
      <BackLink href={admin ? "/admin/activities" : "/student/activities" + (fromWeek ? "?" + params : "")}>
        {fromWeek ? "Về lịch tuần" : "Về danh sách đợt lao động"}
      </BackLink>
      <Feedback error={error} loading={!data} />
      {data && (
        <>
          <PageHeading title={activityTitle(data.title)} icon={Briefcase} actions={
            <ActivityBadge activity={data} />
          } />
          {data.cancellationReason && (
            <div className="note-box" role="status">
              <strong>Đợt đã hủy{data.cancelledAt ? " lúc " + time(data.cancelledAt) : ""}</strong>
              <p>{data.cancellationReason}</p>
            </div>
          )}
          {data.weather && (
            <div className="note-box" role="status">
              <strong>
                {weatherConditions[data.weather]}
                {data.endedEarlyAt ? ": kết thúc sớm lúc " + time(data.endedEarlyAt) : ""}
              </strong>
              <p>Sinh viên có mặt được ghi nhận buổi lao động theo quy định xử lý khi mưa.{data.weatherNote ? " " + data.weatherNote : ""}</p>
            </div>
          )}
          <div className="activity-detail-layout">
            <section className="card activity-detail-body">
              <h2>Thông tin đợt lao động</h2>
              {description && <p className="message">{description}</p>}
              {data.completionCriteria && (
                <>
                  <h3>Tiêu chí hoàn thành</h3>
                  <p className="message">{data.completionCriteria}</p>
                </>
              )}
              <div className="detail-grid">
                {data.workCategory && (
                  <div className="detail-item">
                    <span><Briefcase size={16} aria-hidden="true" /> Loại công việc</span>
                    <strong>{workCategories[data.workCategory]}</strong>
                  </div>
                )}
                {data.workIntensity && (
                  <div className="detail-item">
                    <span><Briefcase size={16} aria-hidden="true" /> Mức độ công việc</span>
                    <strong>{workIntensities[data.workIntensity]}</strong>
                  </div>
                )}
                {data.genderEligibility && (
                  <div className="detail-item">
                    <span><Users size={16} aria-hidden="true" /> Đối tượng giới tính</span>
                    <strong>{genderEligibilities[data.genderEligibility]}</strong>
                  </div>
                )}
                <div className="detail-item">
                  <span><MapPin size={16} aria-hidden="true" /> Địa điểm</span>
                  <strong>{activityLocation(data.location)}</strong>
                </div>
                <div className="detail-item">
                  <span><CalendarDays size={16} aria-hidden="true" /> Bắt đầu</span>
                  <strong>{time(data.startAt)}</strong>
                </div>
                <div className="detail-item">
                  <span><Clock size={16} aria-hidden="true" /> Kết thúc</span>
                  <strong>{time(data.endAt)}</strong>
                </div>
              </div>
            </section>
            <section className="card activity-detail-aside">
              <h2>Thông tin đăng ký</h2>
              <div className="detail-metrics">
                <div><strong>{laborCreditLabel(data.creditSessions)}</strong><small>Mức công nhận của đợt</small></div>
                <div><strong>{data.remainingSlots} / {data.capacity}</strong><small>Chỗ còn lại</small></div>
              </div>
              <p className="detail-registration-count">{data.registeredCount} đã đăng ký</p>
              {data.enrollmentMode && (
                <p className="detail-registration-count">{enrollmentModes[data.enrollmentMode]}</p>
              )}
              {data.eligibleFaculty && <p className="detail-registration-count">Khoa {data.eligibleFaculty}</p>}
              {data.eligibleClassName && <p className="detail-registration-count">Lớp {data.eligibleClassName}</p>}
              {data.priorityClassName && data.priorityUntil && (
                <p className="detail-registration-count">
                  Ưu tiên lớp {data.priorityClassName} đến {time(data.priorityUntil)}, sau đó mở cho toàn trường
                </p>
              )}
              {data.registrationDeadline && (
                <p className="detail-registration-count">Hạn đăng ký {time(data.registrationDeadline)}</p>
              )}
              {!admin && data.selfCancellationDeadline && data.status === "Open" && (
                <p className="detail-registration-count">
                  {!data.observedAt || new Date(data.selfCancellationDeadline) > new Date(data.observedAt)
                    ? "Có thể tự hủy đến " + time(data.selfCancellationDeadline)
                    : "Đã qua hạn tự hủy: sau khi đăng ký sẽ không thể tự hủy"}
                </p>
              )}
              {admin && data.creditSessions === null && (
                <form className="legacy-session-form" onSubmit={event => {
                  event.preventDefault();
                  const sessions = Number(new FormData(event.currentTarget).get("creditSessions"));
                  void action("session-credit", sessions);
                }}>
                  <div className="field">
                    <label htmlFor="legacy-credit-sessions">Số buổi công nhận</label>
                    <input id="legacy-credit-sessions" name="creditSessions" type="number"
                      required min={1} max={2147483647} step={1} disabled={busy}
                      aria-describedby="legacy-credit-hint" />
                    <small id="legacy-credit-hint">Mức này áp dụng cả cho kết quả đã duyệt của đợt.</small>
                  </div>
                  <Button disabled={busy}>Cài số buổi</Button>
                </form>
              )}
              <div className="row detail-actions">
                {admin ? (
                  <>
                    <Link
                      className="btn primary"
                      href={"/admin/activities/" + id + "/registrations"}
                    >
                      Điểm danh & kết quả
                    </Link>
                    <Link className="btn" href={"/admin/activities/new?clone=" + id}>
                      <Copy size={15} aria-hidden="true" />
                      Nhân bản
                    </Link>
                    {data.status !== "Cancelled" && data.status !== "Completed" && (
                      <Link className="btn" href={"/admin/activities/" + id + "/edit"}>
                        Sửa thông tin
                      </Link>
                    )}
                    {data.status === "Draft" || data.status === "Closed" ? (
                      <Button variant="outline" disabled={busy} onClick={() => action("open")}>
                        Mở đăng ký
                      </Button>
                    ) : null}
                    {data.status === "Open" && (
                      <Button variant="outline" disabled={busy} onClick={() => action("close")}>
                        Đóng đăng ký
                      </Button>
                    )}
                    {(data.status === "Closed" || data.phase === "AwaitingResults") && data.status !== "Completed" && (
                      <Button variant="outline" disabled={busy} onClick={() => action("complete")}>
                        Hoàn tất đợt
                      </Button>
                    )}
                  </>
                ) : (
                  <>
                    <Button
                      disabled={busy || !!data.registrationBlockCode}
                      onClick={() => action("registrations")}
                    >
                      {data.registrationBlockCode && <Lock size={16} aria-hidden="true" />}
                      {data.registrationBlockCode
                        ? labels[data.registrationBlockCode]
                        : "Đăng ký tham gia"}
                    </Button>
                    {(data.registrationBlockCode === "GENDER_PROFILE_MISSING" ||
                      data.registrationBlockCode === "GENDER_NOT_ELIGIBLE") && (
                      <p className="activity-lock-note" role="note">
                        <Lock size={14} aria-hidden="true" />
                        <span>
                          {data.registrationBlockCode === "GENDER_PROFILE_MISSING"
                            ? "Hồ sơ của bạn chưa có thông tin giới tính. Vui lòng liên hệ Admin để cập nhật hồ sơ."
                            : data.genderEligibility === "MaleOnly"
                              ? "Đợt lao động này chỉ dành cho sinh viên nam."
                              : "Đợt lao động này chỉ dành cho sinh viên nữ."}
                        </span>
                      </p>
                    )}
                  </>
                )}
              </div>
              {failure && (
                <p role="alert" className="error">
                  {failure}
                </p>
              )}
              {message && (
                <p role="status" className="success">
                  {message}
                </p>
              )}
            </section>
          </div>
          {admin && data.canAssign && <RosterAssignment activityId={id} session={session} onAssigned={reload} />}
          {admin && data.canCancel && <ActivityCancellation activityId={id} session={session} onCancelled={reload} />}
        </>
      )}
    </>
  );
}
function AdminOverview({ session }: { session: Session }) {
  const { data, error } = useData<AdminDashboard>("admin/dashboard", session);
  const completionRate = data ? progressPercent(data.completedCount, data.registrationCount) : 0;
  const metrics: [string, number | undefined, LucideIcon, string][] = [
    ["Sinh viên", data?.studentCount, Users, "Hồ sơ đang quản lý"],
    ["Đợt lao động", data?.activityCount, Briefcase, "Tổng số đợt đã tạo"],
    ["Lượt đăng ký", data?.registrationCount, FileText, "Tổng lượt tham gia"],
    [
      "Lượt hoàn thành",
      data?.completedCount,
      CheckCircle2,
      data?.registrationCount
        ? `Đạt ${completionRate}% lượt đăng ký`
        : "Chưa có lượt đăng ký",
    ],
  ];
  const recentStages = data?.recentActivities.map(stage) ?? [];
  const recentStatuses = Array.from(new Set(recentStages.map(item => item.title)), label => ({
    label,
    count: recentStages.filter(item => item.title === label).length,
  }));
  return (
    <>
      <div className="dashboard-cover dashboard-heading-admin">
        <DashboardArt />
        <h1>Tổng quan</h1>
        <p>Quản lý các đợt lao động và theo dõi kết quả.</p>
        <div className="row">
          <Link className="btn primary" href="/admin/activities/new">
            <Plus size={17} aria-hidden="true" /> Tạo đợt
          </Link>
          <Link className="btn" href="/admin/students/new">
            <UserPlus size={16} aria-hidden="true" /> Thêm sinh viên
          </Link>
        </div>
      </div>
      <Feedback error={error} loading={!data} />
      {!!data?.awaitingResultsCount && (
        <div className="dashboard-task" role="status">
          <ClipboardList aria-hidden="true" />
          <p>
            <strong>{data.awaitingResultsCount} đợt đã kết thúc đang chờ xử lý kết quả.</strong>{" "}
            Hoàn tất điểm danh và công nhận để chốt đợt.{" "}
          </p>
          <Link href="/admin/activities?phase=AwaitingResults">Xem danh sách đợt <ArrowRight size={16} /></Link>
        </div>
      )}
      {!!data?.awaitingCertificateCount && (
        <div className="dashboard-task" role="status">
          <GraduationCap aria-hidden="true" />
          <p>
            <strong>{data.awaitingCertificateCount} sinh viên đã đủ buổi, đang chờ cấp giấy xác nhận.</strong>{" "}
          </p>
          <Link href="/admin/certificates">Xem danh sách giấy xác nhận <ArrowRight size={16} /></Link>
        </div>
      )}
      {data && (
        <>
          <div className="stats dashboard-metrics">
            {metrics.map(([label, value, Icon, note], idx) => (
              <div className={"card stat stat-tone-" + (idx + 1)} key={label}>
                <div className="stat-head">
                  <small>{label}</small>
                  <span className="stat-icon" aria-hidden="true">
                    <Icon size={16} strokeWidth={1.75} />
                  </span>
                </div>
                <strong>{value === undefined ? "" : formatSessions(value)}</strong>
                <small className="stat-sub">{note}</small>
              </div>
            ))}
          </div>
          <div className="dash-grid">
            <div className="dash-main">
              <section className="card">
                <div className="panel-head">
                  <h2>Đợt được tạo gần đây</h2>
                  <Link className="panel-link" href="/admin/activities">
                    Xem tất cả
                    <ChevronRight size={14} strokeWidth={2} aria-hidden="true" />
                  </Link>
                </div>
                {data?.recentActivities.length ? (
                  <ul className="recent-list">
                    {data.recentActivities.map((x) => {
                      const pct = Math.min(
                        100,
                        Math.max(
                          0,
                          ((x.capacity - x.remainingSlots) /
                            Math.max(1, x.capacity)) *
                          100,
                        ),
                      );
                      return (
                        <li className="recent-item" key={x.id}>
                          <div className="recent-info">
                            <div className="recent-title-row">
                              <Link href={"/admin/activities/" + x.id}>
                                {activityTitle(x.title)}
                              </Link>
                              <ActivityBadge activity={x} />
                              <span className="hours-chip">
                                {laborCreditLabel(x.creditSessions)}
                              </span>
                            </div>
                            <div className="recent-meta">
                              <span>
                                <CalendarDays
                                  size={13}
                                  strokeWidth={1.75}
                                  aria-hidden="true"
                                />
                                {activityTime(x.startAt, x.endAt)}
                              </span>
                              <span>
                                <MapPin
                                  size={13}
                                  strokeWidth={1.75}
                                  aria-hidden="true"
                                />
                                {activityLocation(x.location)}
                              </span>
                            </div>
                          </div>
                          <div className="recent-slots">
                            <small>
                              {x.capacity - x.remainingSlots}/{x.capacity} chỗ
                            </small>
                            <div className="meter" aria-hidden="true">
                              <span style={{ width: pct + "%" }} />
                            </div>
                          </div>
                          <div className="row">
                            <Link
                              className="btn sm"
                              href={
                                "/admin/activities/" + x.id + "/registrations"
                              }
                            >
                              Điểm danh
                            </Link>
                          </div>
                        </li>
                      );
                    })}
                  </ul>
                ) : (
                  <p>Chưa có đợt lao động nào được tạo.</p>
                )}
              </section>
            </div>
            <div className="dash-side">
              <section className="card">
                <div className="panel-head">
                  <h2>Tỷ lệ hoàn thành</h2>
                </div>
                <ProgressRing value={data.completedCount} total={data.registrationCount}>
                  <strong>{data.completedCount} / {data.registrationCount}</strong>
                  <small>lượt đăng ký đã hoàn thành</small>
                </ProgressRing>
                {recentStatuses.length > 0 && <p className="stat-sub">Giai đoạn của các đợt gần đây</p>}
                <div className="status-breakdown">
                  {recentStatuses.map((item) => (
                    <div className="breakdown-item" key={item.label}>
                      <span>{item.label}</span>
                      <strong>{item.count}</strong>
                    </div>
                  ))}
                </div>
              </section>
              <section className="card">
                <div className="panel-head">
                  <h2>Thao tác nhanh</h2>
                </div>
                <ul className="quick-links">
                  <li>
                    <Link href="/admin/activities/new">
                      <Plus size={16} strokeWidth={1.75} aria-hidden="true" />
                      <span>Tạo đợt lao động mới</span>
                      <ChevronRight
                        size={15}
                        className="quick-arrow"
                        aria-hidden="true"
                      />
                    </Link>
                  </li>
                  <li>
                    <Link href="/admin/students/new">
                      <UserPlus
                        size={16}
                        strokeWidth={1.75}
                        aria-hidden="true"
                      />
                      <span>Thêm sinh viên mới</span>
                      <ChevronRight
                        size={15}
                        className="quick-arrow"
                        aria-hidden="true"
                      />
                    </Link>
                  </li>
                  <li>
                    <Link href="/admin/activities">
                      <Briefcase
                        size={16}
                        strokeWidth={1.75}
                        aria-hidden="true"
                      />
                      <span>Quản lý đợt &amp; điểm danh</span>
                      <ChevronRight
                        size={15}
                        className="quick-arrow"
                        aria-hidden="true"
                      />
                    </Link>
                  </li>
                  <li>
                    <Link href="/admin/ai-usage">
                      <UsageIcon
                        size={16}
                        strokeWidth={1.75}
                        aria-hidden="true"
                      />
                      <span>Xem thống kê sử dụng AI</span>
                      <ChevronRight
                        size={15}
                        className="quick-arrow"
                        aria-hidden="true"
                      />
                    </Link>
                  </li>
                </ul>
              </section>
            </div>
          </div>
        </>
      )}
    </>
  );
}
function Profile({ session }: { session: Session }) {
  const { data, error } = useData<Student>("students/me", session);
  return (
    <>
      <PageHeading title="Hồ sơ sinh viên" icon={UserRound} />
      <Feedback error={error} loading={!data} />
      {data && (
        <>
          <div className="profile-layout">
            <section className="card profile-card">
              <div className="profile">
                <span className="avatar large" aria-hidden="true">
                  {data.fullName.slice(0, 1).toUpperCase()}
                </span>
                <div>
                  <h2>{studentName(data.fullName)}</h2>
                  <span className="code-chip">{data.studentCode}</span>
                </div>
              </div>
              <dl className="profile-details">
                <div><dt>Lớp</dt><dd>{data.className}</dd></div>
                <div><dt>Khoa</dt><dd>{facultyName(data.faculty)}</dd></div>
                  <div><dt>Ngành học</dt><dd>{data.major || "Chưa cập nhật"}</dd></div>
                  <div><dt>Khóa học</dt><dd>{data.cohort || "Chưa cập nhật"}</dd></div>
                  <div><dt>Email trường</dt><dd>{data.schoolEmail || "Chưa cập nhật"}</dd></div>
                  <div><dt>Số điện thoại</dt><dd>{data.phone || "Chưa cập nhật"}</dd></div>
                  <div>
                    <dt>Giới tính</dt>
                    <dd>{data.gender ? studentGenders[data.gender] : "Chưa cập nhật (liên hệ Admin nếu cần bổ sung)"}</dd>
                  </div>
              </dl>
            </section>
            <section className="card profile-hours">
              <Clock size={23} aria-hidden="true" />
              <h2>Kết quả lao động</h2>
              <strong className="hours">
                {laborCreditLabel(data.totalRecognizedSessions)} đã công nhận
              </strong>
              <Link href="/student/registrations" className="panel-link">
                Xem lịch sử lao động <ChevronRight size={15} aria-hidden="true" />
              </Link>
            </section>
          </div>
          <ChangePasswordCard />
        </>
      )}
    </>
  );
}
function Students({ session }: { session: Session }) {
  const [search, setSearch] = useState("");
  const [query, setQuery] = useState("");
  const [page, setPage] = useState(1);
  const [catalogOpen, setCatalogOpen] = useState(false);
  const [importOpen, setImportOpen] = useState(false);
  useEffect(() => {
    const timer = window.setTimeout(() => {
      setQuery((prev) => {
        if (prev !== search) setPage(1);
        return search;
      });
    }, 300);
    return () => window.clearTimeout(timer);
  }, [search]);
  const { data, error, reload } = useData<Page<Student>>(
    "admin/students?page=" + page + (query.trim() ? "&search=" + encodeURIComponent(query.trim()) : ""),
    session,
  );
  return (
    <>
      <PageHeading title="Sinh viên" icon={Users}
        description="Danh sách hồ sơ sinh viên và số buổi lao động đã công nhận."
        actions={
          <>
          <Button variant="outline" onClick={() => setCatalogOpen(true)}>
            <Building2 size={16} aria-hidden="true" /> Danh mục Khoa / Lớp
          </Button>
          <Button variant="outline" onClick={() => setImportOpen(true)}>
            <FileSpreadsheet size={16} aria-hidden="true" /> Nhập từ Excel
          </Button>
          <Link className="btn" href="/admin/students/password-resets"><KeyRound size={16} /> Khôi phục mật khẩu</Link>
          <Link className="btn primary" href="/admin/students/new">
            <UserPlus size={15} strokeWidth={1.75} aria-hidden="true" />
            Thêm sinh viên
          </Link>
          </>
        }
      />
      {catalogOpen && <AcademicCatalogModal session={session} onClose={() => setCatalogOpen(false)} />}
      {importOpen && <StudentImportModal session={session} onClose={() => setImportOpen(false)} onImported={reload} />}
      <div className="filter-card">
        <form
          className="filter"
          onSubmit={(e) => {
            e.preventDefault();
            setQuery(search);
            setPage(1);
          }}
        >
          <div className="input-icon">
            <Search size={17} aria-hidden="true" />
            <input
              type="search"
              aria-label="Tìm sinh viên"
              placeholder="Tìm theo mã sinh viên, họ tên hoặc lớp"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
            />
          </div>
          <Button>Tìm kiếm</Button>
        </form>
      </div>
      <Feedback error={error} loading={!data} />
      {data && data.items.length === 0 && (
        <EmptyState icon={Users}>
          {query.trim() ? "Không tìm thấy sinh viên phù hợp." : "Chưa có sinh viên."}
        </EmptyState>
      )}
      {data && data.items.length > 0 && (
        <div className="card scroll record-list">
          <table aria-label="Danh sách sinh viên" role="table">
            <thead>
              <tr>
                <th>Mã sinh viên</th>
                <th>Họ tên</th>
                <th>Lớp / khoa</th>
                <th>Ngành / khóa</th>
                <th>Số buổi</th>
                <th>Thao tác</th>
              </tr>
            </thead>
            <tbody role="rowgroup">
              {data.items.map((x) => (
                <tr key={x.id} role="row">
                  <td role="cell" data-label="Mã sinh viên">
                    <span className="code-chip">{x.studentCode}</span>
                  </td>
                  <td role="cell" className="record-title">
                    <span className="cell-user">
                      <span className="avatar sm" aria-hidden="true">
                        {x.fullName.slice(0, 1).toUpperCase()}
                      </span>
                      <Link className="cell-title" href={"/admin/students/" + x.id}>{studentName(x.fullName)}</Link>
                    </span>
                  </td>
                  <td role="cell" data-label="Lớp / khoa">
                    <span className="cell-title">{x.className}</span>
                    <div className="cell-sub">{facultyName(x.faculty)}</div>
                  </td>
                  <td role="cell" data-label="Ngành / khóa">
                    <span>{x.major || "Chưa cập nhật"}</span>
                    {x.cohort && <div className="cell-sub">{x.cohort}</div>}
                  </td>
                  <td role="cell" data-label="Số buổi công nhận">
                    <span className="hours-chip accent">
                      {laborCreditLabel(x.totalRecognizedSessions)}
                    </span>
                  </td>
                  <td role="cell" className="record-actions">
                    <Link
                      className="btn sm"
                      href={"/admin/students/" + x.id + "/edit"}
                    >
                      Sửa
                    </Link>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {data && (page > 1 || data.hasMore) && (
        <Pagination page={page} hasMore={data.hasMore} onChange={setPage} />
      )}
    </>
  );
}
function Registrations({
  session,
  activityId,
}: {
  session: Session;
  activityId?: string;
}) {
  const [page, setPage] = useState(1),
    [failure, setFailure] = useState(""),
    [message, setMessage] = useState(""),
    [busy, setBusy] = useState(false),
    [selected, setSelected] = useState<string[]>([]),
    [lateOnly, setLateOnly] = useState(false);
  const [review, setReview] = useState<History | null>(null);
  const [qrOpen, setQrOpen] = useState(false);
  const [correcting, setCorrecting] = useState<History | null>(null);
  const [scannerOpen, setScannerOpen] = useState(false);
  const base = "admin/activities/" + activityId + "/registrations";
  const { data, error, reload } = useData<Page<History>>(
    (activityId ? base : "students/me/registrations") + "?page=" + page + (activityId && lateOnly ? "&late=true" : ""),
    session,
  );
  const activityResponse = useData<Activity>(activityId ? "admin/activities/" + activityId : null, session);
  const activity = activityResponse.data;
  // Phase is derived on the server clock, so the UI agrees with what the API will accept.
  const started = activity?.phase === "InProgress" || activity?.phase === "AwaitingResults";
  const ended = activity?.phase === "AwaitingResults";
  const locked = activity?.status === "Completed" || activity?.status === "Cancelled";
  const activeCodes = new Set(data?.items.filter((item) => item.status !== "Cancelled").map((item) => item.studentCode));
  const selectable = (item: History) => item.status === "Registered";
  const areas = [...new Set(data?.items.filter((item) => item.workArea && item.status !== "Cancelled")
    .map((item) => item.workArea as string))].sort();
  const toggle = (id: string) => setSelected((current) =>
    current.includes(id) ? current.filter((value) => value !== id) : [...current, id]);
  const fieldDone = (text: string) => {
    setFailure("");
    setMessage(text);
    setSelected([]);
    reload();
    activityResponse.reload();
  };
  const fieldError = (text: string) => {
    setMessage("");
    setFailure(text);
  };
  const prompts: Partial<Record<ParticipationAction["path"], string>> = {
    "attendance/reset": "Hủy lượt điểm danh này? Thao tác chỉ áp dụng khi chưa công nhận kết quả.",
    remove: "Loại sinh viên khỏi đợt và trả suất? Sinh viên sẽ không thể tự đăng ký lại đợt này.",
  };
  async function update(id: string, action: ParticipationAction) {
    if (action.path === "confirm" && !window.confirm(
      action.body ? "Lưu số buổi được công nhận và lý do?" : "Xác nhận công nhận đủ mức buổi của đợt?",
    )) return;
    const prompt = prompts[action.path];
    if (prompt && !window.confirm(prompt)) return;
    setBusy(true);
    setFailure("");
    setMessage("");
    try {
      await api(
        base + "/" + id + "/" + action.path,
        session,
        action.path === "attendance" || action.path === "attendance/visit" ? "PUT" : "POST",
        action.body,
      );
      reload();
    } catch (error) {
      setFailure((error as Error).message);
    } finally {
      setBusy(false);
    }
  }
  // Activity-level actions on the roster; the backend re-checks every precondition.
  async function activityAction<T>(path: string, prompt: string, describe: (result: T) => string) {
    if (!window.confirm(prompt)) return;
    setBusy(true);
    setFailure("");
    setMessage("");
    try {
      const result = await api<T>("admin/activities/" + activityId + "/" + path, session, "POST");
      setMessage(describe(result));
      reload();
      activityResponse.reload();
    } catch (error) {
      setFailure((error as Error).message);
    } finally {
      setBusy(false);
    }
  }
  const markUnrecordedAbsent = () => activityAction<{ markedCount: number }>("attendance/mark-unrecorded-absent",
    "Ghi vắng cho mọi sinh viên chưa có check-in, check-out hoặc điểm danh? Người đã có ghi nhận được giữ nguyên.",
    (result) => result.markedCount > 0
      ? `Đã ghi vắng ${result.markedCount} sinh viên chưa điểm danh.`
      : "Không còn sinh viên nào chưa điểm danh.");
  const confirmPresent = () => activityAction<{ confirmedCount: number }>("results/confirm-present",
    "Công nhận đủ mức buổi của đợt cho mọi sinh viên có mặt và chưa có kết quả? Trường hợp một phần hoặc 0 buổi hãy xử lý riêng trước.",
    (result) => result.confirmedCount > 0
      ? `Đã công nhận đủ buổi cho ${result.confirmedCount} sinh viên.`
      : "Không còn sinh viên có mặt nào chờ công nhận.");
  async function setLeader(item: History) {
    const isLeader = !item.isAreaLeader;
    if (!window.confirm(isLeader
      ? `Đặt ${item.fullName} phụ trách khu vực "${item.workArea}"? Người phụ trách cũ của khu vực (nếu có) được bỏ.`
      : `Bỏ vai trò phụ trách khu vực của ${item.fullName}?`)) return;
    setBusy(true);
    setFailure("");
    setMessage("");
    try {
      await api(base + "/" + item.id + "/area-leader", session, "PUT", { isLeader });
      setMessage(isLeader ? `Đã đặt ${item.fullName} phụ trách khu vực "${item.workArea}".` : "Đã bỏ vai trò phụ trách khu vực.");
      reload();
    } catch (error) {
      setFailure((error as Error).message);
    } finally {
      setBusy(false);
    }
  }
  const restore = (item: History) => activityAction<unknown>("registrations/" + item.id + "/restore",
    "Khôi phục đăng ký cho sinh viên này? Hệ thống kiểm tra lại sức chứa và lịch.", () => "Đã khôi phục đăng ký.");
  async function cancel(item: History) {
    if (!window.confirm("Hủy đăng ký đợt này và trả suất cho người khác?")) return;
    setBusy(true);
    setFailure("");
    setMessage("");
    try {
      await api("activities/" + item.activityId + "/registrations/" + item.id + "/cancel", session, "POST");
      setMessage("Đã hủy đăng ký và trả suất.");
      reload();
    } catch (error) {
      setFailure((error as Error).message);
      reload();
    } finally {
      setBusy(false);
    }
  }
  return (
    <>
      {activityId && (
        <BackLink href={"/admin/activities/" + activityId}>Về chi tiết đợt lao động</BackLink>
      )}
      <PageHeading
        title={activityId ? "Điểm danh & kết quả" : "Lao động của tôi"}
        description={activityId
          ? "Điểm danh, công nhận kết quả và đánh giá từng sinh viên sau khi hoàn tất đợt."
          : "Theo dõi điểm danh, số buổi được công nhận và đánh giá của cán bộ theo từng đợt."}
        icon={ClipboardList}
        actions={activityId ? (
          started && !locked && (
            <>
              <Button variant="outline" disabled={busy} onClick={() => setQrOpen(true)}>
                <QrCode size={15} strokeWidth={1.75} aria-hidden="true" />
                Mở QR điểm danh
              </Button>
              {ended && (
                <>
                  <Button variant="outline" disabled={busy} onClick={() => void markUnrecordedAbsent()}>
                    Ghi vắng người chưa điểm danh
                  </Button>
                  <Button disabled={busy} onClick={() => void confirmPresent()}>
                    Công nhận đủ cho người có mặt
                  </Button>
                </>
              )}
            </>
          )
        ) : (
          <>
            <Button variant="outline" onClick={() => setScannerOpen(true)}>
              <ScanLine size={15} strokeWidth={1.75} aria-hidden="true" />
              Quét QR điểm danh
            </Button>
            <Link className="btn primary" href="/student/activities">
              <Briefcase size={15} strokeWidth={1.75} aria-hidden="true" />
              Tìm đợt lao động
            </Link>
          </>
        )}
      />
      {activityId && activity && qrOpen && (
        <AdminQrModal
          session={session}
          activityId={activityId}
          title={activity.title}
          onRefresh={reload}
          onClose={() => setQrOpen(false)}
        />
      )}
      {!activityId && scannerOpen && (
        <StudentQrScannerModal
          session={session}
          onClose={() => setScannerOpen(false)}
          onSuccess={() => reload()}
        />
      )}
      <Feedback error={error} loading={!data} />
      {failure && <p className="error" role="alert">{failure}</p>}
      {message && <p className="success" role="status">{message}</p>}
      {review && activity && session.account.role === "Admin" &&
        <ReviewDialog session={session} activity={activity} participant={review} onClose={() => setReview(null)}
        onDone={() => {
          setReview(null);
          setFailure("");
          setMessage("Đã gửi đánh giá cho sinh viên " + review.studentCode + ".");
          reload();
        }} />}
      {activityId && activity?.weather && (
        <p className="note-box" role="status">
          <span>
            Đã ghi nhận {weatherConditions[activity.weather].toLowerCase()}
            {activity.endedEarlyAt ? ", đợt kết thúc sớm lúc " + time(activity.endedEarlyAt) : ""}.
          </span>
          {!locked && <WeatherUndo session={session} activityId={activityId} onDone={fieldDone} onError={fieldError} />}
        </p>
      )}
      {activityId && started && (
        <label className="inline-check">
          <input type="checkbox" checked={lateOnly} onChange={(event) => { setLateOnly(event.target.checked); setPage(1); }} />
          Chỉ hiện sinh viên đến muộn
        </label>
      )}
      {activityId && activity && !locked && activity.status !== "Draft" && data && data.items.length > 0 && (
        <WorkAreaPanel session={session} activityId={activityId} selected={selected} areas={areas}
          started={started} onDone={fieldDone} onError={fieldError} />
      )}
      {activityId && activity && started && !locked && !activity.weather && (
        <WeatherAction session={session} activityId={activityId} onDone={fieldDone} onError={fieldError} />
      )}
      {data && data.items.length === 0 && (
        <EmptyState icon={ClipboardList}>{lateOnly ? "Không có sinh viên đến muộn." : "Chưa có đăng ký."}</EmptyState>
      )}
      {data && data.items.length > 0 && (
        <div className="card scroll record-list">
          <table aria-label={activityId ? "Danh sách điểm danh" : "Lịch sử đăng ký"} role="table">
            <thead>
              <tr>
                {activityId && !locked && <th><span className="sr-only">Chọn</span></th>}
                <th>{activityId ? "Sinh viên" : "Đợt lao động"}</th>
                <th>Đăng ký lúc</th>
                <th>Trạng thái</th>
                <th>Điểm danh</th>
                <th>Kết quả công nhận</th>
                <th>Thao tác</th>
              </tr>
            </thead>
            <tbody role="rowgroup">
              {data.items.map((x) => (
                <tr key={x.id} role="row">
                  {activityId && !locked && (
                    <td role="cell" data-label="Chọn">
                      {selectable(x) && (
                        <input type="checkbox" checked={selected.includes(x.id)} onChange={() => toggle(x.id)}
                          aria-label={"Chọn " + (studentName(x.fullName) ?? x.studentCode ?? "sinh viên")} />
                      )}
                    </td>
                  )}
                  <td role="cell" className="record-title">
                    {activityId ? (
                      <>
                        <span className="cell-title">{studentName(x.fullName)}</span>
                        <div className="cell-sub">
                          {x.studentCode} · {x.className}
                        </div>
                      </>
                    ) : (
                      <>
                        <Link
                          className="cell-title"
                          href={"/student/activities/" + x.activityId}
                        >
                          {activityTitle(x.title)}
                        </Link>
                        <div className="cell-meta">
                          <span>
                            <CalendarDays
                              size={13}
                              strokeWidth={1.75}
                              aria-hidden="true"
                            />
                            {activityTime(x.startAt, x.endAt)}
                          </span>
                          <span>
                            <MapPin
                              size={13}
                              strokeWidth={1.75}
                              aria-hidden="true"
                            />
                            {activityLocation(x.location)}
                          </span>
                        </div>
                      </>
                    )}
                  </td>
                  <td role="cell" data-label="Đăng ký lúc" className="num muted-cell">{time(x.registeredAt)}</td>
                  <td role="cell" data-label="Trạng thái">
                    <span
                      className={"badge status-" + x.status.toLowerCase()}
                    >
                      {x.status === "Completed" && x.recognizedSessions === 0 ? "Đã xét kết quả" : labels[x.status]}
                    </span>
                    {x.cancelledAt && <div className="cell-sub">{time(x.cancelledAt)}</div>}
                    {x.isAssigned && <div className="cell-sub">Cán bộ gán</div>}
                    {x.activityCancellationReason && <div className="cell-sub">{x.activityCancellationReason}</div>}
                    {x.removalReason && <div className="cell-sub">Bị loại: {x.removalReason}</div>}
                    {x.workArea && <div className="cell-sub">Khu vực: {x.workArea}</div>}
                    {x.isAreaLeader && (
                      <div className="cell-sub">
                        <span className="badge status-registered">Phụ trách khu vực</span>
                      </div>
                    )}
                  </td>
                  <td role="cell" data-label="Điểm danh">
                    {x.attendance ? (
                      <span
                        className={"badge status-" + x.attendance.toLowerCase()}
                      >
                        {labels[x.attendance]}
                      </span>
                    ) : (
                      <span className="muted-cell">Chưa điểm danh</span>
                    )}
                    {x.checkedInAt && <div className="cell-sub">Check-in {time(x.checkedInAt)}</div>}
                    {x.isLate && (
                      <div className="cell-sub">
                        <span className="badge status-closed">Đến muộn</span>
                      </div>
                    )}
                    <LocationWarningBadge
                      status={x.checkInLocationStatus}
                      distanceMeters={x.checkInDistanceMeters}
                      accuracyMeters={x.checkInAccuracyMeters}
                    />
                    {x.checkedOutAt && <div className="cell-sub">Check-out {time(x.checkedOutAt)}</div>}
                    <LocationWarningBadge
                      status={x.checkOutLocationStatus}
                      distanceMeters={x.checkOutDistanceMeters}
                      accuracyMeters={x.checkOutAccuracyMeters}
                    />
                  </td>
                  <td role="cell" data-label="Kết quả công nhận">
                    {x.recognizedSessions != null ? (
                      <span className="hours-chip accent">
                        {laborCreditLabel(x.recognizedSessions)}
                      </span>
                    ) : (
                      <span className="muted-cell">{x.status === "Absent" ? "0 buổi" : "Chưa công nhận"}</span>
                    )}
                    {x.recognitionReason && <div className="cell-sub">{x.recognitionReason}</div>}
                    {x.review && <ParticipationReview review={x.review} />}
                  </td>
                  <td role="cell" data-label="Thao tác" className="record-actions">
                    {activityId && activity && !locked && !started && x.removalReason && !activeCodes.has(x.studentCode) && (
                      <Button variant="outline" className="sm" disabled={busy} onClick={() => void restore(x)}>
                        Khôi phục
                      </Button>
                    )}
                    {activityId && activity && !locked && x.workArea && x.status !== "Cancelled" && (
                      <Button variant="outline" className="sm" disabled={busy} onClick={() => void setLeader(x)}>
                        {x.isAreaLeader ? "Bỏ phụ trách" : "Đặt phụ trách"}
                      </Button>
                    )}
                    {activityId && activity && !locked && x.status !== "Cancelled" && (
                      <ParticipationActions record={x} busy={busy} started={started}
                        update={(action) => update(x.id, action)} />
                    )}
                    {activityId && activity?.status === "Completed" && activity.creditSessions != null &&
                      (x.status === "Completed" || x.status === "Absent") && (
                      <Button variant="outline" className="sm" onClick={() => setCorrecting(x)}>
                        Lập phiếu điều chỉnh
                      </Button>
                    )}
                    {activityId && activity && session.account.role === "Admin" && x.canReview && (
                      <Button variant="outline" className="sm" onClick={() => setReview(x)}>
                        <Star size={15} aria-hidden="true" /> Đánh giá
                      </Button>
                    )}
                    {!activityId && x.cancellationDeadline && (
                      <div>
                        {x.canCancel && (
                          <Button variant="outline" className="sm" disabled={busy} onClick={() => cancel(x)}>
                            Tự hủy
                          </Button>
                        )}
                        <div className="cell-sub">
                          {x.canCancel ? "Hạn tự hủy " + time(x.cancellationDeadline) : "Đã hết hạn tự hủy"}
                        </div>
                      </div>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {data && (page > 1 || data.hasMore) && (
        <Pagination page={page} hasMore={data.hasMore} onChange={setPage} />
      )}
      {correcting && activityId && activity?.creditSessions != null && (
        <CorrectionDialog session={session} activityId={activityId} registrationId={correcting.id}
          studentLabel={correcting.studentCode + " · " + correcting.fullName} maxSessions={activity.creditSessions}
          onClose={() => setCorrecting(null)}
          onSaved={() => { setCorrecting(null); fieldDone("Đã gửi phiếu, chờ cán bộ khác duyệt."); }} />
      )}
    </>
  );
}
function LocationWarningBadge({
  status,
  distanceMeters,
  accuracyMeters,
}: {
  status?: LocationCheckStatus | null;
  distanceMeters?: number | null;
  accuracyMeters?: number | null;
}) {
  if (!status || status === "NotConfigured") return null;
  const dist = distanceMeters != null ? Math.round(distanceMeters) : null;
  const acc = accuracyMeters != null ? Math.round(accuracyMeters) : null;
  if (status === "OutOfRange") {
    return (
      <div className="cell-sub">
        <span className="badge status-closed">
          Ngoài vùng{dist != null ? ` (cách ${dist}m${acc != null ? `, ±${acc}m` : ""})` : ""}
        </span>
      </div>
    );
  }
  if (status === "Unavailable") {
    return (
      <div className="cell-sub">
        <span className="badge status-draft">Không có GPS</span>
      </div>
    );
  }
  return (
    <div className="cell-sub">
      <span className="badge status-registered">
        Đúng vị trí{dist != null ? ` (cách ${dist}m)` : ""}
      </span>
    </div>
  );
}

function Editor({
  session,
  kind,
  id,
}: {
  session: Session;
  kind: "activities" | "students";
  id: string;
}) {
  const searchParams = useSearchParams();
  const creating = id === "new";
  const cloneId = kind === "activities" && creating ? searchParams.get("clone") : null;
  const cloning = Boolean(cloneId);
  const endpoint = "admin/" + kind + (creating ? "" : "/" + id);
  const { data, error } = useData<Record<string, string | number | null>>(
    cloning ? "admin/activities/" + cloneId : creating ? "auth/me" : endpoint,
    session,
  );
  const formRef = useRef<HTMLFormElement>(null);
  const [gpsBusy, setGpsBusy] = useState(false);
  const [gpsNote, setGpsNote] = useState("");
  const [failure, setFailure] = useState(""),
    [busy, setBusy] = useState(false);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({});
  const needsSessionCredit = kind === "activities" && !creating && data?.creditSessions === null;
  const maximumLengths: Record<string, number> = {
    studentCode: 40, username: 100, initialPassword: 256, fullName: 150,
    major: 150, cohort: 40, schoolEmail: 254, phone: 24,
    className: 100, faculty: 120, title: 200, description: 4000, location: 300,
    eligibleClassName: 100, eligibleFaculty: 120, completionCriteria: 4000,
  };
  const placeholders: Record<string, string> = {
    studentCode: "vd. SV2026001",
    username: "vd. sv.nguyenvana",
    initialPassword: "Tối thiểu 6 ký tự",
    fullName: "vd. Nguyễn Văn An",
    className: "vd. CNTT1",
    faculty: "vd. Công nghệ thông tin",
    major: "vd. Kỹ thuật phần mềm",
    cohort: "vd. K24",
    schoolEmail: "vd. sv2026001@example.edu",
    phone: "Nhập số điện thoại liên hệ",
    title: "vd. Vệ sinh khuôn viên khu A",
    description: "Mô tả ngắn gọn công việc, dụng cụ cần chuẩn bị và yêu cầu tham gia…",
    location: "vd. Sân trường khu A",
    capacity: "vd. 30",
    creditSessions: "vd. 2",
    latitude: "vd. 10.029934",
    longitude: "vd. 105.770615",
    allowedRadiusMeters: "vd. 200",
  };
  const hints: Record<string, string> = {
    initialPassword: "Mật khẩu ban đầu dài 6–256 ký tự.",
    creditSessions: "Nhập số nguyên dương. Sinh viên nhận mức này sau khi được xác nhận hoàn thành.",
    registrationDeadline: "Áp dụng cho sinh viên tự đăng ký. Để trống để nhận đến trước giờ bắt đầu.",
    eligibleFaculty: "Nhập tên khoa như trong hồ sơ sinh viên.",
    eligibleClassName: "Nhập tên lớp như trong hồ sơ sinh viên.",
    genderEligibility: !creating && Number(data?.registeredCount) > 0
      ? "Đợt đã có người đăng ký nên không thể thay đổi điều kiện giới tính."
      : "Mức độ công việc và đối tượng giới tính là hai lựa chọn độc lập.",
    startAt: "Tránh khung giờ dành cho thống kê và cấp giấy (mặc định 13:00–17:00 thứ Bảy).",
    allowedRadiusMeters: "Từ 20 đến 5.000 mét (mặc định 200m nếu có tọa độ). Chỉ cảnh báo, không chặn điểm danh.",
  };
  const router = useRouter();
  const sections: { title: string; note: string; fields: [string, string, boolean?][] }[] =
    kind === "students"
      ? [
        ...(creating
          ? [
            {
              title: "Thông tin tài khoản",
              note: "Tài khoản dùng để đăng nhập vào cổng sinh viên.",
              fields: [
                ["username", "Tên đăng nhập"],
                ["initialPassword", "Mật khẩu ban đầu"],
              ] as [string, string, boolean?][],
            },
          ]
          : []),
        {
          title: "Hồ sơ học vụ",
          note: "Thông tin định danh hiển thị trên danh sách và bảng điểm danh.",
          fields: [
            ...(creating ? ([["studentCode", "Mã sinh viên"]] as [string, string, boolean?][]) : []),
            ["fullName", "Họ tên", !creating],
            ["major", "Ngành học (tùy chọn)"],
            ["cohort", "Khóa học (tùy chọn)"],
            ["gender", "Giới tính (tùy chọn)"],
          ],
        },
        {
          title: "Thông tin liên hệ",
          note: "Chỉ cán bộ và sinh viên sở hữu hồ sơ xem được thông tin liên hệ.",
          fields: [
            ["schoolEmail", "Email trường (tùy chọn)"],
            ["phone", "Số điện thoại (tùy chọn)"],
          ],
        },
      ]
      : [
        {
          title: "Thông tin đợt lao động",
          note: "Tên, địa điểm và mô tả hiển thị công khai khi đợt được mở đăng ký.",
          fields: [
            ["title", "Tên công việc", true],
            ["workCategory", "Loại công việc"],
            ["workIntensity", "Mức độ công việc"],
            ["description", "Mô tả công việc", true],
            ["completionCriteria", "Tiêu chí hoàn thành (tùy chọn)", true],
            ["location", "Địa điểm", true],
          ],
        },
        {
          title: "Thời gian & chỉ tiêu",
          note: "Giờ Việt Nam (UTC+7), định dạng 24 giờ.",
          fields: [
            ["startAt", "Bắt đầu"],
            ["endAt", "Kết thúc"],
            ["registrationDeadline", "Hạn đăng ký (tùy chọn)", true],
            ["capacity", "Sức chứa"],
            ...(needsSessionCredit ? [] : [["creditSessions", "Số buổi công nhận"]] as [string, string][]),
          ],
        },
        {
          title: "Đối tượng và cách ghi danh",
          note: "Để trống khoa và lớp để nhận sinh viên từ mọi khoa, lớp.",
          fields: [
            ["enrollmentMode", "Cách nhận danh sách", true],
            ["genderEligibility", "Đối tượng giới tính", true],
          ],
        },
        {
          title: "Vị trí GPS điểm danh (tùy chọn)",
          note: "Bỏ trống nếu không kiểm tra vị trí khi quét QR. Khi có tọa độ, sinh viên quét ngoài bán kính chỉ bị gắn cảnh báo (không chặn).",
          fields: [
            ["latitude", "Vĩ độ (Latitude)"],
            ["longitude", "Kinh độ (Longitude)"],
            ["allowedRadiusMeters", "Bán kính cho phép (mét)"],
          ],
        },
      ];
  function setGpsInputs(lat: string, lng: string, radius?: string) {
    const form = formRef.current;
    if (!form) return;
    const latInput = form.elements.namedItem("latitude") as HTMLInputElement | null;
    const lngInput = form.elements.namedItem("longitude") as HTMLInputElement | null;
    const radiusInput = form.elements.namedItem("allowedRadiusMeters") as HTMLInputElement | null;
    if (latInput) latInput.value = lat;
    if (lngInput) lngInput.value = lng;
    if (radiusInput && radius !== undefined) radiusInput.value = radius;
  }
  function captureCurrentGps() {
    if (typeof window === "undefined" || !navigator.geolocation) {
      setGpsNote("Trình duyệt không hỗ trợ lấy vị trí GPS.");
      return;
    }
    setGpsBusy(true);
    setGpsNote("Đang lấy tọa độ hiện tại…");
    navigator.geolocation.getCurrentPosition(
      (position) => {
        const form = formRef.current;
        const radiusInput = form?.elements.namedItem("allowedRadiusMeters") as HTMLInputElement | null;
        const nextRadius = radiusInput && radiusInput.value.trim() ? undefined : "200";
        setGpsInputs(
          position.coords.latitude.toFixed(6),
          position.coords.longitude.toFixed(6),
          nextRadius,
        );
        const accuracy = Number.isFinite(position.coords.accuracy)
          ? ` (sai số ±${Math.round(position.coords.accuracy)}m)`
          : "";
        setGpsNote(`Đã điền tọa độ hiện tại${accuracy}.`);
        setGpsBusy(false);
      },
      (geoError) => {
        setGpsNote(
          geoError.code === geoError.PERMISSION_DENIED
            ? "Bạn đã từ chối quyền vị trí. Hãy cấp quyền hoặc nhập tọa độ thủ công."
            : "Không lấy được tọa độ hiện tại. Hãy thử lại hoặc nhập thủ công.",
        );
        setGpsBusy(false);
      },
      { enableHighAccuracy: true, timeout: 8_000, maximumAge: 10_000 },
    );
  }
  function clearGpsCoordinates() {
    setGpsInputs("", "", "");
    setGpsNote("Đã xóa tọa độ GPS.");
  }
  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setBusy(true);
    setFailure("");
    setFieldErrors({});
    const values: Record<string, string | number | boolean | null> = Object.fromEntries(
      new FormData(event.currentTarget),
    ) as Record<string, string>;
    try {
      if (kind === "students" && values.gender === "") {
        values.gender = null;
        if (!creating) values.clearGender = true;
      }
      if (kind === "activities") {
        values.capacity = Number(values.capacity);
        if ("creditSessions" in values) values.creditSessions = Number(values.creditSessions);
        const start = new Date(String(values.startAt) + "+07:00");
        const end = new Date(String(values.endAt) + "+07:00");
        if (!Number.isFinite(start.getTime()) || !Number.isFinite(end.getTime()))
          throw new Error("Vui lòng nhập ngày và giờ hợp lệ.");
        values.startAt = start.toISOString();
        values.endAt = end.toISOString();
        const deadline = values.registrationDeadline
          ? new Date(String(values.registrationDeadline) + "+07:00")
          : null;
        if (deadline && !Number.isFinite(deadline.getTime()))
          throw new Error("Vui lòng nhập hạn đăng ký hợp lệ.");
        values.registrationDeadline = deadline?.toISOString() ?? null;
        const parseOptionalNumber = (raw: unknown) => {
          const text = String(raw ?? "").trim();
          if (!text) return null;
          const parsed = Number(text);
          return Number.isFinite(parsed) ? parsed : Number.NaN;
        };
        values.latitude = parseOptionalNumber(values.latitude);
        values.longitude = parseOptionalNumber(values.longitude);
        values.allowedRadiusMeters = parseOptionalNumber(values.allowedRadiusMeters);
        if (
          Number.isNaN(values.latitude) ||
          Number.isNaN(values.longitude) ||
          Number.isNaN(values.allowedRadiusMeters)
        )
          throw new Error("Vui lòng nhập tọa độ và bán kính GPS hợp lệ.");
      }
      await api(endpoint, session, creating ? "POST" : "PUT", values);
      router.push("/admin/" + kind);
    } catch (error) {
      setFailure((error as Error).message);
      if (error instanceof ApiError) setFieldErrors(error.fieldErrors);
    } finally {
      setBusy(false);
    }
  }
  return (
    <>
      <BackLink href={"/admin/" + kind}>
        {kind === "students" ? "Về danh sách sinh viên" : "Về danh sách đợt lao động"}
      </BackLink>
      <PageHeading
        title={
          cloning
            ? "Nhân bản đợt lao động"
            : (creating ? "Thêm mới " : "Cập nhật ") + (kind === "students" ? "sinh viên" : "đợt lao động")
        }
        icon={kind === "students" ? UserRound : CalendarDays}
        description={kind === "students"
          ? creating
            ? "Khởi tạo tài khoản đăng nhập và hồ sơ học vụ cho sinh viên mới."
            : "Xem tài khoản do trường cấp, cập nhật hồ sơ học vụ và thông tin liên hệ."
          : cloning
            ? "Tạo đợt mới từ thông tin đợt cũ. Chọn lịch mới và bấm Lưu để tạo."
            : creating
              ? "Thiết lập lịch, địa điểm, sức chứa và số buổi công nhận cho đợt mới."
              : "Điều chỉnh thông tin đợt lao động."}
      />
      <Feedback error={error} loading={!data} />
      {kind === "students" && !creating && data && (
        <section className="card student-summary" aria-label="Thông tin tài khoản sinh viên">
          <div className="profile">
            <span className="avatar large" aria-hidden="true">{String(data.fullName).slice(0, 1).toUpperCase()}</span>
            <div>
              <h2>{studentName(String(data.fullName))}</h2>
              <span className="code-chip">{data.studentCode}</span>
            </div>
          </div>
          <dl className="profile-details">
            <div><dt>Tên đăng nhập</dt><dd>{data.username ?? "Chưa cập nhật"}</dd></div>
            <div><dt>Ngày cấp tài khoản</dt><dd>{data.createdAt ? time(String(data.createdAt)) : "Chưa cập nhật"}</dd></div>
            <div><dt>Cập nhật hồ sơ</dt><dd>{data.updatedAt ? time(String(data.updatedAt)) : "Chưa cập nhật"}</dd></div>
            <div><dt>Đợt đã hoàn thành</dt><dd>{data.completedCount ?? "—"}</dd></div>
            <div><dt>Số buổi công nhận</dt><dd>{data.totalRecognizedSessions == null ? "—" : laborCreditLabel(Number(data.totalRecognizedSessions))}</dd></div>
          </dl>
        </section>
      )}
      {needsSessionCredit && (
        <p className="note-box">Đợt chưa có mức công nhận. Cài số buổi tại{" "}
          <Link href={"/" + endpoint}>trang chi tiết đợt</Link>.
        </p>
      )}
      {data && (
        <form key={cloneId ?? id} ref={formRef} className="card form-card" onSubmit={submit}>
          {sections.map((section) => (
            <div className="form-section" key={section.title}>
              <div className="form-section-head">
                <h2>{section.title}</h2>
                <p>{section.note}</p>
              </div>
              {kind === "activities" && section.title.startsWith("Vị trí GPS") && (
                <div className="gps-editor-toolbar">
                  <Button type="button" variant="outline" className="sm" disabled={busy || gpsBusy}
                    onClick={captureCurrentGps}>
                    <MapPin size={15} aria-hidden="true" />
                    {gpsBusy ? "Đang lấy tọa độ…" : "Lấy tọa độ hiện tại"}
                  </Button>
                  <Button type="button" variant="outline" className="sm" disabled={busy || gpsBusy}
                    onClick={clearGpsCoordinates}>
                    Xóa tọa độ
                  </Button>
                  {gpsNote && <span className="gps-editor-note" role="status">{gpsNote}</span>}
                </div>
              )}
              <div className="form-grid">
                {kind === "students" && section.title === "Hồ sơ học vụ" && (
                  <FacultyClassPicker
                    session={session}
                    facultyField="faculty"
                    classField="className"
                    facultyLabel="Khoa"
                    classLabel="Lớp"
                    defaultFaculty={creating ? "" : String(data.faculty ?? "")}
                    defaultClass={creating ? "" : String(data.className ?? "")}
                    required
                    disabled={busy}
                    facultyError={fieldErrors.faculty}
                    classError={fieldErrors.className}
                  />
                )}
                {kind === "activities" && section.title === "Đối tượng và cách ghi danh" && (
                  <FacultyClassPicker
                    session={session}
                    facultyField="eligibleFaculty"
                    classField="eligibleClassName"
                    facultyLabel="Khoa được tham gia (tùy chọn)"
                    classLabel="Lớp được tham gia (tùy chọn)"
                    defaultFaculty={creating ? "" : String(data.eligibleFaculty ?? "")}
                    defaultClass={creating ? "" : String(data.eligibleClassName ?? "")}
                    disabled={busy}
                    facultyError={fieldErrors.eligibleFaculty}
                    classError={fieldErrors.eligibleClassName}
                    facultyHint="Chọn khoa từ danh mục hoặc để trống để mở cho mọi khoa."
                    classHint="Chỉ hiển thị các lớp thuộc khoa đã chọn."
                  />
                )}
                {section.fields.map(([name, label, full]) => {
                  const date = name.endsWith("At") || name === "registrationDeadline";
                  const numeric = name === "capacity" || name === "creditSessions" || name === "allowedRadiusMeters";
                  const coordinate = name === "latitude" || name === "longitude";
                  let value = creating && !cloning ? "" : date && cloning ? "" : String(data[name] ?? "");
                  if (date && value)
                    value = new Date(new Date(value).getTime() + 7 * 3600000)
                      .toISOString()
                      .slice(0, 16);
                  return (
                    <div
                      key={name}
                      className={"field" + (full ? " field-full" : "")}
                    >
                      <label htmlFor={name}>{label}</label>
                      {date ? (
                        <DateTimeInput id={name} name={name} label={label} defaultValue={value}
                          optional={name === "registrationDeadline"} invalid={!!fieldErrors[name]?.length} />
                      ) : name === "enrollmentMode" || name === "workCategory" || name === "workIntensity" || name === "genderEligibility" || name === "gender" ? (
                        (() => {
                          const options = name === "workCategory"
                            ? workCategories
                            : name === "workIntensity"
                              ? workIntensities
                              : name === "genderEligibility"
                                ? genderEligibilities
                                : name === "gender"
                                  ? studentGenders
                                  : enrollmentModes;
                          const fallback = name === "workCategory"
                            ? "CampusCleaning"
                            : name === "workIntensity"
                              ? "Mixed"
                              : name === "genderEligibility"
                                ? "All"
                                : name === "gender"
                                  ? ""
                                  : "SelfRegistration";
                          const lockedGender = name === "genderEligibility" && !creating && Number(data.registeredCount) > 0;
                          return (
                            <select id={name} name={name}
                              defaultValue={value || fallback}
                              disabled={lockedGender}
                              aria-invalid={Boolean(fieldErrors[name]?.length)}
                              aria-describedby={fieldErrors[name]?.length ? name + "-error" : undefined}>
                              {name === "gender" && <option value="">Chưa cập nhật</option>}
                              {Object.entries(options).map(([mode, label]) => (
                                <option key={mode} value={mode}>{label}</option>
                              ))}
                            </select>
                          );
                        })()
                      ) : name === "description" || name === "completionCriteria" ? (
                        <textarea
                          id={name}
                          name={name}
                          required={name === "description"}
                          placeholder={placeholders[name]}
                          maxLength={4000}
                          defaultValue={value}
                          aria-invalid={Boolean(fieldErrors[name]?.length)}
                          aria-describedby={fieldErrors[name]?.length ? name + "-error" : undefined}
                        />
                      ) : (
                        <input
                          id={name}
                          name={name}
                          required={!["registrationDeadline", "eligibleFaculty", "eligibleClassName", "major", "cohort", "schoolEmail", "phone", "latitude", "longitude", "allowedRadiusMeters"].includes(name)}
                          placeholder={placeholders[name]}
                          defaultValue={value}
                          type={numeric || coordinate ? "number" : name === "initialPassword" ? "password"
                            : name === "schoolEmail" ? "email" : name === "phone" ? "tel" : "text"}
                          min={name === "latitude" ? -90 : name === "longitude" ? -180 : name === "allowedRadiusMeters" ? 20 : numeric ? 1 : undefined}
                          max={name === "latitude" ? 90 : name === "longitude" ? 180 : name === "allowedRadiusMeters" ? 5000 : numeric ? 2147483647 : undefined}
                          step={coordinate ? "any" : numeric ? "1" : undefined}
                          minLength={name === "initialPassword" ? 6 : coordinate || numeric ? undefined : 1}
                          maxLength={maximumLengths[name]}
                          aria-invalid={Boolean(fieldErrors[name]?.length)}
                          aria-describedby={fieldErrors[name]?.length ? name + "-error" : undefined}
                        />
                      )}
                      {hints[name] && !fieldErrors[name]?.length && (
                        <small>{hints[name]}</small>
                      )}
                      {fieldErrors[name]?.length > 0 && (
                        <span id={name + "-error"} className="error">
                          {fieldErrors[name].join(" ")}
                        </span>
                      )}
                    </div>
                  );
                })}
              </div>
            </div>
          ))}
          {failure && (
            <div className="form-alert">
              <p className="error" role="alert">
                {failure}
              </p>
            </div>
          )}
          <div className="form-footer">
            <Link className="btn" href={"/admin/" + kind}>
              Hủy
            </Link>
            <Button disabled={busy}>
              {busy ? "Đang lưu…" : "Lưu thông tin"}
            </Button>
          </div>
        </form>
      )}
    </>
  );
}
function ChatPanel({ session }: { session: Session }) {
  const composerInput = useRef<HTMLInputElement>(null);
  const thread = useRef<HTMLDivElement>(null);
  const streamController = useRef<AbortController | null>(null);
  const [streaming, setStreaming] = useState(false);
  const [streamPreview, setStreamPreview] = useState<{ question: string; answer: string; processing: boolean } | null>(null);
  const [conversationPage, setConversationPage] = useState(1);
  const [historyPage, setHistoryPage] = useState(1);
  const { data: status, error: statusError } = useData<{ configured: boolean }>(
    "ai/status",
    session,
  );
  const {
    data: conversations,
    error,
    reload,
  } = useData<Page<{ id: string; createdAt: string }>>(
    "ai/conversations?page=" + conversationPage,
    session,
  );
  const [conversationChoice, setConversationChoice] = useState<string | null>(null),
    [failure, setFailure] = useState(""),
    [busy, setBusy] = useState(false),
    [message, setMessage] = useState("");
  // The server orders conversations by last activity and scopes the list to this account.
  const selected = conversationChoice ?? conversations?.items[0]?.id ?? "";
  const { data: history, error: historyError, reload: refresh } = useData<Page<Chat>>(
    selected
      ? "ai/conversations/" + selected + "/messages?page=" + historyPage
      : null,
    session,
  );
  const newestMessageId = history?.items[0]?.messageId;
  useEffect(() => () => streamController.current?.abort(), []);
  useEffect(() => {
    if ((newestMessageId || streamPreview) && thread.current) {
      thread.current.scrollTop = historyPage === 1 ? thread.current.scrollHeight : 0;
    }
  }, [historyPage, newestMessageId, streamPreview]);

  async function create() {
    try {
      const item = await api<{ id: string }>(
        "ai/conversations",
        session,
        "POST",
      );
      setConversationChoice(item.id);
      setConversationPage(1);
      setHistoryPage(1);
      reload();
    } catch (error) {
      setFailure((error as Error).message);
    }
  }
  async function send(event: FormEvent) {
    event.preventDefault();
    if (!selected || busy) return;
    setBusy(true);
    setFailure("");
    try {
      if (streaming) {
        const controller = new AbortController();
        streamController.current = controller;
        setHistoryPage(1);
        setStreamPreview({ question: message, answer: "", processing: false });
        await streamChat(selected, session, message, controller.signal,
          () => setStreamPreview((preview) => preview && (preview.processing ? preview : { ...preview, processing: true })),
          (part) => setStreamPreview((preview) => preview && { ...preview, answer: preview.answer + part }));
      } else {
        await api("ai/conversations/" + selected + "/messages", session, "POST", { message });
      }
      setMessage("");
      setHistoryPage(1);
      refresh();
    } catch (error) {
      setFailure(streamController.current?.signal.aborted ? "Đã dừng nhận phản hồi." : (error as Error).message);
      refresh();
    } finally {
      streamController.current = null;
      setStreamPreview(null);
      setBusy(false);
    }
  }
  async function action(id: string, name: string) {
    setBusy(true);
    setFailure("");
    try {
      await api("ai/actions/" + id + "/" + name, session, "POST");
      refresh();
    } catch (error) {
      setFailure((error as Error).message);
    } finally {
      setBusy(false);
    }
  }
  const samplePrompts = [
    { label: "Số đợt đang mở", question: "Hiện có bao nhiêu đợt lao động đang mở?" },
    {
      label: "Số buổi còn thiếu",
      question: "Tôi còn thiếu bao nhiêu buổi lao động?",
    },
    {
      label: "Đăng ký và điểm danh",
      question: "Quy trình đăng ký và điểm danh lao động như thế nào?",
    },
  ];
  async function startWithPrompt(prompt: string) {
    setMessage(prompt);
    if (selected) composerInput.current?.focus();
    else await create();
  }
  return (
    <>
      <PageHeading
        title="Trợ lý AI"
        icon={MessageSquare}
        className="chat-heading"
        description={status && !status.configured ? (
            <>
              Trợ lý AI chưa được cấu hình. Bạn vẫn có thể đăng ký ở trang{" "}
              <Link href="/student/activities" className="underline">Đợt lao động</Link>.
            </>
          ) : "Tra cứu lịch, số buổi và hướng dẫn đăng ký."}
      />
      <Feedback error={error || statusError} loading={!status} />
      <div className="card chat-shell">
        <div className="chat-head">
          <select
            aria-label="Hội thoại"
            value={selected}
            disabled={busy}
            onChange={(e) => {
              setConversationChoice(e.target.value);
              setHistoryPage(1);
              setFailure("");
            }}
          >
            <option value="">Chọn hội thoại</option>
            {conversations?.items.map((x) => (
              <option key={x.id} value={x.id}>
                {time(x.createdAt)}
              </option>
            ))}
          </select>
          <Button variant="outline" disabled={busy} onClick={create}>
            <Plus size={15} strokeWidth={2} aria-hidden="true" />
            Hội thoại mới
          </Button>
          <label className="chat-stream-option">
            <input type="checkbox" checked={streaming} disabled={busy}
              onChange={(event) => setStreaming(event.target.checked)} />
            Hiện dần câu trả lời
          </label>
          {conversations && (conversations.hasMore || conversationPage > 1) && (
            <section
              aria-label="Phân trang hội thoại"
              className="chat-inline-page"
            >
              <Pagination
                page={conversationPage}
                hasMore={conversations.hasMore}
                onChange={(page) => {
                  setConversationPage(page);
                  setConversationChoice("");
                  setHistoryPage(1);
                  setFailure("");
                }}
              />
            </section>
          )}
        </div>

        {failure && (
          <div className="chat-alert">
            <p role="alert" className="error">
              {failure}
            </p>
          </div>
        )}

        <div
          className="chat-thread"
          ref={thread}
          role="region"
          aria-label="Tin nhắn hội thoại"
          tabIndex={0}
        >
          {!conversations && !error && !selected ? (
            <p role="status" className="status-line">Đang tải hội thoại đã lưu…</p>
          ) : !selected ? (
            <div className="chat-empty">
              <span className="chat-empty-icon" aria-hidden="true">
                <MessageSquare size={22} strokeWidth={1.75} />
              </span>
              <h2>Bắt đầu trò chuyện với Trợ lý AI</h2>
              <p>
                Mở hội thoại đã lưu ở trên hoặc chọn một gợi ý bên dưới.
              </p>
            </div>
          ) : (
            <>
              <Feedback error={historyError} loading={!history} />
              {history && history.items.length === 0 && !streamPreview && (
                <div className="chat-empty compact">
                  <p>Nhập câu hỏi hoặc chọn một gợi ý bên dưới.</p>
                </div>
              )}
              {history?.items
                .slice()
                .reverse()
                .map((turn) => (
                  <article className="chat-exchange" key={turn.messageId}>
                    <div className="msg-row user">
                      <span className="msg-who">Bạn</span>
                      <p className="message msg-user">{turn.question}</p>
                    </div>
                    <div className="msg-row assistant">
                      <span className="msg-who">
                        <Sparkles
                          size={12}
                          strokeWidth={2}
                          aria-hidden="true"
                        />
                        Trợ lý AI
                      </span>
                      <div className="msg-assistant">
                        <p className="message">
                          {turn.answer ??
                            (turn.errorCode
                              ? "Tin nhắn gặp lỗi. Vui lòng thử lại."
                              : "Phản hồi chưa hoàn tất.")}
                        </p>
                        {turn.cardsJson && (
                          <VerifiedCards json={turn.cardsJson} />
                        )}
                        {turn.citations && turn.citations.length > 0 && (
                          <div className="row" style={{ marginTop: "10px" }}>
                            {turn.citations.map((source) => (
                              <span className="citation" key={source.chunkId}>
                                {source.isDemo ? "Tài liệu mẫu · " : ""}
                                {source.isDemo ? source.title.replace(/ DEMO$/, "") : source.title} · {source.section} · v
                                {source.version}
                              </span>
                            ))}
                          </div>
                        )}
                        {turn.pendingAction && (
                          <div className="card pending-card">
                            <div className="activity-head">
                              <h2>{activityTitle(turn.pendingAction.activity.title)}</h2>
                              <span className="badge status-registered">
                                {labels[turn.pendingAction.state]}
                              </span>
                            </div>
                            <p>
                              {time(turn.pendingAction.activity.startAt)} –{" "}
                              {time(turn.pendingAction.activity.endAt)}
                              <br />
                              {activityLocation(turn.pendingAction.activity.location)} ·{" "}
                              {laborCreditLabel(turn.pendingAction.activity.creditSessions)}
                            </p>
                            <small>
                              Hạn xác nhận:{" "}
                              {time(turn.pendingAction.expiresAt)}
                            </small>
                            {turn.pendingAction.state === "Pending" && (
                              <div
                                className="row"
                                style={{ marginTop: "12px" }}
                              >
                                <Button
                                  className="sm"
                                  disabled={busy}
                                  onClick={() =>
                                    action(turn.pendingAction!.id, "confirm")
                                  }
                                >
                                  Xác nhận đăng ký
                                </Button>
                                <Button
                                  className="sm"
                                  disabled={busy}
                                  variant="outline"
                                  onClick={() =>
                                    action(turn.pendingAction!.id, "decline")
                                  }
                                >
                                  Từ chối
                                </Button>
                              </div>
                            )}
                          </div>
                        )}
                      </div>
                    </div>
                  </article>
                ))}
              {streamPreview && (
                <article className="chat-exchange">
                  <div className="msg-row user">
                    <span className="msg-who">Bạn</span>
                    <p className="message msg-user">{streamPreview.question}</p>
                  </div>
                  <div className="msg-row assistant">
                    <span className="msg-who">Trợ lý AI</span>
                    <div className="msg-assistant">
                      {streamPreview.answer
                        ? <p className="message">{streamPreview.answer}</p>
                        : <p className="message" role="status">
                          {streamPreview.processing ? "Đang xử lý và kiểm tra phản hồi…" : "Đang gửi câu hỏi…"}
                        </p>}
                    </div>
                  </div>
                </article>
              )}
              {history && (history.hasMore || historyPage > 1) && (
                <section
                  aria-label="Phân trang tin nhắn"
                  className="chat-history-page"
                >
                  <small>Lịch sử tin nhắn</small>
                  <Pagination
                    page={historyPage}
                    hasMore={history.hasMore}
                    onChange={setHistoryPage}
                  />
                </section>
              )}
            </>
          )}
        </div>

        <div className="chat-footer">
          <div className="prompt-chips" role="group" aria-label="Câu hỏi gợi ý">
            {samplePrompts.map(({ label, question }) => (
              <button
                key={question}
                type="button"
                className="prompt-chip"
                disabled={busy || (!selected && !conversations && !error)}
                onClick={() => startWithPrompt(question)}
              >
                <Sparkles size={14} strokeWidth={1.75} aria-hidden="true" />
                {label}
              </button>
            ))}
          </div>
          {selected && (
            <form className="chat-composer" onSubmit={send}>
              <input
                ref={composerInput}
                aria-label="Câu hỏi"
                value={message}
                onChange={(e) => setMessage(e.target.value)}
                required
                maxLength={4000}
                placeholder="Nhập câu hỏi về đợt lao động, lịch cá nhân hoặc quy trình…"
              />
              <Button disabled={busy || !status?.configured}>
                <Send size={15} strokeWidth={2} aria-hidden="true" />
                {busy ? "Đang trả lời…" : "Gửi"}
              </Button>
              {streamPreview && (
                <Button type="button" variant="outline" onClick={() => streamController.current?.abort()}>
                  Dừng
                </Button>
              )}
            </form>
          )}
        </div>
      </div>
    </>
  );
}
function VerifiedCards({ json }: { json: string }) {
  let cards: { kind: string; data: Record<string, unknown> }[];
  try {
    cards = JSON.parse(json);
  } catch {
    return <p>Không đọc được thẻ dữ liệu.</p>;
  }
  return (
    <>
      {cards.filter((card) => card.kind !== "hours").map((card, index) =>
        card.kind === "laborTotals" ? (
          <p key={index}>
            <strong>{laborCreditLabel(Number(card.data.totalRecognizedSessions))}</strong> ·{" "}
            {String(card.data.completedCount)} đợt hoàn thành
            {typeof card.data.requiredSessions === "number" && typeof card.data.remainingSessions === "number" && (
              <>
                <br />
                Mốc tham khảo {card.data.requiredSessions} buổi · {card.data.remainingSessions === 0
                  ? "Đã đủ buổi"
                  : `Còn thiếu ${formatSessions(card.data.remainingSessions)} buổi`}
              </>
            )}
            {card.data.requiredSessions === null && <> · Chưa cấu hình mốc cần đạt</>}
          </p>
        ) : (
          <div key={index}>
            {(
              (card.data.items as Record<string, unknown>[] | undefined) ?? [
                card.data,
              ]
            ).map((item, i) => (
              <p key={i}>
                <Link
                  href={
                    "/student/activities/" + String(item.id ?? item.activityId)
                  }
                >
                  {activityTitle(String(item.title ?? "Đợt lao động"))}
                </Link>
                {item.startAt ? (
                  <>
                    <br />
                    <small>{time(String(item.startAt))}</small>
                  </>
                ) : null}
                {item.remainingSlots !== undefined && (
                  <>
                    <br />
                    {String(item.remainingSlots)} chỗ còn lại
                  </>
                )}
                {typeof item.location === "string" && (
                  <>
                    <br />
                    {activityLocation(item.location)}
                  </>
                )}
                {typeof item.creditSessions === "number" && (
                  <>
                    <br />
                    {laborCreditLabel(item.creditSessions)}
                  </>
                )}
                {item.status ? (
                  <>
                    <br />
                    {labels[String(item.status)] ?? String(item.status)}
                  </>
                ) : null}
              </p>
            ))}
          </div>
        ),
      )}
    </>
  );
}
