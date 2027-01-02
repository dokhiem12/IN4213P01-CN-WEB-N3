"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useEffect, useRef, useState } from "react";
import {
  Briefcase,
  BookOpen,
  CalendarDays,
  ClipboardList,
  FileText,
  Megaphone,
  Menu,
  Users,
  X,
  GraduationCap,
  LayoutDashboard,
  LogOut,
  MessageSquare,
  MessagesSquare,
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
import { CampusBrand } from "@/components/campus-brand";
import { Button } from "@/components/ui/button";
import { useSession } from "@/features/auth-context";
import { PasswordResets } from "@/features/password-resets";
import { Corrections } from "@/features/corrections";
import { AuditLog } from "@/features/audit-log";
import { FeedbackPanel } from "@/features/feedback";
import { Home } from "@/features/home";
import { Recommendations } from "@/features/recommendations";
import { AiUsagePanel } from "@/features/ai-usage";
import { LaborReportPanel } from "@/features/labor-report";
import { CertificatePrintView, CertificatesPanel } from "@/features/completion";
import { StudentOverview } from "@/features/student-overview";
import { AdminNotices, StudentNotices } from "@/features/notices";
import { NotificationBell } from "@/features/notifications";
import { StudentDetail } from "@/features/student-detail";
import { useData } from "@/lib/use-data";
import { api, type Session } from "@/lib/api";
import { studentName } from "@/lib/display-labels";
import { Activities } from "@/features/activities";
import { ActivityDetail } from "@/features/activity-detail";
import { DashboardRegistrations } from "@/features/dashboard-registrations";
import { AdminOverview } from "@/features/admin-overview";
import { ChatPanel } from "@/features/chat-panel";
import { Profile } from "@/features/profile";
import { Editor } from "@/features/record-editor";
import { Registrations } from "@/features/registrations";
import { Students } from "@/features/students";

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
  notices: Megaphone,
  corrections: ClipboardList,
  "audit-logs": FileText,
};
export function Portal() {
  const { session, setSession, loading } = useSession();
  const router = useRouter();
  const path = usePathname();
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);
  const [loggingOut, setLoggingOut] = useState(false);
  const [logoutFailed, setLogoutFailed] = useState(false);
  const drawerRef = useRef<HTMLElement>(null);
  const menuButtonRef = useRef<HTMLButtonElement>(null);
  useEffect(() => {
    const clear = () => {
      setMobileMenuOpen(false);
      setLogoutFailed(false);
      setSession(null);
      router.replace("/login");
    };
    window.addEventListener("session-expired", clear);
    return () => window.removeEventListener("session-expired", clear);
  }, [router, setSession]);
  useEffect(() => {
    const drawer = drawerRef.current;
    const trigger = menuButtonRef.current;
    if (!mobileMenuOpen || !drawer || !session) return;
    const mobile = window.matchMedia("(max-width: 760px)");
    const close = () => setMobileMenuOpen(false);
    mobile.addEventListener("change", close);
    const frame = requestAnimationFrame(() => {
      drawer.querySelector<HTMLButtonElement>(".mobile-menu-close")?.focus({ preventScroll: true });
    });
    const prevOverflow = document.body.style.overflow;
    document.body.style.overflow = "hidden";
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        close();
      } else if (event.key === "Tab") {
        const links = drawer.querySelectorAll<HTMLElement>("a[href], button:not(:disabled)");
        const first = links[0], last = links[links.length - 1];
        if (!drawer.contains(document.activeElement) || document.activeElement === (event.shiftKey ? first : last)) {
          event.preventDefault();
          (event.shiftKey ? last : first)?.focus();
        }
      }
    };
    window.addEventListener("keydown", onKeyDown);
    return () => {
      cancelAnimationFrame(frame);
      document.body.style.overflow = prevOverflow;
      mobile.removeEventListener("change", close);
      window.removeEventListener("keydown", onKeyDown);
      if (mobile.matches) trigger?.focus({ preventScroll: true });
    };
  }, [mobileMenuOpen, session]);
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
        ["notices", "Thông báo chung"],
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
  const isChat = role === "student" && path === "/student/chat";
  const rawDisplayName = session.account.fullName?.trim() || session.account.username;
  const displayName = role === "student" ? (studentName(rawDisplayName) ?? rawDisplayName) : rawDisplayName;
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
        ref={drawerRef}
        role={mobileMenuOpen ? "dialog" : undefined}
        aria-modal={mobileMenuOpen || undefined}
        aria-label="Menu điều hướng"
        className={"portal-sidebar" + (mobileMenuOpen ? " open" : "")}
      >
        <div className="sidebar-head">
          <CampusBrand />
          <button
            type="button"
            className="mobile-menu-close"
            aria-label="Đóng menu"
            onClick={() => setMobileMenuOpen(false)}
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
      <div className="workspace-col" inert={mobileMenuOpen}>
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
            <Link className="user" href={"/" + role + "/profile"} aria-label={role === "admin" ? "Tài khoản cán bộ" : "Hồ sơ của tôi"}>
              <span className="avatar" aria-hidden="true">
                {displayName.slice(0, 1).toUpperCase()}
              </span>
              <span>{displayName}
                <small>{role === "admin" ? "Quản trị viên" : "Sinh viên"}</small>
              </span>
            </Link>
            <Button
              variant="outline"
              className="sm"
              disabled={loggingOut}
              onClick={async () => {
                setLoggingOut(true);
                setLogoutFailed(false);
                try {
                  await api("auth/logout", session, "POST");
                  setSession(null);
                  router.replace("/login");
                } catch {
                  setLogoutFailed(true);
                } finally {
                  setLoggingOut(false);
                }
              }}
            >
              <LogOut size={14} strokeWidth={1.75} aria-hidden="true" />
              {loggingOut ? "Đang thoát…" : "Đăng xuất"}
            </Button>
          </div>
          {logoutFailed && (
            <p className="logout-error" role="alert">
              Chưa xác nhận được việc đăng xuất. Hãy bấm Đăng xuất lần nữa trước khi rời máy.
            </p>
          )}
        </header>
        <main key={path} className={isChat ? "chat-workspace" : undefined}>
          <Workspace path={path} session={session} />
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
  const action = parts[3];
  const role = session.account.role.toLowerCase();
  const unavailable = (
    <section className="card">
      <h1>Trang không khả dụng</h1>
      <p>Đường dẫn không đúng hoặc tài khoản của bạn không có quyền xem trang này.</p>
      <Link className="btn" href={`/${role}/dashboard`}>Về tổng quan</Link>
    </section>
  );
  if (parts[0] !== role || parts.length > 4) return unavailable;
  if (action) {
    if (id === "new") return unavailable;
    if (admin && section === "activities" && action === "registrations")
      return <Registrations session={session} activityId={id} />;
    if (action !== "edit") return unavailable;
    if (admin && (section === "activities" || section === "students"))
      return <Editor session={session} kind={section} id={id} />;
    if (!admin && section === "class-requests") return <ClassRequestEditor session={session} id={id} />;
    return unavailable;
  }
  if (id && !["activities", "students", "class-requests", "certificates"].includes(section)) return unavailable;
  if (id === "new" && (admin ? section === "class-requests" || section === "certificates" : section !== "class-requests"))
    return unavailable;
  if (section === "ai-usage" && admin) return <AiUsagePanel key={session.account.id} session={session} />;
  if (section === "labor-report" && admin) return <LaborReportPanel key={session.account.id} session={session} />;
  if (section === "certificates" && admin)
    return id ? <CertificatePrintView session={session} id={id} /> : <CertificatesPanel session={session} />;
  if (section === "recommendations" && !admin) return <Recommendations key={session.account.id} session={session} />;
  if (section === "chat" && !admin) return <ChatPanel session={session} />;
  if (section === "class-requests" && admin)
    return id ? <AdminClassRequestView session={session} id={id} /> : <AdminClassRequests session={session} />;
  if (section === "class-requests") {
    if (!id) return <StudentClassRequests session={session} />;
    if (id === "new") return <ClassRequestEditor session={session} />;
    return <StudentClassRequestView session={session} id={id} />;
  }
  if (section === "corrections" && admin) return <Corrections session={session} />;
  if (section === "notices") return admin ? <AdminNotices session={session} /> : <StudentNotices session={session} />;
  if (section === "audit-logs" && admin) return <AuditLog session={session} />;
  if (section === "feedback") return <FeedbackPanel key={session.account.id} session={session} />;
  if (section === "dashboard")
    return admin ? <AdminOverview session={session} /> : <StudentOverview key={session.account.id} session={session} />;
  if (section === "profile") return <Profile session={session} />;
  if (section === "registrations" && admin) return <DashboardRegistrations session={session} />;
  if (section === "registrations") return <Registrations session={session} />;
  if (admin && section === "students" && id === "password-resets") return <PasswordResets session={session} />;
  if (admin && section === "students" && id === "signups") return <Students session={session} />;
  if (admin && section === "students") {
    if (!id) return <Students session={session} />;
    if (id === "new")
      return <Editor session={session} kind="students" id={id} />;
    return <StudentDetail session={session} studentId={id} />;
  }
  if (admin && section === "activities" && id === "new")
    return <Editor session={session} kind="activities" id={id} />;
  if (section === "activities")
    return id ? (
      <ActivityDetail session={session} id={id} />
    ) : (
      <Activities session={session} admin={admin} />
    );
  return unavailable;
}
