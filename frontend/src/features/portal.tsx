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
import { NotificationBell } from "@/features/notifications";
import { StudentDetail } from "@/features/student-detail";
import { useData } from "@/lib/use-data";
import { api, type Session } from "@/lib/api";
import { Activities } from "@/features/activities";
import { ActivityDetail } from "@/features/activity-detail";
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
