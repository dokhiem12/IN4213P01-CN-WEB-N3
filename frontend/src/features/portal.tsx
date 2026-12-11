"use client";
import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useEffect, useRef, useState, type FormEvent } from "react";
import {
  ArrowRight,
  Briefcase,
  CalendarDays,
  CheckCircle2,
  ChevronRight,
  Clock,
  ClipboardList,
  FileText,
  MapPin,
  Plus,
  Send,
  Search,
  UserPlus,
  Users,
  GraduationCap,
  LayoutDashboard,
  LogOut,
  MessageSquare,
  Sparkles,
  Activity as UsageIcon,
  UserRound,
  type LucideIcon,
} from "lucide-react";
import { BackLink } from "@/components/ui/back-link";
import { Button } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeading } from "@/components/ui/page-heading";
import { useSession } from "@/features/auth-context";
import { Login } from "@/features/login";
import { Recommendations } from "@/features/recommendations";
import { AiUsagePanel } from "@/features/ai-usage";
import { ParticipationActions, type ParticipationAction } from "@/features/participation-actions";
import { RosterAssignment } from "@/features/roster-assignment";
import { ActivityCancellation } from "@/features/activity-cancellation";
import { streamChat } from "@/lib/chat-stream";
import {
  activityPhases,
  api,
  ApiError,
  enrollmentModes,
  formatSessions,
  laborCreditLabel,
  labels,
  time,
  type Session,
  type Page,
  type Activity,
  type Student,
  type History,
  type Chat,
  type StudentDashboard,
  type AdminDashboard,
} from "@/lib/api";

