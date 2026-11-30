"use client";

import Image from "next/image";
import { useState, type FormEvent } from "react";
import { ArrowRight, Eye, EyeOff, GraduationCap, Lock, User } from "lucide-react";
import { Button } from "@/components/ui/button";
import { api, type Session } from "@/lib/api";

export function Login({ onLogin }: { onLogin: (session: Session) => void }) {
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const [showPassword, setShowPassword] = useState(false);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setBusy(true);
    setError("");
    const form = new FormData(event.currentTarget);
    try {
      onLogin(await api<Session>("auth/login", null, "POST", Object.fromEntries(form)));
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : "Không thể đăng nhập. Vui lòng thử lại.");
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="login-shell">
      <div className="login-grid">
        <section className="login-showcase" aria-labelledby="login-intro">
          <div className="login-identity">
            <span className="brand-mark" aria-hidden="true"><GraduationCap size={20} /></span>
            <span>Lao động sinh viên</span>
          </div>
          <div className="login-showcase-copy">
            <h2 id="login-intro">Đăng ký lao động.<br />Theo dõi đóng góp.</h2>
            <p>Tìm đợt phù hợp, xem lịch tham gia và theo dõi số buổi được công nhận.</p>
          </div>
          <figure className="login-photo">
            <Image src="/campus-volunteers.webp" alt="" width={1536} height={1024} sizes="(max-width: 760px) 100vw, 54vw" preload />
          </figure>
        </section>

        <main className="login-card-col">
          <form className="login-card" onSubmit={submit} aria-busy={busy}>
            <div className="login-head">
              <h1>Đăng nhập</h1>
              <p>Dùng tài khoản được cấp cho sinh viên hoặc quản trị viên.</p>
            </div>
            <div className="field">
              <label htmlFor="login-username">Tên đăng nhập</label>
              <div className="input-icon">
                <User size={17} aria-hidden="true" />
                <input id="login-username" name="username" required autoComplete="username" maxLength={100} />
              </div>
            </div>
            <div className="field">
              <label htmlFor="login-password">Mật khẩu</label>
              <div className="input-icon has-action">
                <Lock size={17} aria-hidden="true" />
                <input id="login-password" name="password" type={showPassword ? "text" : "password"}
                  required autoComplete="current-password" maxLength={256} />
                <button type="button" className="pwd-toggle"
                  aria-label={showPassword ? "Ẩn mật khẩu" : "Hiện mật khẩu"}
                  onClick={() => setShowPassword(value => !value)}>
                  {showPassword ? <EyeOff size={17} aria-hidden="true" /> : <Eye size={17} aria-hidden="true" />}
                </button>
              </div>
            </div>
            {error && <p className="error" role="alert">{error}</p>}
            <Button disabled={busy}>
              {busy ? "Đang đăng nhập…" : "Đăng nhập"}
              {!busy && <ArrowRight size={17} aria-hidden="true" />}
            </Button>
            <p className="login-card-foot">Hệ thống DEMO · Môn Công nghệ Web</p>
          </form>
        </main>
      </div>
    </div>
  );
}
