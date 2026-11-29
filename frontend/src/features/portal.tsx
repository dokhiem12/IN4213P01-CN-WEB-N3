"use client";
import Image from "next/image";
import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useEffect, useState, type FormEvent } from "react";
import {
  ArrowLeft,
  BarChart3,
  Bell,
  BookOpen,
  Briefcase,
  CalendarDays,
  CheckCircle2,
  ChevronRight,
  Clock,
  ClipboardCheck,
  ClipboardList,
  Eye,
  EyeOff,
  FileText,
  Home,
  Info,
  Lock,
  LogIn,
  MapPin,
  Plus,
  Send,
  User,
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
import { Button } from "@/components/ui/button";
import { useSession } from "@/features/auth-context";
import { Recommendations } from "@/features/recommendations";
import { AiUsagePanel } from "@/features/ai-usage";
import {
  api,
  ApiError,
  labels,
  time,
  type Session,
  type Page,
  type Activity,
  type Student,
  type History,
  type Chat,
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
  return (
    <div className="shell">
      <aside>
        <Link className="brand" href={"/" + role + "/dashboard"}>
          <span className="brand-mark" aria-hidden="true">
            <Briefcase size={14} strokeWidth={2} />
          </span>
          Lao động sinh viên
        </Link>
        <nav>
          {links.map(([url, label]) => {
            const Icon = navIcons[url] ?? LayoutDashboard;
            return (
              <Link
                className={path.includes(url) ? "active" : ""}
                key={url}
                href={"/" + role + "/" + url}
              >
                <Icon size={16} strokeWidth={1.75} aria-hidden="true" />
                {label}
              </Link>
            );
          })}
        </nav>
        <p className="side-note">
          <small>
            Không gian {role === "admin" ? "quản trị viên" : "sinh viên"} · DEMO
          </small>
        </p>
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
        <main>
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
function Login({ onLogin }: { onLogin: (session: Session) => void }) {
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const [showPassword, setShowPassword] = useState(false);
  const [infoTab, setInfoTab] = useState<"home" | "about" | "guide">("home");
  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setBusy(true);
    setError("");
    const data = new FormData(event.currentTarget);
    try {
      onLogin(
        await api<Session>(
          "auth/login",
          null,
          "POST",
          Object.fromEntries(data),
        ),
      );
    } catch (error) {
      setError((error as Error).message);
    } finally {
      setBusy(false);
    }
  }
  return (
    <div className="login-shell">
      <header className="login-nav">
        <div className="login-nav-inner">
          <div className="login-nav-brand">
            <span className="login-nav-logo" aria-hidden="true">
              <GraduationCap size={20} strokeWidth={2} />
            </span>
            <span className="login-nav-divider" aria-hidden="true" />
            <span className="login-nav-title">
              Hệ thống Quản lý &amp; Đăng ký Lao động Sinh viên Số
            </span>
          </div>
          <div className="login-nav-links" role="tablist" aria-label="Thông tin cổng">
            <button
              type="button"
              role="tab"
              aria-selected={infoTab === "home"}
              className={infoTab === "home" ? "active" : ""}
              onClick={() => setInfoTab("home")}
            >
              <Home size={15} strokeWidth={1.75} aria-hidden="true" />
              Trang chủ
            </button>
            <button
              type="button"
              role="tab"
              aria-selected={infoTab === "about"}
              className={infoTab === "about" ? "active" : ""}
              onClick={() => setInfoTab("about")}
            >
              <Info size={15} strokeWidth={1.75} aria-hidden="true" />
              Giới thiệu
            </button>
            <button
              type="button"
              role="tab"
              aria-selected={infoTab === "guide"}
              className={infoTab === "guide" ? "active" : ""}
              onClick={() => setInfoTab("guide")}
            >
              <BookOpen size={15} strokeWidth={1.75} aria-hidden="true" />
              Hướng dẫn
            </button>
          </div>
        </div>
      </header>

      <div className="login-body">
        <div className="login-grid">
          <section className="login-showcase" aria-hidden={infoTab === "home"}>
            <p className="welcome-eyebrow">Chào mừng đến với</p>
            <span className="welcome-bar" aria-hidden="true" />
            <h2 className="welcome-title">
              Hệ thống Quản lý &amp; Đăng ký Lao động Sinh viên Số
            </h2>
            <p className="welcome-desc">
              {infoTab === "about"
                ? "Hệ thống DEMO phục vụ môn Công nghệ Web: quản lý danh sách sinh viên, mở đợt lao động, đăng ký chống trùng lịch, điểm danh, công nhận giờ và tích hợp Trợ lý AI."
                : infoTab === "guide"
                  ? "Đăng nhập bằng tài khoản sinh viên hoặc quản trị viên được cấp qua lệnh seed. Sinh viên có thể tra cứu đợt đang mở, đăng ký tham gia và hỏi đáp quy trình với Trợ lý AI."
                  : "Nền tảng số hỗ trợ sinh viên đăng ký, tham gia và quản lý các hoạt động lao động, công tác phục vụ cộng đồng trong nhà trường một cách nhanh chóng, minh bạch và hiệu quả."}
            </p>
            <div className="showcase-lower">
              <ul className="showcase-features">
                <li>
                  <span className="showcase-icon">
                    <CalendarDays size={18} strokeWidth={1.75} />
                  </span>
                  <span>Đăng ký lao động trực tuyến</span>
                </li>
                <li>
                  <span className="showcase-icon">
                    <ClipboardCheck size={18} strokeWidth={1.75} />
                  </span>
                  <span>Quản lý nhiệm vụ và tiến độ</span>
                </li>
                <li>
                  <span className="showcase-icon">
                    <BarChart3 size={18} strokeWidth={1.75} />
                  </span>
                  <span>Theo dõi công lao động minh bạch</span>
                </li>
                <li>
                  <span className="showcase-icon">
                    <Bell size={18} strokeWidth={1.75} />
                  </span>
                  <span>Hỏi đáp &amp; cập nhật kịp thời</span>
                </li>
              </ul>
              <div className="showcase-art-wrap">
                <Image
                  src="/login-hero.jpg"
                  alt=""
                  width={640}
                  height={360}
                  priority
                  className="login-art"
                />
              </div>
            </div>
          </section>

          <div className="login-card-col">
            <form className="card login-card" onSubmit={submit}>
              <div className="login-crest" aria-hidden="true">
                <svg
                  width="64"
                  height="64"
                  viewBox="0 0 64 64"
                  fill="none"
                  xmlns="http://www.w3.org/2000/svg"
                >
                  <path
                    d="M15 30C12 37 14 46 21 52"
                    stroke="#10b981"
                    strokeWidth="2.5"
                    strokeLinecap="round"
                  />
                  <path
                    d="M49 30C52 37 50 46 43 52"
                    stroke="#10b981"
                    strokeWidth="2.5"
                    strokeLinecap="round"
                  />
                  <path
                    d="M32 8L48 14V31C48 42.5 41.2 51.2 32 55C22.8 51.2 16 42.5 16 31V14L32 8Z"
                    fill="#1d63c6"
                    stroke="#0f2952"
                    strokeWidth="2"
                  />
                  <path
                    d="M32 19L42 23.5L32 28L22 23.5L32 19Z"
                    fill="#ffffff"
                  />
                  <circle cx="32" cy="34" r="4" fill="#ffffff" />
                  <path
                    d="M24 44.5C25.5 40.8 28.4 39 32 39C35.6 39 38.5 40.8 40 44.5"
                    stroke="#ffffff"
                    strokeWidth="2.5"
                    strokeLinecap="round"
                  />
                </svg>
              </div>
              <div className="login-head">
                <h1>Đăng nhập hệ thống</h1>
                <p>Hệ thống Quản lý &amp; Đăng ký Lao động Sinh viên Số</p>
              </div>
              <div className="field">
                <label htmlFor="login-username">Tên đăng nhập</label>
                <div className="input-icon">
                  <User size={16} strokeWidth={1.75} aria-hidden="true" />
                  <input
                    id="login-username"
                    name="username"
                    required
                    placeholder="Nhập tên đăng nhập"
                    autoComplete="username"
                    maxLength={100}
                  />
                </div>
              </div>
              <div className="field">
                <label htmlFor="login-password">Mật khẩu</label>
                <div className="input-icon has-action">
                  <Lock size={16} strokeWidth={1.75} aria-hidden="true" />
                  <input
                    id="login-password"
                    name="password"
                    type={showPassword ? "text" : "password"}
                    required
                    placeholder="Nhập mật khẩu"
                    autoComplete="current-password"
                    maxLength={256}
                  />
                  <button
                    type="button"
                    className="pwd-toggle"
                    aria-label={showPassword ? "Ẩn mật khẩu" : "Hiện mật khẩu"}
                    onClick={() => setShowPassword((v) => !v)}
                  >
                    {showPassword ? (
                      <EyeOff size={16} strokeWidth={1.75} aria-hidden="true" />
                    ) : (
                      <Eye size={16} strokeWidth={1.75} aria-hidden="true" />
                    )}
                  </button>
                </div>
              </div>
              {error && (
                <p role="alert" className="error">
                  {error}
                </p>
              )}
              <Button disabled={busy}>
                {!busy && (
                  <LogIn size={16} strokeWidth={2} aria-hidden="true" />
                )}
                {busy ? "Đang đăng nhập…" : "Đăng nhập"}
              </Button>
              <div className="login-card-foot">
                <span className="badge">HỆ THỐNG DEMO</span>
                <small>
                  Dành cho Sinh viên và Quản trị viên · Tài khoản mẫu được tạo
                  bằng lệnh seed của dự án.
                </small>
              </div>
            </form>
          </div>
        </div>
      </div>

      <footer className="login-footer">
        <div className="login-footer-inner">
          <div className="login-footer-left">
            <GraduationCap size={16} strokeWidth={2} aria-hidden="true" />
            <strong>Hệ thống Quản lý &amp; Đăng ký Lao động Sinh viên Số</strong>
            <span className="login-nav-divider" aria-hidden="true" />
            <span>Hỗ trợ công tác quản lý lao động sinh viên trong nhà trường</span>
          </div>
          <small>Phiên bản DEMO · Môn Công nghệ Web</small>
        </div>
      </footer>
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
function ActivityCard({
  activity,
  base,
}: {
  activity: Activity;
  base: string;
}) {
  return (
    <article className="card activity-card">
      <div className="activity-head">
        <span className={"badge status-" + activity.status.toLowerCase()}>
          {labels[activity.status]}
        </span>
        <span className="hours-chip">{activity.creditHours} giờ</span>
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
      <div className="top">
        <div>
          <h1>Đợt lao động</h1>
          <p>Tra cứu lịch, địa điểm và số chỗ hiện tại.</p>
        </div>
        {admin && (
          <Link className="btn primary" href="/admin/activities/new">
            Tạo đợt
          </Link>
        )}
      </div>
      <div className="filter-card">
        <form
          className="filter"
          style={{ marginBottom: 0 }}
          onSubmit={(e) => {
            e.preventDefault();
            setQuery(search);
            setPage(1);
          }}
        >
          <input
            aria-label="Tìm tên đợt"
            placeholder="Tìm tên đợt lao động"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
          />
          <select
            style={{ width: "auto" }}
            aria-label="Trạng thái"
            value={status}
            onChange={(e) => {
              setStatus(e.target.value);
              setPage(1);
            }}
          >
            <option value="">Mọi trạng thái</option>
            {(admin
              ? ["Draft", "Open", "Closed", "Completed"]
              : ["Open", "Closed", "Completed"]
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
            base={admin ? "/admin/activities" : "/student/activities"}
          />
        ))}
      </div>
      {data && !data.items.length && <p>Chưa có đợt phù hợp.</p>}
      {data && (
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
  async function action(name: string) {
    if (
      !window.confirm(
        name === "registrations"
          ? "Xác nhận đăng ký đợt lao động này?"
          : "Xác nhận thay đổi trạng thái đợt?",
      )
    )
      return;
    setBusy(true);
    setFailure("");
    setMessage("");
    try {
      await api(base + "/" + id + "/" + name, session, "POST");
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
      <Feedback error={error} loading={!data} />
      {data && (
        <>
          <span
            className={"badge status-" + data.status.toLowerCase()}
            style={{ marginBottom: "10px" }}
          >
            {labels[data.status]}
          </span>
          <h1 style={{ marginBottom: "16px" }}>{data.title}</h1>
          <div className="card">
            <p className="message">{data.description}</p>
            <div className="detail-grid">
              <div className="detail-item">
                <small>Địa điểm</small>
                <strong>{data.location}</strong>
              </div>
              <div className="detail-item">
                <small>Bắt đầu</small>
                <strong>{time(data.startAt)}</strong>
              </div>
              <div className="detail-item">
                <small>Kết thúc</small>
                <strong>{time(data.endAt)}</strong>
              </div>
              <div className="detail-item">
                <small>Giờ công nhận & chỗ</small>
                <strong>
                  {data.creditHours} giờ · {data.remainingSlots} / {data.capacity} chỗ còn lại
                </strong>
                <small>{data.registeredCount} đã đăng ký</small>
              </div>
            </div>
            <div className="row">
              {admin ? (
                <>
                  <Link
                    className="btn"
                    href={"/admin/activities/" + id + "/edit"}
                  >
                    Sửa thông tin
                  </Link>
                  <Link
                    className="btn"
                    href={"/admin/activities/" + id + "/registrations"}
                  >
                    Điểm danh & kết quả
                  </Link>
                  {data.status === "Draft" || data.status === "Closed" ? (
                    <Button disabled={busy} onClick={() => action("open")}>
                      Mở đăng ký
                    </Button>
                  ) : null}
                  {data.status === "Open" && (
                    <Button disabled={busy} onClick={() => action("close")}>
                      Đóng đăng ký
                    </Button>
                  )}
                  {data.status === "Closed" && (
                    <Button disabled={busy} onClick={() => action("complete")}>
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
          </div>
        </>
      )}
    </>
  );
}
type DashboardData = {
  totalRecognizedHours: number;
  completedCount: number;
  registrationCount: number;
  upcomingCount: number;
  studentCount: number;
  activityCount: number;
  upcoming: History[];
  recentActivities: Activity[];
};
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
  const { data, error } = useData<DashboardData>(
    admin ? "admin/dashboard" : "students/me/dashboard",
    session,
  );
  const completionRate =
    data && data.registrationCount > 0
      ? Math.round((data.completedCount / data.registrationCount) * 100)
      : 0;
  const metrics: [string, number | undefined, LucideIcon, string][] = admin
    ? [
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
    ]
    : [
      ["Giờ đã công nhận", data?.totalRecognizedHours, Clock, "Tổng giờ hợp lệ"],
      ["Đợt đã đăng ký", data?.registrationCount, FileText, "Tổng số đợt tham gia"],
      ["Đã hoàn thành", data?.completedCount, CheckCircle2, "Đã xác nhận kết quả"],
      ["Sắp tham gia", data?.upcomingCount, CalendarDays, "Lịch trong thời gian tới"],
    ];
  const recentStatuses = ["Open", "Draft", "Closed", "Completed"].map((s) => ({
    code: s,
    label: labels[s],
    count: data?.recentActivities.filter((a) => a.status === s).length ?? 0,
  }));
  return (
    <>
      <div className="top">
        <div>
          <h1>Tổng quan</h1>
          <p>
            {admin
              ? "Quản lý các đợt lao động và theo dõi kết quả."
              : "Theo dõi lịch tham gia và số giờ đã được công nhận."}
          </p>
        </div>
        {admin ? (
          <div className="row">
            <Link className="btn" href="/admin/students/new">
              <UserPlus size={15} strokeWidth={1.75} aria-hidden="true" />
              Thêm sinh viên
            </Link>
            <Link className="btn primary" href="/admin/activities/new">
              <Plus size={15} strokeWidth={2} aria-hidden="true" />
              Tạo đợt
            </Link>
          </div>
        ) : (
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
        )}
      </div>
      <Feedback error={error} loading={!data} />
      {data && (
        <>
          {!admin && (
            <div className="dash-banner">
              <div>
                <strong>Xin chào, {session.account.username}</strong>
                <p>
                  Bạn đã tích lũy{" "}
                  <span className="banner-highlight">
                    {data.totalRecognizedHours} giờ
                  </span>{" "}
                  công nhận và hiện có{" "}
                  <span className="banner-highlight">
                    {data.upcomingCount} đợt
                  </span>{" "}
                  sắp tham gia.
                </p>
              </div>
              <Link className="btn sm" href="/student/recommendations">
                <Sparkles size={14} strokeWidth={1.75} aria-hidden="true" />
                Gợi ý đợt phù hợp
              </Link>
            </div>
          )}
          <div className="stats">
            {metrics.map(([label, value, Icon, note], idx) => (
              <div className={"card stat stat-tone-" + (idx + 1)} key={label}>
                <div className="stat-head">
                  <small>{label}</small>
                  <span className="stat-icon" aria-hidden="true">
                    <Icon size={16} strokeWidth={1.75} />
                  </span>
                </div>
                <strong>{value}</strong>
                <small className="stat-sub">{note}</small>
              </div>
            ))}
          </div>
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
                  {data.recentActivities.length ? (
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
                                  {x.creditHours} giờ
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
                  {data.upcoming.length ? (
                    <ul className="upcoming-list">
                      {data.upcoming.map((x) => {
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
                    Tổng cộng {data.totalRecognizedHours} giờ đã được công nhận.
                  </small>
                </section>
                <section className="card">
                  <div className="panel-head">
                    <h2>Truy cập nhanh</h2>
                  </div>
                  <ul className="quick-links">
                    <li>
                      <Link href="/student/activities">
                        <Briefcase size={16} strokeWidth={1.75} aria-hidden="true" />
                        <span>Xem đợt đang mở</span>
                        <ChevronRight size={15} className="quick-arrow" aria-hidden="true" />
                      </Link>
                    </li>
                    <li>
                      <Link href="/student/recommendations">
                        <Sparkles size={16} strokeWidth={1.75} aria-hidden="true" />
                        <span>Gợi ý đợt phù hợp</span>
                        <ChevronRight size={15} className="quick-arrow" aria-hidden="true" />
                      </Link>
                    </li>
                    <li>
                      <Link href="/student/chat">
                        <MessageSquare size={16} strokeWidth={1.75} aria-hidden="true" />
                        <span>Hỏi đáp với Trợ lý AI</span>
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
      <h1>Hồ sơ sinh viên</h1>
      <Feedback error={error} loading={!data} />
      {data && (
        <div className="card profile">
          <span className="avatar large" aria-hidden="true">
            {data.fullName.slice(0, 1).toUpperCase()}
          </span>
          <div>
            <h2>{data.fullName}</h2>
            <p>{data.studentCode}</p>
            <p>
              Lớp {data.className} · Khoa {data.faculty}
            </p>
            <strong className="hours">
              {data.totalRecognizedHours} giờ đã công nhận
            </strong>
          </div>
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
      <div className="top">
        <div>
          <h1>Sinh viên</h1>
          <p>Danh sách hồ sơ sinh viên và tổng giờ lao động đã công nhận.</p>
        </div>
        <Link className="btn primary" href="/admin/students/new">
          <UserPlus size={15} strokeWidth={1.75} aria-hidden="true" />
          Thêm sinh viên
        </Link>
      </div>
      <Feedback error={error} loading={!data} />
      <div className="card scroll">
        <table>
          <thead>
            <tr>
              <th>Mã sinh viên</th>
              <th>Họ tên</th>
              <th>Lớp / khoa</th>
              <th>Giờ</th>
              <th />
            </tr>
          </thead>
          <tbody>
            {data?.items.map((x) => (
              <tr key={x.id}>
                <td>
                  <span className="code-chip">{x.studentCode}</span>
                </td>
                <td>
                  <span className="cell-user">
                    <span className="avatar sm" aria-hidden="true">
                      {x.fullName.slice(0, 1).toUpperCase()}
                    </span>
                    <span className="cell-title">{x.fullName}</span>
                  </span>
                </td>
                <td>
                  <span className="cell-title">{x.className}</span>
                  <div className="cell-sub">{x.faculty}</div>
                </td>
                <td>
                  <span className="hours-chip accent">
                    {x.totalRecognizedHours} giờ
                  </span>
                </td>
                <td style={{ textAlign: "right" }}>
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
        {data && !data.items.length && <p>Chưa có sinh viên.</p>}
      </div>
      {data && (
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
    [busy, setBusy] = useState(false);
  const base = "admin/activities/" + activityId + "/registrations";
  const { data, error, reload } = useData<Page<History>>(
    (activityId ? base : "students/me/registrations") + "?page=" + page,
    session,
  );
  async function update(id: string, action: string, status?: string) {
    if (
      !window.confirm(
        status
          ? "Lưu trạng thái điểm danh này?"
          : "Xác nhận công nhận đúng số giờ đã công bố?",
      )
    )
      return;
    setBusy(true);
    setFailure("");
    try {
      await api(
        base + "/" + id + "/" + action,
        session,
        status ? "PUT" : "POST",
        status ? { status } : undefined,
      );
      reload();
    } catch (error) {
      setFailure((error as Error).message);
    } finally {
      setBusy(false);
    }
  }
  return (
    <>
      {activityId && (
        <Link className="back-link" href={"/admin/activities/" + activityId}>
          <ArrowLeft size={14} strokeWidth={1.75} aria-hidden="true" />
          Quay lại chi tiết đợt
        </Link>
      )}
      <div className="top">
        <div>
          <h1>{activityId ? "Điểm danh & kết quả" : "Lao động của tôi"}</h1>
          <p>
            {activityId
              ? "Ghi nhận điểm danh và công nhận giờ lao động cho sinh viên tham gia."
              : "Theo dõi các đợt đã đăng ký, trạng thái điểm danh và số giờ được công nhận."}
          </p>
        </div>
        {!activityId && (
          <Link className="btn primary" href="/student/activities">
            <Briefcase size={15} strokeWidth={1.75} aria-hidden="true" />
            Tìm đợt lao động
          </Link>
        )}
      </div>
      <Feedback error={error} loading={!data} />
      {failure && <p className="error" role="alert">{failure}</p>}
      <div className="card scroll">
        <table>
          <thead>
            <tr>
              <th>{activityId ? "Sinh viên" : "Đợt lao động"}</th>
              <th>Đăng ký lúc</th>
              <th>Trạng thái</th>
              <th>Điểm danh</th>
              <th>Giờ công nhận</th>
              {activityId && <th>Thao tác</th>}
            </tr>
          </thead>
          <tbody>
            {data?.items.map((x) => (
              <tr key={x.id}>
                <td>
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
                <td className="num muted-cell">{time(x.registeredAt)}</td>
                <td>
                  <span
                    className={"badge status-" + x.status.toLowerCase()}
                  >
                    {labels[x.status]}
                  </span>
                </td>
                <td>
                  {x.attendance ? (
                    <span
                      className={"badge status-" + x.attendance.toLowerCase()}
                    >
                      {labels[x.attendance]}
                    </span>
                  ) : (
                    <span className="muted-cell">Chưa điểm danh</span>
                  )}
                </td>
                <td>
                  {x.recognizedHours !== null ? (
                    <span className="hours-chip accent">
                      {x.recognizedHours} giờ
                    </span>
                  ) : (
                    <span className="muted-cell">Chưa công nhận</span>
                  )}
                </td>
                {activityId && (
                  <td>
                    <div className="row">
                      <Button
                        variant="outline"
                        className="sm"
                        disabled={busy || x.status === "Completed"}
                        onClick={() => update(x.id, "attendance", "Present")}
                      >
                        Có mặt
                      </Button>
                      <Button
                        variant="outline"
                        className="sm"
                        disabled={busy || x.status === "Completed"}
                        onClick={() => update(x.id, "attendance", "Absent")}
                      >
                        Vắng
                      </Button>
                      <Button
                        className="sm"
                        disabled={
                          busy ||
                          x.attendance !== "Present" ||
                          x.status === "Completed"
                        }
                        onClick={() => update(x.id, "confirm")}
                      >
                        Công nhận giờ
                      </Button>
                    </div>
                  </td>
                )}
              </tr>
            ))}
          </tbody>
        </table>
        {data && !data.items.length && <p>Chưa có đăng ký.</p>}
      </div>
      {data && (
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
  const { data, error } = useData<Record<string, string | number>>(
    creating ? "auth/me" : endpoint,
    session,
  );
  const [failure, setFailure] = useState(""),
    [busy, setBusy] = useState(false);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({});
  const maximumLengths: Record<string, number> = {
    studentCode: 40, username: 100, initialPassword: 256, fullName: 150,
    className: 100, faculty: 120, title: 200, description: 4000, location: 300,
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
    creditHours: "vd. 4",
  };
  const hints: Record<string, string> = {
    initialPassword: "Mật khẩu ban đầu dài 12–256 ký tự.",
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
            ["location", "Địa điểm", true],
          ],
        },
        {
          title: "Thời gian & chỉ tiêu",
          note: "Ngày giờ tính theo múi giờ Việt Nam (UTC+07).",
          fields: [
            ["startAt", "Bắt đầu"],
            ["endAt", "Kết thúc"],
            ["capacity", "Sức chứa"],
            ["creditHours", "Giờ công nhận"],
          ],
        },
      ];
  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setBusy(true);
    setFailure("");
    setFieldErrors({});
    const values: Record<string, string | number> = Object.fromEntries(
      new FormData(event.currentTarget),
    ) as Record<string, string>;
    try {
      if (kind === "activities") {
        values.capacity = Number(values.capacity);
        values.creditHours = Number(values.creditHours);
        const start = new Date(String(values.startAt) + "+07:00");
        const end = new Date(String(values.endAt) + "+07:00");
        if (!Number.isFinite(start.getTime()) || !Number.isFinite(end.getTime()))
          throw new Error("Vui lòng nhập ngày và giờ hợp lệ.");
        values.startAt = start.toISOString();
        values.endAt = end.toISOString();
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
      <Link className="back-link" href={"/admin/" + kind}>
        <ArrowLeft size={14} strokeWidth={1.75} aria-hidden="true" />
        {kind === "students" ? "Quay lại danh sách sinh viên" : "Quay lại danh sách đợt lao động"}
      </Link>
      <h1>
        {creating ? "Thêm mới" : "Cập nhật"}{" "}
        {kind === "students" ? "sinh viên" : "đợt lao động"}
      </h1>
      <p>
        {kind === "students"
          ? creating
            ? "Khởi tạo tài khoản đăng nhập và hồ sơ học vụ cho sinh viên mới."
            : "Cập nhật thông tin lớp, khoa hoặc họ tên sinh viên."
          : creating
            ? "Thiết lập lịch, địa điểm, sức chứa và số giờ công nhận cho đợt mới."
            : "Điều chỉnh thông tin đợt lao động."}
      </p>
      <Feedback error={error} loading={!data} />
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
                  const date = name.endsWith("At");
                  const numeric = name === "capacity" || name === "creditHours";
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
                      {name === "description" ? (
                        <textarea
                          id={name}
                          name={name}
                          required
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
                          required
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
                          min={name === "capacity" ? 1 : numeric ? 0.01 : undefined}
                          max={date ? "2099-12-31T23:59" : undefined}
                          step={
                            name === "creditHours"
                              ? "0.01"
                              : numeric
                                ? "1"
                                : undefined
                          }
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
  const [selected, setSelected] = useState(""),
    [failure, setFailure] = useState(""),
    [busy, setBusy] = useState(false),
    [message, setMessage] = useState("");
  const { data: history, error: historyError, reload: refresh } = useData<Page<Chat>>(
    selected
      ? "ai/conversations/" + selected + "/messages?page=" + historyPage
      : null,
    session,
  );
  async function create() {
    try {
      const item = await api<{ id: string }>(
        "ai/conversations",
        session,
        "POST",
      );
      setSelected(item.id);
      setConversationPage(1);
      setHistoryPage(1);
      reload();
    } catch (error) {
      setFailure((error as Error).message);
    }
  }
  async function send(event: FormEvent) {
    event.preventDefault();
    if (!selected) return;
    setBusy(true);
    setFailure("");
    try {
      await api("ai/conversations/" + selected + "/messages", session, "POST", {
        message,
      });
      setMessage("");
      setHistoryPage(1);
      refresh();
    } catch (error) {
      setFailure((error as Error).message);
      refresh();
    } finally {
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
    "Có đợt lao động nào đang mở không?",
    "Tôi đã tích lũy được bao nhiêu giờ công nhận?",
    "Quy trình đăng ký và điểm danh lao động như thế nào?",
  ];
  async function startWithPrompt(prompt: string) {
    setMessage(prompt);
    if (!selected) await create();
  }
  return (
    <>
      <div className="top">
        <div>
          <h1>Trợ lý AI</h1>
          <p>Tra cứu đợt lao động, lịch cá nhân và quy trình DEMO.</p>
        </div>
        {status && (
          <span
            className={
              "badge " + (status.configured ? "status-open" : "status-closed")
            }
          >
            {status.configured ? "Sẵn sàng hỗ trợ" : "Chưa cấu hình"}
          </span>
        )}
      </div>
      <Feedback error={error || statusError} loading={!status} />
      {status && !status.configured && (
        <p className="error">
          Trợ lý AI chưa được cấu hình. Bạn vẫn có thể đăng ký ở trang Đợt lao
          động.
        </p>
      )}
      <div className="card chat-shell">
        <div className="chat-head">
          <div className="row">
            <select
              aria-label="Hội thoại"
              style={{ width: "auto", minWidth: "210px" }}
              value={selected}
              disabled={busy}
              onChange={(e) => {
                setSelected(e.target.value);
                setHistoryPage(1);
              }}
            >
              <option value="">Chọn hội thoại</option>
              {conversations?.items.map((x) => (
                <option key={x.id} value={x.id}>
                  {time(x.createdAt)}
                </option>
              ))}
            </select>
            {conversations &&
              (conversations.hasMore || conversationPage > 1) && (
                <section
                  aria-label="Phân trang hội thoại"
                  className="chat-inline-page"
                >
                  <span className="sr-only">Danh sách hội thoại</span>
                  <Pagination
                    page={conversationPage}
                    hasMore={conversations.hasMore}
                    onChange={(page) => {
                      setConversationPage(page);
                      setSelected("");
                      setHistoryPage(1);
                    }}
                  />
                </section>
              )}
          </div>
          <Button variant="outline" disabled={busy} onClick={create}>
            <Plus size={15} strokeWidth={2} aria-hidden="true" />
            Hội thoại mới
          </Button>
        </div>

        {failure && (
          <div className="chat-alert">
            <p role="alert" className="error">
              {failure}
            </p>
          </div>
        )}

        <div className="chat-thread">
          {!selected ? (
            <div className="chat-empty">
              <span className="chat-empty-icon" aria-hidden="true">
                <MessageSquare size={22} strokeWidth={1.75} />
              </span>
              <h2>Bắt đầu trò chuyện với Trợ lý AI</h2>
              <p>
                Chọn một hội thoại cũ phía trên hoặc bấm một câu hỏi gợi ý bên
                dưới để tạo hội thoại mới ngay.
              </p>
              <div className="prompt-chips">
                {samplePrompts.map((prompt) => (
                  <button
                    key={prompt}
                    type="button"
                    className="prompt-chip"
                    disabled={busy}
                    onClick={() => startWithPrompt(prompt)}
                  >
                    <Sparkles size={14} strokeWidth={1.75} aria-hidden="true" />
                    <span>{prompt}</span>
                  </button>
                ))}
              </div>
              <Button disabled={busy} onClick={create}>
                <Plus size={15} strokeWidth={2} aria-hidden="true" />
                Tạo cuộc trò chuyện
              </Button>
            </div>
          ) : (
            <>
              <Feedback error={historyError} loading={!history} />
              {history && history.items.length === 0 && (
                <div className="chat-empty compact">
                  <p>
                    Hội thoại đã sẵn sàng. Nhập câu hỏi bên dưới hoặc chọn một
                    gợi ý nhanh:
                  </p>
                  <div className="prompt-chips">
                    {samplePrompts.map((prompt) => (
                      <button
                        key={prompt}
                        type="button"
                        className="prompt-chip"
                        disabled={busy}
                        onClick={() => setMessage(prompt)}
                      >
                        <Sparkles
                          size={14}
                          strokeWidth={1.75}
                          aria-hidden="true"
                        />
                        <span>{prompt}</span>
                      </button>
                    ))}
                  </div>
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
                              : "Đang xử lý…")}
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
                              {turn.pendingAction.activity.creditHours} giờ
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

        {selected && (
          <form className="chat-composer" onSubmit={send}>
            <input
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
          </form>
        )}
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
      {cards.map((card, index) =>
        card.kind === "hours" ? (
          <p key={index}>
            <strong>{String(card.data.totalRecognizedHours)} giờ</strong> ·{" "}
            {String(card.data.completedCount)} đợt hoàn thành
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