const navIcons: Record<string, LucideIcon> = {
  dashboard: LayoutDashboard,
  students: GraduationCap,
  activities: Briefcase,
  "ai-usage": UsageIcon,
  registrations: ClipboardList,
  recommendations: Sparkles,
  profile: UserRound,
  chat: MessageSquare,
};
export function Portal() {
  const { session, setSession } = useSession();
  const router = useRouter();
  const path = usePathname();
  useEffect(() => {
    const clear = () => {
      setSession(null);
      router.replace("/login");
    };
    window.addEventListener("session-expired", clear);
    return () => window.removeEventListener("session-expired", clear);
  }, [router, setSession]);
  if (!session)
    return (
      <Login
        onLogin={(value) => {
          setSession(value);
          router.replace("/" + value.account.role.toLowerCase() + "/dashboard");
        }}
      />
    );
  const role = session.account.role.toLowerCase();
  const links =
    role === "admin"
      ? [
        ["dashboard", "Tổng quan"],
        ["students", "Sinh viên"],
        ["activities", "Đợt lao động"],
        ["ai-usage", "Thống kê AI"],
      ]
      : [
        ["dashboard", "Tổng quan"],
        ["activities", "Đợt lao động"],
        ["registrations", "Lao động của tôi"],
        ["recommendations", "Gợi ý phù hợp"],
        ["profile", "Hồ sơ"],
        ["chat", "Trợ lý AI"],
      ];
  const valid = path.startsWith("/" + role + "/");
  const isChat = role === "student" && path === "/student/chat";
  return (
    <div className={isChat ? "shell shell--chat" : "shell"}>
      <aside className="portal-sidebar">
        <Link className="brand" href={"/" + role + "/dashboard"}>
          <span className="brand-mark" aria-hidden="true">
            <GraduationCap size={19} />
          </span>
          <span>Lao động sinh viên</span>
        </Link>
        <nav aria-label="Điều hướng chính" className={role === "admin" ? "portal-nav-admin" : undefined}>
          {links.map(([url, label]) => {
            const Icon = navIcons[url] ?? LayoutDashboard;
            const href = "/" + role + "/" + url;
            const selected = path === href || path.startsWith(href + "/");
            return (
              <Link
                className={selected ? "active" : undefined}
                aria-current={selected ? "page" : undefined}
                key={url}
                href={href}
              >
                <Icon size={16} strokeWidth={1.75} aria-hidden="true" />
                {label}
              </Link>
            );
          })}
        </nav>
        <p className="side-note"><small>Hệ thống DEMO</small></p>
      </aside>
      <div className="workspace-col">
        <header className="topbar">
          <span className="role-chip">
            {role === "admin" ? "Quản trị viên" : "Sinh viên"}
          </span>
          <div className="topbar-right">
            <span className="user">
              <span className="avatar" aria-hidden="true">
                {session.account.username.slice(0, 1).toUpperCase()}
              </span>
              <span>{session.account.username}</span>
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
        <main className={isChat ? "chat-workspace" : undefined}>
          {valid ? (
            <Workspace key={path} path={path} session={session} />
          ) : (
            <p>Chọn một mục trong thanh điều hướng để tiếp tục.</p>
          )}
        </main>
      </div>
    </div>
  );
}
function Workspace({ path, session }: { path: string; session: Session }) {
  const parts = path.split("/").filter(Boolean);
  const admin = session.account.role === "Admin";
  const section = parts[1];
  const id = parts[2];
  if (section === "ai-usage" && admin) return <AiUsagePanel key={session.account.id} session={session} />;
  if (section === "recommendations" && !admin) return <Recommendations key={session.account.id} session={session} />;
  if (section === "chat") return <ChatPanel session={session} />;
  if (section === "dashboard") return <Dashboard session={session} />;
  if (section === "profile") return <Profile session={session} />;
  if (section === "registrations" || parts[3] === "registrations")
    return <Registrations session={session} activityId={id} />;
  if (section === "students")
    return id ? (
      <Editor session={session} kind="students" id={id} />
    ) : (
      <Students session={session} />
    );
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
function useData<T>(path: string | null, session: Session) {
  const key = session.account.id + "/" + path;
  const [response, setResponse] = useState<{ key: string; data: T | null; error: string } | null>(null);
  const [revision, setRevision] = useState(0);
  useEffect(() => {
    if (!path) return;
    let active = true;
    api<T>(path, session)
      .then((value) => {
        if (active) {
          setResponse({ key, data: value, error: "" });
        }
      })
      .catch((error) => {
        if (active) setResponse({ key, data: null, error: error.message });
      });
    return () => {
      active = false;
    };
  }, [path, key, session, revision]);
  return {
    data: response?.key === key ? response.data : null,
    error: response?.key === key ? response.error : "",
    reload: () => setRevision((x) => x + 1),
  };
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
// Extra lifecycle hint shown next to the stored status only when it adds information.
function PhaseChip({ activity }: { activity: Activity }) {
  const phase = activity.phase;
  if (phase !== "RosterLocked" && phase !== "InProgress" && phase !== "AwaitingResults") return null;
  return <span className="badge phase-chip">{activityPhases[phase]}</span>;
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
  const block = showAvailability && activity.status === "Open" ? activity.registrationBlockCode : null;
  const status = block ? labels[block] : labels[activity.status];
  return (
    <article className="card activity-card">
      <div className="activity-head">
        <span className="badge-group">
          <span className={"badge status-" + (block ? "closed" : activity.status.toLowerCase())}>
            {status}
          </span>
          <PhaseChip activity={activity} />
        </span>
        <span className="hours-chip">{laborCreditLabel(activity.creditSessions)}</span>
      </div>
      <h2>
        <Link href={base + "/" + activity.id}>{activity.title}</Link>
      </h2>
      <ul className="meta">
        <li>
          <CalendarDays size={14} strokeWidth={1.75} aria-hidden="true" />
          <span>{time(activity.startAt)}</span>
        </li>
        <li>
          <MapPin size={14} strokeWidth={1.75} aria-hidden="true" />
          <span>{activity.location}</span>
        </li>
      </ul>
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
        <Link
          className="btn sm"
          href={base + "/" + activity.id}
        >
          Xem chi tiết
        </Link>
      </div>
    </article>
  );
}
function Activities({ session, admin }: { session: Session; admin: boolean }) {
  const [search, setSearch] = useState(""),
    [query, setQuery] = useState(""),
    [status, setStatus] = useState(""),
    [page, setPage] = useState(1);
  const base = admin ? "admin/activities" : "activities";
  const { data, error } = useData<Page<Activity>>(
    base +
    "?search=" +
    encodeURIComponent(query) +
    "&page=" +
    page +
    (status ? "&status=" + status : ""),
    session,
  );
  return (
    <>
      <PageHeading
        title="Đợt lao động"
        description={admin ? "Quản lý lịch, sức chứa và trạng thái các đợt lao động." : "Tra cứu lịch, địa điểm và số chỗ hiện tại."}
        icon={Briefcase}
        actions={admin && (
          <Link className="btn primary" href="/admin/activities/new">
            <Plus size={16} aria-hidden="true" />
            Tạo đợt
          </Link>
        )}
      />
      <div className="filter-card">
        <form
          className="filter activity-filter"
          onSubmit={(e) => {
            e.preventDefault();
            setQuery(search);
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
          <select
            aria-label="Trạng thái"
            value={status}
            onChange={(e) => {
              setStatus(e.target.value);
              setPage(1);
            }}
          >
            <option value="">Mọi trạng thái</option>
            {(admin
              ? ["Draft", "Open", "Closed", "Completed", "Cancelled"]
              : ["Open", "Closed", "Completed", "Cancelled"]
            ).map((s) => (
              <option key={s} value={s}>
                {labels[s]}
              </option>
            ))}
          </select>
          <Button>Tìm kiếm</Button>
        </form>
      </div>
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
  );
}
function ActivityDetail({ session, id }: { session: Session; id: string }) {
  const admin = session.account.role === "Admin";
  const base = admin ? "admin/activities" : "activities";
  const { data, error, reload } = useData<Activity>(base + "/" + id, session);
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
      <BackLink href={admin ? "/admin/activities" : "/student/activities"}>
        Về danh sách đợt lao động
      </BackLink>
      <Feedback error={error} loading={!data} />
      {data && (
        <>
          <PageHeading title={data.title} icon={Briefcase} actions={
            <span className="badge-group">
              <span className={"badge status-" + data.status.toLowerCase()}>{labels[data.status]}</span>
              <PhaseChip activity={data} />
            </span>
          } />
          {data.cancellationReason && (
            <div className="note-box" role="status">
              <strong>Đợt đã hủy{data.cancelledAt ? " lúc " + time(data.cancelledAt) : ""}</strong>
              <p>{data.cancellationReason}</p>
            </div>
          )}
          <div className="activity-detail-layout">
            <section className="card activity-detail-body">
              <h2>Thông tin đợt lao động</h2>
              <p className="message">{data.description}</p>
              {data.completionCriteria && (
                <>
                  <h3>Tiêu chí hoàn thành</h3>
                  <p className="message">{data.completionCriteria}</p>
                </>
              )}
              <div className="detail-grid">
                <div className="detail-item">
                  <span><MapPin size={16} aria-hidden="true" /> Địa điểm</span>
                  <strong>{data.location}</strong>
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
                    {data.status !== "Cancelled" && (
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
                    {data.status === "Closed" && (
                      <Button variant="outline" disabled={busy} onClick={() => action("complete")}>
                        Hoàn tất đợt
                      </Button>
                    )}
                  </>
                ) : (
                  <Button
                    disabled={busy || !!data.registrationBlockCode}
                    onClick={() => action("registrations")}
                  >
                    {data.registrationBlockCode
                      ? labels[data.registrationBlockCode]
                      : "Đăng ký tham gia"}
                  </Button>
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
// The backend enforces the 24-hour rule; this text only warns the student before they commit.
function registrationPrompt(activity: Activity | null | undefined) {
  const deadline = activity?.selfCancellationDeadline;
  if (deadline && activity?.observedAt && new Date(deadline) <= new Date(activity.observedAt))
    return "Đợt bắt đầu trong vòng 24 giờ nên sau khi đăng ký bạn sẽ không thể tự hủy. Vẫn đăng ký?";
  return deadline
    ? `Xác nhận đăng ký đợt lao động này? Bạn có thể tự hủy đến ${time(deadline)}.`
    : "Xác nhận đăng ký đợt lao động này?";
}
function dateParts(value: string) {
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
function Dashboard({ session }: { session: Session }) {
  const admin = session.account.role === "Admin";
  const adminResponse = useData<AdminDashboard>(admin ? "admin/dashboard" : null, session);
  const studentResponse = useData<StudentDashboard>(admin ? null : "students/me/dashboard", session);
  const adminData = adminResponse.data;
  const studentData = studentResponse.data;
  const { data, error } = admin ? adminResponse : studentResponse;
  const completionRate =
    data && data.registrationCount > 0
      ? Math.round((data.completedCount / data.registrationCount) * 100)
      : 0;
  const metrics: [string, number | undefined, LucideIcon, string][] = admin
    ? [
      ["Sinh viên", adminData?.studentCount, Users, "Hồ sơ đang quản lý"],
      ["Đợt lao động", adminData?.activityCount, Briefcase, "Tổng số đợt đã tạo"],
      ["Lượt đăng ký", data?.registrationCount, FileText, "Tổng lượt tham gia"],
      [
        "Lượt hoàn thành",
        data?.completedCount,
        CheckCircle2,
        data?.registrationCount
          ? `Đạt ${completionRate}% lượt đăng ký`
          : "Chưa có lượt đăng ký",
      ],
    ]
    : [
      ["Buổi đã công nhận", studentData?.totalRecognizedSessions, Clock, "Tổng số buổi hợp lệ"],
      ["Đợt đã đăng ký", data?.registrationCount, FileText, "Tổng số đợt tham gia"],
      ["Đã hoàn thành", data?.completedCount, CheckCircle2, "Đã xác nhận kết quả"],
      ["Sắp tham gia", studentData?.upcomingCount, CalendarDays, "Lịch trong thời gian tới"],
    ];
  const recentStatuses = adminData ? ["Open", "Draft", "Closed", "Completed", "Cancelled"].map((s) => ({
    code: s,
    label: labels[s],
    count: adminData.recentActivities.filter((a) => a.status === s).length,
  })) : [];
  return (
    <>
      {admin ? (
        <PageHeading
          className="dashboard-heading-admin"
          title="Tổng quan"
          icon={LayoutDashboard}
          description="Quản lý các đợt lao động và theo dõi kết quả."
          actions={
            <>
              <Link className="btn" href="/admin/students/new">
                <UserPlus size={15} strokeWidth={1.75} aria-hidden="true" />
                Thêm sinh viên
              </Link>
              <Link className="btn primary" href="/admin/activities/new">
                <Plus size={15} strokeWidth={2} aria-hidden="true" />
                Tạo đợt
              </Link>
            </>
          }
        />
      ) : (
        <div className="top dashboard-heading-student">
          <div>
            <h1>Tổng quan</h1>
            <p>Theo dõi lịch tham gia và số buổi đã được công nhận.</p>
          </div>
          <div className="row">
            <Link className="btn" href="/student/chat">
              <MessageSquare size={15} strokeWidth={1.75} aria-hidden="true" />
              Hỏi Trợ lý AI
            </Link>
            <Link className="btn primary" href="/student/activities">
              <Briefcase size={15} strokeWidth={1.75} aria-hidden="true" />
              Tìm đợt lao động
            </Link>
          </div>
        </div>
      )}
      <Feedback error={error} loading={!data} />
      {admin && !!adminData?.awaitingResultsCount && (
        <div className="note-box" role="status">
          <p>
            <strong>{adminData.awaitingResultsCount} đợt đã kết thúc đang chờ xử lý kết quả.</strong>{" "}
            Hoàn tất điểm danh và công nhận để chốt đợt.{" "}
            <Link href="/admin/activities">Xem danh sách đợt</Link>
          </p>
        </div>
      )}
      {data && (
        <>
          <div className="stats">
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
          {studentData?.cancelledActivities && studentData.cancelledActivities.length > 0 && (
            <section className="card activity-cancellation-notices" aria-labelledby="activity-cancellation-notice-title">
              <h2 id="activity-cancellation-notice-title">Thông báo hủy đợt</h2>
              <ul className="roster-outcomes">
                {studentData.cancelledActivities.map(item => (
                  <li key={item.id}>
                    <Link href={"/student/activities/" + item.activityId}>{item.title}</Link>
                    <span>{item.activityCancellationReason}</span>
                  </li>
                ))}
              </ul>
            </section>
          )}
          {studentData && (
            <Link className="dash-banner" href="/student/recommendations">
              <span className="dash-banner-icon"><Sparkles size={21} aria-hidden="true" /></span>
              <span>
                <strong>Gợi ý đợt phù hợp</strong>
                <span className="dash-banner-description">Tìm hoạt động theo thời gian rảnh của bạn.</span>
              </span>
              <ArrowRight className="dash-banner-arrow" size={20} aria-hidden="true" />
            </Link>
          )}
          {admin ? (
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
                  {adminData?.recentActivities.length ? (
                    <ul className="recent-list">
                      {adminData.recentActivities.map((x) => {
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
                                  {x.title}
                                </Link>
                                <span
                                  className={
                                    "badge status-" + x.status.toLowerCase()
                                  }
                                >
                                  {labels[x.status]}
                                </span>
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
                                  {time(x.startAt)}
                                </span>
                                <span>
                                  <MapPin
                                    size={13}
                                    strokeWidth={1.75}
                                    aria-hidden="true"
                                  />
                                  {x.location}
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
                  <div className="progress-row">
                    <span className="progress-pct">{completionRate}%</span>
                    <small>
                      {data.completedCount} / {data.registrationCount} lượt
                    </small>
                  </div>
                  <div className="meter" aria-hidden="true">
                    <span style={{ width: completionRate + "%" }} />
                  </div>
                  <p className="stat-sub">Trạng thái các đợt được tạo gần đây</p>
                  <div className="status-breakdown">
                    {recentStatuses.map((item) => (
                      <div className="breakdown-item" key={item.code}>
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
          ) : (
            <div className="dash-grid">
              <div className="dash-main">
                <section className="card">
                  <div className="panel-head">
                    <h2>Lịch sắp tới</h2>
                    <Link className="panel-link" href="/student/registrations">
                      Lao động của tôi
                      <ChevronRight size={14} strokeWidth={2} aria-hidden="true" />
                    </Link>
                  </div>
                  {studentData?.upcoming.length ? (
                    <ul className="upcoming-list">
                      {studentData.upcoming.map((x) => {
                        const d = dateParts(x.startAt);
                        return (
                          <li className="upcoming-item" key={x.id}>
                            <div className="date-tile" aria-hidden="true">
                              <span>{d.month}</span>
                              <strong>{d.day}</strong>
                            </div>
                            <div className="upcoming-info">
                              <Link
                                className="cell-title"
                                href={"/student/activities/" + x.activityId}
                              >
                                {x.title}
                              </Link>
                              <div className="cell-meta">
                                <span>
                                  <Clock
                                    size={13}
                                    strokeWidth={1.75}
                                    aria-hidden="true"
                                  />
                                  {time(x.startAt)}
                                </span>
                                <span>
                                  <MapPin
                                    size={13}
                                    strokeWidth={1.75}
                                    aria-hidden="true"
                                  />
                                  {x.location}
                                </span>
                              </div>
                            </div>
                            <Link
                              className="btn sm"
                              href={"/student/activities/" + x.activityId}
                            >
                              Chi tiết
                            </Link>
                          </li>
                        );
                      })}
                    </ul>
                  ) : (
                    <p>Bạn chưa có lịch sắp tham gia.</p>
                  )}
                </section>
              </div>
              <div className="dash-side">
                <section className="card">
                  <div className="panel-head">
                    <h2>Tiến độ tham gia</h2>
                  </div>
                  <div className="progress-row">
                    <span className="progress-pct">{completionRate}%</span>
                    <small>
                      {data.completedCount} / {data.registrationCount} đợt hoàn thành
                    </small>
                  </div>
                  <div className="meter" aria-hidden="true">
                    <span style={{ width: completionRate + "%" }} />
                  </div>
                  <small className="stat-sub">
                    Tổng cộng {laborCreditLabel(studentData?.totalRecognizedSessions ?? null)} đã được công nhận.
                  </small>
                </section>
                <section className="card">
                  <div className="panel-head">
                    <h2>Truy cập nhanh</h2>
                  </div>
                  <ul className="quick-links">
                    <li>
                      <Link href="/student/registrations">
                        <ClipboardList size={16} strokeWidth={1.75} aria-hidden="true" />
                        <span>Xem lịch sử lao động</span>
                        <ChevronRight size={15} className="quick-arrow" aria-hidden="true" />
                      </Link>
                    </li>
                    <li>
                      <Link href="/student/profile">
                        <UserRound size={16} strokeWidth={1.75} aria-hidden="true" />
                        <span>Xem hồ sơ sinh viên</span>
                        <ChevronRight size={15} className="quick-arrow" aria-hidden="true" />
                      </Link>
                    </li>
                  </ul>
                </section>
              </div>
            </div>
          )}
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
        <div className="profile-layout">
          <section className="card profile-card">
            <div className="profile">
              <span className="avatar large" aria-hidden="true">
                {data.fullName.slice(0, 1).toUpperCase()}
              </span>
              <div>
                <h2>{data.fullName}</h2>
                <span className="code-chip">{data.studentCode}</span>
              </div>
            </div>
            <dl className="profile-details">
              <div><dt>Lớp</dt><dd>{data.className}</dd></div>
              <div><dt>Khoa</dt><dd>{data.faculty}</dd></div>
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
      )}
    </>
  );
}
function Students({ session }: { session: Session }) {
  const [page, setPage] = useState(1);
  const { data, error } = useData<Page<Student>>(
    "admin/students?page=" + page,
    session,
  );
  return (
    <>
      <PageHeading title="Sinh viên" icon={Users}
        description="Danh sách hồ sơ sinh viên và số buổi lao động đã công nhận."
        actions={
          <Link className="btn primary" href="/admin/students/new">
            <UserPlus size={15} strokeWidth={1.75} aria-hidden="true" />
            Thêm sinh viên
          </Link>
        }
      />
      <Feedback error={error} loading={!data} />
      {data && data.items.length === 0 && <EmptyState icon={Users}>Chưa có sinh viên.</EmptyState>}
      {data && data.items.length > 0 && (
        <div className="card scroll record-list">
          <table aria-label="Danh sách sinh viên" role="table">
            <thead>
              <tr>
                <th>Mã sinh viên</th>
                <th>Họ tên</th>
                <th>Lớp / khoa</th>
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
                      <span className="cell-title">{x.fullName}</span>
                    </span>
                  </td>
                  <td role="cell" data-label="Lớp / khoa">
                    <span className="cell-title">{x.className}</span>
                    <div className="cell-sub">{x.faculty}</div>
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
    [busy, setBusy] = useState(false);
  const base = "admin/activities/" + activityId + "/registrations";
  const { data, error, reload } = useData<Page<History>>(
    (activityId ? base : "students/me/registrations") + "?page=" + page,
    session,
  );
  const activityResponse = useData<Activity>(activityId ? "admin/activities/" + activityId : null, session);
  const activity = activityResponse.data;
  // Phase is derived on the server clock, so the UI agrees with what the API will accept.
  const started = activity?.phase === "InProgress" || activity?.phase === "AwaitingResults";
  const ended = activity?.phase === "AwaitingResults";
  const locked = activity?.status === "Completed" || activity?.status === "Cancelled";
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
  async function markUnrecordedAbsent() {
    if (!window.confirm(
      "Ghi vắng cho mọi sinh viên chưa có check-in, check-out hoặc điểm danh? Người đã có ghi nhận được giữ nguyên.",
    )) return;
    setBusy(true);
    setFailure("");
    setMessage("");
    try {
      const result = await api<{ markedCount: number }>(
        "admin/activities/" + activityId + "/attendance/mark-unrecorded-absent", session, "POST");
      setMessage(result.markedCount > 0
        ? `Đã ghi vắng ${result.markedCount} sinh viên chưa điểm danh.`
        : "Không còn sinh viên nào chưa điểm danh.");
      reload();
    } catch (error) {
      setFailure((error as Error).message);
    } finally {
      setBusy(false);
    }
  }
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
          ? "Ghi nhận điểm danh và công nhận kết quả lao động cho sinh viên tham gia."
          : "Theo dõi các đợt đã đăng ký, trạng thái điểm danh và số buổi được công nhận."}
        icon={ClipboardList}
        actions={activityId ? (
          ended && !locked && (
            <Button variant="outline" disabled={busy} onClick={() => void markUnrecordedAbsent()}>
              Ghi vắng người chưa điểm danh
            </Button>
          )
        ) : (
          <Link className="btn primary" href="/student/activities">
            <Briefcase size={15} strokeWidth={1.75} aria-hidden="true" />
            Tìm đợt lao động
          </Link>
        )}
      />
      <Feedback error={error} loading={!data} />
      {failure && <p className="error" role="alert">{failure}</p>}
      {message && <p className="success" role="status">{message}</p>}
      {data && data.items.length === 0 && <EmptyState icon={ClipboardList}>Chưa có đăng ký.</EmptyState>}
      {data && data.items.length > 0 && (
        <div className="card scroll record-list">
          <table aria-label={activityId ? "Danh sách điểm danh" : "Lịch sử đăng ký"} role="table">
            <thead>
              <tr>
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
                  <td role="cell" className="record-title">
                    {activityId ? (
                      <>
                        <span className="cell-title">{x.fullName}</span>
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
                          {x.title}
                        </Link>
                        <div className="cell-meta">
                          <span>
                            <CalendarDays
                              size={13}
                              strokeWidth={1.75}
                              aria-hidden="true"
                            />
                            {time(x.startAt)}
                          </span>
                          <span>
                            <MapPin
                              size={13}
                              strokeWidth={1.75}
                              aria-hidden="true"
                            />
                            {x.location}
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
                    {x.checkedOutAt && <div className="cell-sub">Check-out {time(x.checkedOutAt)}</div>}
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
                  </td>
                  <td role="cell" data-label="Thao tác" className="record-actions">
                    {activityId && activity && !locked && x.status !== "Cancelled" && (
                      <ParticipationActions record={x} busy={busy} started={started}
                        update={(action) => update(x.id, action)} />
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
    </>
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
  const creating = id === "new";
  const endpoint = "admin/" + kind + (creating ? "" : "/" + id);
  const { data, error } = useData<Record<string, string | number | null>>(
    creating ? "auth/me" : endpoint,
    session,
  );
  const [failure, setFailure] = useState(""),
    [busy, setBusy] = useState(false);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({});
  const needsSessionCredit = kind === "activities" && !creating && data?.creditSessions === null;
  const maximumLengths: Record<string, number> = {
    studentCode: 40, username: 100, initialPassword: 256, fullName: 150,
    className: 100, faculty: 120, title: 200, description: 4000, location: 300,
    eligibleClassName: 100, eligibleFaculty: 120, completionCriteria: 4000,
  };
  const placeholders: Record<string, string> = {
    studentCode: "vd. SV2026001",
    username: "vd. sv.nguyenvana",
    initialPassword: "Tối thiểu 12 ký tự",
    fullName: "vd. Nguyễn Văn An",
    className: "vd. CNTT1",
    faculty: "vd. Công nghệ thông tin",
    title: "vd. Vệ sinh khuôn viên khu A",
    description: "Mô tả ngắn gọn công việc, dụng cụ cần chuẩn bị và yêu cầu tham gia…",
    location: "vd. Sân trường khu A",
    capacity: "vd. 30",
    creditSessions: "vd. 2",
  };
  const hints: Record<string, string> = {
    initialPassword: "Mật khẩu ban đầu dài 12–256 ký tự.",
    creditSessions: "Nhập số nguyên dương. Sinh viên nhận mức này sau khi được xác nhận hoàn thành.",
    registrationDeadline: "Áp dụng cho sinh viên tự đăng ký. Để trống để nhận đến trước giờ bắt đầu.",
    eligibleFaculty: "Nhập tên khoa như trong hồ sơ sinh viên.",
    eligibleClassName: "Nhập tên lớp như trong hồ sơ sinh viên.",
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
            ["className", "Lớp"],
            ["faculty", "Khoa"],
          ],
        },
      ]
      : [
        {
          title: "Thông tin đợt lao động",
          note: "Tên, địa điểm và mô tả hiển thị công khai khi đợt được mở đăng ký.",
          fields: [
            ["title", "Tên công việc", true],
            ["description", "Mô tả công việc", true],
            ["completionCriteria", "Tiêu chí hoàn thành (tùy chọn)", true],
            ["location", "Địa điểm", true],
          ],
        },
        {
          title: "Thời gian & chỉ tiêu",
          note: "Ngày giờ tính theo múi giờ Việt Nam (UTC+07).",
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
            ["eligibleFaculty", "Khoa được tham gia (tùy chọn)"],
            ["eligibleClassName", "Lớp được tham gia (tùy chọn)"],
          ],
        },
      ];
  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setBusy(true);
    setFailure("");
    setFieldErrors({});
    const values: Record<string, string | number | null> = Object.fromEntries(
      new FormData(event.currentTarget),
    ) as Record<string, string>;
    try {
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
        title={(creating ? "Thêm mới " : "Cập nhật ") + (kind === "students" ? "sinh viên" : "đợt lao động")}
        icon={kind === "students" ? UserRound : CalendarDays}
        description={kind === "students"
          ? creating
            ? "Khởi tạo tài khoản đăng nhập và hồ sơ học vụ cho sinh viên mới."
            : "Cập nhật thông tin lớp, khoa hoặc họ tên sinh viên."
          : creating
            ? "Thiết lập lịch, địa điểm, sức chứa và số buổi công nhận cho đợt mới."
            : "Điều chỉnh thông tin đợt lao động."}
      />
      <Feedback error={error} loading={!data} />
      {needsSessionCredit && (
        <p className="note-box">Đợt chưa có mức công nhận. Cài số buổi tại{" "}
          <Link href={"/" + endpoint}>trang chi tiết đợt</Link>.
        </p>
      )}
      {data && (
        <form className="card form-card" onSubmit={submit}>
          {sections.map((section) => (
            <div className="form-section" key={section.title}>
              <div className="form-section-head">
                <h2>{section.title}</h2>
                <p>{section.note}</p>
              </div>
              <div className="form-grid">
                {section.fields.map(([name, label, full]) => {
                  const date = name.endsWith("At") || name === "registrationDeadline";
                  const numeric = name === "capacity" || name === "creditSessions";
                  let value = creating ? "" : String(data[name] ?? "");
                  if (date && value)
                    value = new Date(new Date(value).getTime() + 7 * 3600000)
                      .toISOString()
                      .slice(0, 16);
                  return (
                    <div
                      key={name}
                      className={"field" + (full ? " field-full" : "")}
                    >
                      <label htmlFor={name}>
                        {label}
                        {date && " (giờ Việt Nam)"}
                      </label>
                      {name === "enrollmentMode" ? (
                        <select id={name} name={name} defaultValue={value || "SelfRegistration"}
                          aria-invalid={Boolean(fieldErrors[name]?.length)}
                          aria-describedby={fieldErrors[name]?.length ? name + "-error" : undefined}>
                          {Object.entries(enrollmentModes).map(([mode, label]) => (
                            <option key={mode} value={mode}>{label}</option>
                          ))}
                        </select>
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
                          required={!["registrationDeadline", "eligibleFaculty", "eligibleClassName"].includes(name)}
                          placeholder={placeholders[name]}
                          defaultValue={value}
                          type={
                            date
                              ? "datetime-local"
                              : numeric
                                ? "number"
                                : name === "initialPassword"
                                  ? "password"
                                  : "text"
                          }
                          min={numeric ? 1 : undefined}
                          max={date ? "2099-12-31T23:59" : numeric ? 2147483647 : undefined}
                          step={numeric ? "1" : undefined}
                          minLength={name === "initialPassword" ? 12 : 1}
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
          ) : "Tra cứu đợt lao động, lịch cá nhân và quy trình DEMO."}
        actions={status?.configured && (
          <span className="badge status-open">Đã cấu hình AI</span>
        )}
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
            Truyền luồng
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
                                {source.isDemo ? "DEMO · " : ""}
                                {source.title} · {source.section} · v
                                {source.version}
                              </span>
                            ))}
                          </div>
                        )}
                        {turn.pendingAction && (
                          <div className="card pending-card">
                            <div className="activity-head">
                              <h2>{turn.pendingAction.activity.title}</h2>
                              <span className="badge status-registered">
                                {labels[turn.pendingAction.state]}
                              </span>
                            </div>
                            <p>
                              {time(turn.pendingAction.activity.startAt)} –{" "}
                              {time(turn.pendingAction.activity.endAt)}
                              <br />
                              {turn.pendingAction.activity.location} ·{" "}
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
                Mốc DEMO {card.data.requiredSessions} buổi · {card.data.remainingSessions === 0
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
                  {String(item.title ?? "Đợt lao động")}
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
                    {item.location}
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
