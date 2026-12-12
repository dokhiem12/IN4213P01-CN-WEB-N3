"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { ArrowRight, CheckCircle2, Eye, EyeOff } from "lucide-react";
import { Button } from "@/components/ui/button";
import { apiRequest, ApiError } from "@/lib/api";

const fields = [
  ["studentCode", "Mã sinh viên (MSSV)", "Nhập mã sinh viên", 40, "username"],
  ["fullName", "Họ và tên", "Nhập họ và tên", 150, "name"],
  ["className", "Lớp", "Nhập mã lớp", 100, "off"],
  ["faculty", "Khoa", "Nhập tên khoa", 120, "off"],
  ["email", "Email trường", "sinhvien@example.edu", 254, "email"],
  ["password", "Mật khẩu", "Từ 12 ký tự", 256, "new-password"],
  ["confirmPassword", "Nhập lại mật khẩu", "Xác nhận mật khẩu", 256, "new-password"],
] as const;

export function SignupForm({ onBack }: { onBack: (username?: string) => void }) {
  const [submitted, setSubmitted] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [errors, setErrors] = useState<Record<string, string[]>>({});
  const [visible, setVisible] = useState(false);
  const request = useRef<AbortController | null>(null);
  useEffect(() => () => request.current?.abort(), []);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy) return;
    const form = event.currentTarget;
    const body = new FormData(form);
    setErrors({});
    setError("");
    if (body.get("password") !== body.get("confirmPassword")) {
      setErrors({ confirmPassword: ["Mật khẩu nhập lại chưa khớp."] });
      form.querySelector<HTMLInputElement>("#signup-confirmPassword")?.focus();
      return;
    }
    body.delete("confirmPassword");
    const controller = new AbortController();
    request.current = controller;
    setBusy(true);
    try {
      await apiRequest("auth/register", null, "POST", Object.fromEntries(body), controller.signal);
      if (!controller.signal.aborted) setSubmitted(String(body.get("studentCode")).trim().toUpperCase());
    } catch (failure) {
      if (controller.signal.aborted) return;
      if (failure instanceof ApiError) {
        setErrors(failure.fieldErrors ?? {});
        setError(failure.message);
      } else setError("Không thể kết nối. Vui lòng thử lại.");
    } finally {
      if (!controller.signal.aborted) setBusy(false);
    }
  }

  if (submitted) return (
    <div className="signup-sent">
      <CheckCircle2 size={42} aria-hidden="true" />
      <h2 id="login-title" role="status">Đã gửi yêu cầu đăng ký</h2>
      <p>Cán bộ sẽ đối chiếu hồ sơ. Sau khi được duyệt, bạn dùng MSSV <strong>{submitted}</strong> và mật khẩu vừa tạo để đăng nhập.</p>
      <Button autoFocus onClick={() => onBack(submitted)}>Về đăng nhập <ArrowRight size={17}/></Button>
    </div>
  );

  return (
    <form className="signup-form" onSubmit={submit} aria-busy={busy}>
      <div className="login-head">
        <h2 id="login-title">Đăng ký tài khoản</h2>
        <p>Dùng MSSV để đăng nhập sau khi cán bộ duyệt hồ sơ.</p>
      </div>
      <div className="signup-grid">
        {fields.map(([key, label, placeholder, max, autocomplete]) => {
          const secret = autocomplete === "new-password";
          const id = "signup-" + key;
          const message = errors[key]?.[0];
          return (
            <div key={key} className={"field" + (key === "email" ? " field-full" : "")}>
              <label htmlFor={id}>{label}</label>
              <div className={secret ? "input-icon has-action" : undefined}>
                <input id={id} name={key} type={secret && !visible ? "password" : key === "email" ? "email" : "text"}
                  placeholder={placeholder} autoComplete={autocomplete} required readOnly={busy} maxLength={max}
                  minLength={secret ? 12 : 1} aria-invalid={!!message} aria-describedby={message ? id + "-error" : undefined}
                  onChange={() => {
                    if (message) setErrors(current => ({ ...current, [key]: [] }));
                    if (error) setError("");
                  }}/>
                {secret && <button type="button" className="pwd-toggle" aria-label={(visible ? "Ẩn " : "Hiện ") + label.toLowerCase()}
                  onClick={() => setVisible(value => !value)}>
                  {visible ? <EyeOff size={17}/> : <Eye size={17}/>}
                </button>}
              </div>
              {message && <span className="error" id={id + "-error"}>{message}</span>}
            </div>
          );
        })}
      </div>
      {error && <p className="error" role="alert">{error}</p>}
      <Button disabled={busy}>{busy ? "Đang gửi…" : "Gửi đăng ký"} <ArrowRight size={17}/></Button>
      <p className="auth-switch">Đã có tài khoản? <button type="button" disabled={busy} onClick={() => onBack()}>Đăng nhập</button></p>
    </form>
  );
}
