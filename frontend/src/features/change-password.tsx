"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { Eye, EyeOff, KeyRound } from "lucide-react";
import { Button } from "@/components/ui/button";
import { useSession } from "@/features/auth-context";
import { apiRequest, ApiError, type Session } from "@/lib/api";

interface PasswordFieldProps {
  id: string;
  name: string;
  label: string;
  autoComplete: string;
  visible: boolean;
  onToggle: () => void;
  disabled: boolean;
  minLength?: number;
  placeholder?: string;
}

function PasswordField({
  id,
  name,
  label,
  autoComplete,
  visible,
  onToggle,
  disabled,
  minLength,
  placeholder,
}: PasswordFieldProps) {
  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      <div className="input-action">
        <input
          id={id}
          name={name}
          type={visible ? "text" : "password"}
          autoComplete={autoComplete}
          required
          minLength={minLength}
          maxLength={256}
          placeholder={placeholder}
          disabled={disabled}
        />
        <button
          type="button"
          className="pwd-toggle"
          aria-label={visible ? `Ẩn ${label.toLowerCase()}` : `Hiện ${label.toLowerCase()}`}
          onClick={onToggle}
          disabled={disabled}
        >
          {visible ? <EyeOff size={18} aria-hidden="true" /> : <Eye size={18} aria-hidden="true" />}
        </button>
      </div>
    </div>
  );
}

export function ChangePasswordCard() {
  const { session, setSession } = useSession();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [success, setSuccess] = useState("");
  const [showCurrent, setShowCurrent] = useState(false);
  const [showNew, setShowNew] = useState(false);
  const [showConfirm, setShowConfirm] = useState(false);
  const abort = useRef<AbortController | null>(null);
  const form = useRef<HTMLFormElement>(null);

  useEffect(() => () => abort.current?.abort(), []);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy || !session) return;

    const fields = new FormData(event.currentTarget);
    const currentPassword = String(fields.get("currentPassword") ?? "");
    const newPassword = String(fields.get("newPassword") ?? "");
    const confirmPassword = String(fields.get("confirmPassword") ?? "");

    setSuccess("");
    if (!currentPassword) return setError("Vui lòng nhập mật khẩu hiện tại.");
    if (
      newPassword.length < 8 ||
      newPassword.length > 256 ||
      !/[A-Z]/.test(newPassword) ||
      !/[a-z]/.test(newPassword) ||
      !/\d/.test(newPassword)
    )
      return setError("Mật khẩu mới phải có từ 8 đến 256 ký tự, gồm chữ hoa, chữ thường và số.");
    if (newPassword === currentPassword)
      return setError("Mật khẩu mới phải khác mật khẩu hiện tại.");
    if (newPassword !== confirmPassword)
      return setError("Mật khẩu nhập lại chưa khớp.");

    const controller = new AbortController();
    abort.current = controller;
    setBusy(true);
    setError("");
    try {
      const response = await apiRequest(
        "auth/change-password",
        session,
        "POST",
        { currentPassword, newPassword },
        controller.signal,
      );
      if (controller.signal.aborted) return;
      const nextSession = (await response.json()) as Session;
      if (controller.signal.aborted) return;
      setSession(nextSession);
      form.current?.reset();
      setShowCurrent(false);
      setShowNew(false);
      setShowConfirm(false);
      setSuccess("Đã đổi mật khẩu thành công. Các phiên đăng nhập cũ đã được đăng xuất.");
    } catch (failure) {
      if (!controller.signal.aborted) {
        setError(
          failure instanceof ApiError
            ? Object.values(failure.fieldErrors).flat()[0] ?? failure.message
            : "Không thể kết nối. Vui lòng thử lại.",
        );
      }
    } finally {
      if (!controller.signal.aborted) setBusy(false);
    }
  }

  return (
    <section className="card" style={{ marginTop: 20 }} aria-labelledby="change-password-heading">
      <div className="form-section-head" style={{ marginBottom: 14 }}>
        <h2 id="change-password-heading">Đổi mật khẩu</h2>
        <p className="muted">
          Chủ động cập nhật mật khẩu tài khoản do trường cấp. Thao tác này sẽ kết thúc các phiên đăng nhập trước đó.
        </p>
      </div>
      <form ref={form} onSubmit={submit} aria-busy={busy} style={{ maxWidth: 460 }}>
        <PasswordField
          id="current-password"
          name="currentPassword"
          label="Mật khẩu hiện tại"
          autoComplete="current-password"
          visible={showCurrent}
          onToggle={() => setShowCurrent(value => !value)}
          disabled={busy}
        />
        <PasswordField
          id="new-password"
          name="newPassword"
          label="Mật khẩu mới"
          autoComplete="new-password"
          visible={showNew}
          onToggle={() => setShowNew(value => !value)}
          minLength={8}
          placeholder="Từ 8 ký tự, gồm chữ hoa, chữ thường và số"
          disabled={busy}
        />
        <PasswordField
          id="confirm-new-password"
          name="confirmPassword"
          label="Nhập lại mật khẩu mới"
          autoComplete="new-password"
          visible={showConfirm}
          onToggle={() => setShowConfirm(value => !value)}
          minLength={8}
          disabled={busy}
        />
        {error && <p className="error" role="alert">{error}</p>}
        {success && <p className="success" role="status">{success}</p>}
        <Button type="submit" disabled={busy}>
          <KeyRound size={16} aria-hidden="true" />
          {busy ? "Đang cập nhật…" : "Đổi mật khẩu"}
        </Button>
      </form>
    </section>
  );
}
