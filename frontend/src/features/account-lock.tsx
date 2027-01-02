"use client";

import { useState, type FormEvent } from "react";
import { Button } from "@/components/ui/button";
import { api, ApiError, time, type Session, type Student } from "@/lib/api";

/** Staff lock the account of a student who has left the school; the labor history is kept. */
export function AccountLockPanel({ session, student, onDone }: {
  session: Session; student: Student; onDone: () => void;
}) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const locked = Boolean(student.lockedAt);

  async function save(method: "POST" | "DELETE", body?: { reason: string }) {
    setBusy(true);
    setError("");
    try {
      await api(`admin/students/${student.id}/lock`, session, method, body);
      onDone();
    } catch (failure) {
      setError(failure instanceof ApiError
        ? Object.values(failure.fieldErrors).flat()[0] ?? failure.message
        : "Không thể cập nhật tài khoản. Vui lòng thử lại.");
    } finally {
      setBusy(false);
    }
  }

  function lock(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const reason = String(new FormData(event.currentTarget).get("reason"));
    if (window.confirm(`Khóa tài khoản ${student.studentCode}? Sinh viên bị đăng xuất ngay và không đăng nhập được nữa.`))
      void save("POST", { reason });
  }

  function unlock() {
    if (window.confirm(`Mở khóa tài khoản ${student.studentCode}? Sinh viên đăng nhập lại được bằng mật khẩu cũ.`))
      void save("DELETE");
  }

  return (
    <section className="card profile-card" aria-label="Khóa tài khoản">
      <div className="panel-head">
        <h2>{locked ? "Tài khoản đang bị khóa" : "Khóa tài khoản"}</h2>
        {locked && <Button variant="outline" className="sm" disabled={busy} onClick={unlock}>Mở khóa tài khoản</Button>}
      </div>
      {locked ? (
        <p>Khóa lúc {time(student.lockedAt!)}. Lý do: {student.lockReason}</p>
      ) : (
        <form onSubmit={lock}>
          <p className="cell-sub">
            Dùng khi sinh viên đã nghỉ học. Lịch sử và số buổi vẫn được giữ. Quyền lớp phó bị thu hồi.
            Các đợt sắp tới vẫn giữ suất, hãy vào Điểm danh &amp; kết quả của đợt để loại sinh viên nếu cần.
          </p>
          <div className="field">
            <label htmlFor="lock-reason">Lý do khóa</label>
            <input id="lock-reason" name="reason" required maxLength={300} placeholder="vd. Đã nghỉ học từ học kỳ 2" />
          </div>
          <Button variant="outline" className="sm" disabled={busy}>Khóa tài khoản</Button>
        </form>
      )}
      {error && <p className="error" role="alert">{error}</p>}
    </section>
  );
}
