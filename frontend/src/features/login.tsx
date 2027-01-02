"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useLayoutEffect, useRef, useState, type FormEvent } from "react";
import { ArrowRight, CircleHelp, Clock, Eye, EyeOff, Lock, User, X } from "lucide-react";
import { CampusSkyline } from "@/components/campus-skyline";
import { Button } from "@/components/ui/button";
import { apiRequest, ApiError, type Session } from "@/lib/api";
import { PasswordRecovery } from "./password-recovery";
import { useSession } from "./auth-context";

function formatCountdown(seconds: number): string {
  if (seconds >= 60) {
    const mins = Math.floor(seconds / 60);
    const secs = seconds % 60;
    return `${String(mins).padStart(2, "0")}:${String(secs).padStart(2, "0")}`;
  }
  return `${seconds} giây`;
}

export function Login() {
  const router = useRouter();
  const { setSession } = useSession();
  const dialog = useRef<HTMLDialogElement>(null);
  const request = useRef<AbortController | null>(null);
  const [error, setError] = useState("");
  const [lockoutSeconds, setLockoutSeconds] = useState(0);
  const [busy, setBusy] = useState(false);
  const [recovering, setRecovering] = useState(false);
  const [username, setUsername] = useState("");
  const [showPassword, setShowPassword] = useState(false);

  useLayoutEffect(() => {
    const modal = dialog.current!;
    modal.showModal();
    return () => {
      request.current?.abort();
      modal.close();
    };
  }, []);

  useLayoutEffect(() => {
    const modal = dialog.current!;
    modal.scrollTop = 0;
    modal.querySelector("input")?.focus({ preventScroll: true });
  }, [recovering]);

  useEffect(() => {
    if (lockoutSeconds <= 0) return;
    const timer = window.setInterval(() => {
      setLockoutSeconds((prev) => (prev <= 1 ? 0 : prev - 1));
    }, 1000);
    return () => window.clearInterval(timer);
  }, [lockoutSeconds]);

  function dismiss() {
    request.current?.abort();
    if (window.history.state?.campusLogin) router.back();
    else router.replace("/", { scroll: false });
  }

  function openRecovery() {
    setError("");
    setLockoutSeconds(0);
    setShowPassword(false);
    setRecovering(true);
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy || lockoutSeconds > 0) return;
    const controller = new AbortController();
    request.current = controller;
    setBusy(true);
    setError("");
    const form = new FormData(event.currentTarget);
    try {
      const response = await apiRequest("auth/login", null, "POST", Object.fromEntries(form), controller.signal);
      const session: Session = await response.json();
      if (controller.signal.aborted) return;
      const role = session.account.role.toLowerCase();
      const { pathname, search } = window.location;
      const next = new URLSearchParams(search).get("next");
      const destination = role === "student" && next && ["activities", "registrations", "profile", "recommendations"].includes(next)
        ? next : "dashboard";
      setSession(session);
      if (!pathname.startsWith("/" + role + "/")) router.replace("/" + role + "/" + destination);
    } catch (failure) {
      if (!controller.signal.aborted) {
        if (failure instanceof ApiError && failure.status === 429) {
          const wait = failure.retryAfterSeconds && failure.retryAfterSeconds > 0 ? failure.retryAfterSeconds : 60;
          setLockoutSeconds(wait);
          setError(failure.message);
        } else {
          setError(failure instanceof ApiError ? failure.message : "Không thể kết nối. Vui lòng thử lại.");
        }
      }
    } finally {
      if (!controller.signal.aborted) setBusy(false);
    }
  }

  return (
    <dialog ref={dialog} className={recovering ? "login-dialog recovery-dialog" : "login-dialog"} aria-labelledby="login-title"
      onCancel={event => { event.preventDefault(); dismiss(); }}
      onClick={event => { if (event.target === event.currentTarget) dismiss(); }}>
      <div className="login-card">
        <div className="login-landscape"><CampusSkyline /></div>
        <button type="button" className="login-close" aria-label="Đóng hộp thoại" onClick={dismiss}>
          <X size={19} />
        </button>
        {recovering ? <PasswordRecovery onBack={() => setRecovering(false)} /> : (
        <form onSubmit={submit} aria-busy={busy}>
          <div className="login-head">
            <h2 id="login-title">Đăng nhập</h2>
            <p>Sử dụng tài khoản do nhà trường cấp.</p>
          </div>
          <div className="field">
            <label htmlFor="login-username">Tên đăng nhập</label>
            <div className="input-icon">
              <User size={18} aria-hidden="true" />
              <input id="login-username" name="username" value={username} onChange={event => setUsername(event.target.value)}
                placeholder="Nhập tên đăng nhập" required autoComplete="username" maxLength={100} />
            </div>
          </div>
          <div className="field">
            <label htmlFor="login-password">Mật khẩu</label>
            <div className="input-icon has-action">
              <Lock size={18} aria-hidden="true" />
              <input id="login-password" name="password" placeholder="Nhập mật khẩu" type={showPassword ? "text" : "password"}
                required autoComplete="current-password" maxLength={256} />
              <button type="button" className="pwd-toggle"
                aria-label={showPassword ? "Ẩn mật khẩu" : "Hiện mật khẩu"}
                onClick={() => setShowPassword(value => !value)}>
                {showPassword ? <EyeOff size={18} aria-hidden="true" /> : <Eye size={18} aria-hidden="true" />}
              </button>
            </div>
          </div>
          {lockoutSeconds > 0 ? (
            <div
              role="alert"
              style={{
                padding: "12px 14px",
                borderRadius: "10px",
                background: "var(--danger-bg)",
                border: "1px solid var(--danger-border)",
                color: "var(--danger)",
                fontSize: "13px",
                lineHeight: 1.5,
                display: "grid",
                gap: "6px",
              }}
            >
              <strong style={{ display: "inline-flex", alignItems: "center", gap: "6px" }}>
                <Clock size={15} aria-hidden="true" />
                {`Tạm khóa đăng nhập (HTTP 429) — thử lại sau ${formatCountdown(lockoutSeconds)}`}
              </strong>
              <span>
                Bạn đã nhập sai mật khẩu quá số lần cho phép. Vui lòng chờ hết thời gian khóa hoặc{" "}
                <button
                  type="button"
                  onClick={openRecovery}
                  style={{
                    background: "none",
                    border: 0,
                    padding: 0,
                    color: "inherit",
                    fontWeight: 650,
                    textDecoration: "underline",
                  }}
                >
                  dùng Quên mật khẩu?
                </button>{" "}
                để đặt lại mật khẩu.
              </span>
            </div>
          ) : (
            error && <p className="error" role="alert">{error}</p>
          )}
          <Button disabled={busy || lockoutSeconds > 0}>
            {busy
              ? "Đang đăng nhập…"
              : lockoutSeconds > 0
                ? `Tạm khóa (${formatCountdown(lockoutSeconds)})`
                : "Đăng nhập"}
            {!busy && lockoutSeconds === 0 && <ArrowRight size={18} aria-hidden="true" />}
          </Button>
          <p className="auth-switch">
            <button type="button" disabled={busy} onClick={openRecovery}>Quên mật khẩu?</button>
          </p>
        </form>
        )}
        <footer className="login-card-foot">
          <Link href="/#hoi-dap" replace onNavigate={() => request.current?.abort()}><CircleHelp size={16}/> Hỗ trợ</Link>
        </footer>
      </div>
    </dialog>
  );
}
