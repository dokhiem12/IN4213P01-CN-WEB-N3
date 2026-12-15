"use client";

import { useLayoutEffect, useRef, useState, type FormEvent } from "react";
import { ArrowLeft, CheckCircle2, KeyRound, Send } from "lucide-react";
import { Button } from "@/components/ui/button";
import { apiRequest, ApiError } from "@/lib/api";

export function PasswordRecovery({ onBack }: { onBack: () => void }) {
  const [step, setStep] = useState<"request" | "reset" | "done">("request");
  const [studentCode, setStudentCode] = useState("");
  const [requested, setRequested] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const abort = useRef<AbortController | null>(null);
  const form = useRef<HTMLFormElement>(null);
  const reset = step === "reset";

  useLayoutEffect(() => {
    form.current?.closest("dialog")?.scrollTo(0, 0);
    form.current?.querySelector<HTMLElement>(step === "done" ? "button" : step === "reset" && requested
      ? "#reset-code" : "#recovery-student")?.focus({ preventScroll: true });
    return () => abort.current?.abort();
  }, [step, requested]);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy || step === "done") return;
    const fields = new FormData(event.currentTarget);
    if (!studentCode.trim()) return setError("Vui lòng nhập mã sinh viên.");
    if (reset && fields.get("newPassword") !== fields.get("confirmPassword"))
      return setError("Mật khẩu nhập lại chưa khớp.");
    const controller = new AbortController();
    abort.current = controller;
    setBusy(true);
    setError("");
    try {
      const data = reset ? { studentCode, code: fields.get("code"), newPassword: fields.get("newPassword") } : { studentCode };
      await apiRequest(reset ? "auth/reset-password" : "auth/forgot-password", null, "POST", data, controller.signal);
      if (controller.signal.aborted) return;
      setRequested(!reset);
      setStep(reset ? "done" : "reset");
    } catch (failure) {
      if (!controller.signal.aborted) setError(failure instanceof ApiError
        ? Object.values(failure.fieldErrors).flat()[0] ?? failure.message
        : "Không thể kết nối. Vui lòng thử lại.");
    } finally {
      if (!controller.signal.aborted) setBusy(false);
    }
  }

  return (
    <form className="recovery-form" ref={form} onSubmit={submit} aria-busy={busy}>
      {step === "done" ? <>
        <div className="login-head">
          <CheckCircle2 size={36} aria-hidden="true" />
          <h2 id="login-title" role="status">Đã đặt lại mật khẩu</h2>
          <p>Hãy đăng nhập bằng tên tài khoản do trường cấp và mật khẩu mới.</p>
        </div>
        <Button type="button" onClick={onBack}>Về đăng nhập</Button>
      </> : <>
        <div className="login-head">
          <h2 id="login-title">{reset ? "Đặt lại mật khẩu" : "Quên mật khẩu?"}</h2>
          {!reset ? <p>Nhập mã sinh viên để yêu cầu khôi phục tài khoản do trường cấp. Cán bộ sẽ xác minh danh tính trước khi cấp mã.</p>
            : requested ? <p role="status">Đã nhận yêu cầu. Nếu mã sinh viên hợp lệ, hãy liên hệ cán bộ phụ trách để xác minh và nhận mã khôi phục.</p>
            : <p>Nhập mã khôi phục do cán bộ cấp và chọn mật khẩu mới.</p>}
        </div>
        <div className="field">
          <label htmlFor="recovery-student">Mã sinh viên</label>
          <input id="recovery-student" autoComplete="off" required maxLength={40} disabled={busy}
            placeholder="Nhập mã sinh viên" value={studentCode} onChange={event => setStudentCode(event.target.value)} />
        </div>
        {reset && <>
          <div className="field">
            <label htmlFor="reset-code">Mã khôi phục</label>
            <input id="reset-code" name="code" autoComplete="one-time-code" required maxLength={32}
              spellCheck={false} placeholder="Dán mã dùng một lần" disabled={busy} />
            <small>Mã có hiệu lực 15 phút kể từ lúc cấp.</small>
          </div>
          <div className="field">
            <label htmlFor="new-password">Mật khẩu mới</label>
            <input id="new-password" name="newPassword" autoComplete="new-password" type="password" required
              minLength={12} maxLength={256} placeholder="Từ 12 đến 256 ký tự" disabled={busy} />
          </div>
          <div className="field">
            <label htmlFor="confirm-password">Nhập lại mật khẩu mới</label>
            <input id="confirm-password" name="confirmPassword" autoComplete="new-password" type="password"
              required minLength={12} maxLength={256} disabled={busy} />
          </div>
        </>}
        {error && <p className="error" role="alert">{error}</p>}
        <Button type="submit" disabled={busy}>
          {reset ? <KeyRound size={17} /> : <Send size={17} />}
          {busy ? "Đang xử lý…" : reset ? "Đặt lại mật khẩu" : "Gửi yêu cầu"}
        </Button>
        <div className="auth-switch row between">
          <button type="button" disabled={busy} onClick={onBack}><ArrowLeft size={15} /> Về đăng nhập</button>
          <button type="button" disabled={busy} onClick={() => {
            setRequested(false);
            setError("");
            setStep(reset ? "request" : "reset");
          }}>{reset ? "Yêu cầu cấp mã" : "Tôi đã có mã"}</button>
        </div>
      </>}
    </form>
  );
}
