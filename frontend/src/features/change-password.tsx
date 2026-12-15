"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { KeyRound } from "lucide-react";
import { Button } from "@/components/ui/button";
import { useSession } from "@/features/auth-context";
import { apiRequest, ApiError, type Session } from "@/lib/api";

export function ChangePasswordCard() {
  const { session, setSession } = useSession();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [success, setSuccess] = useState("");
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
    if (newPassword.length < 12 || newPassword.length > 256)
      return setError("Mật khẩu mới phải có từ 12 đến 256 ký tự.");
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
        <div className="field">
          <label htmlFor="current-password">Mật khẩu hiện tại</label>
          <input
            id="current-password"
            name="currentPassword"
            type="password"
            autoComplete="current-password"
            required
            maxLength={256}
            disabled={busy}
          />
        </div>
        <div className="field">
          <label htmlFor="new-password">Mật khẩu mới</label>
          <input
            id="new-password"
            name="newPassword"
            type="password"
            autoComplete="new-password"
            required
            minLength={12}
            maxLength={256}
            placeholder="Từ 12 đến 256 ký tự"
            disabled={busy}
          />
        </div>
        <div className="field">
          <label htmlFor="confirm-new-password">Nhập lại mật khẩu mới</label>
          <input
            id="confirm-new-password"
            name="confirmPassword"
            type="password"
            autoComplete="new-password"
            required
            minLength={12}
            maxLength={256}
            disabled={busy}
          />
        </div>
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
