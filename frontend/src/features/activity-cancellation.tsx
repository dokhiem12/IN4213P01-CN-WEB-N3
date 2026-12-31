"use client";

import { useState, type FormEvent } from "react";
import { Button } from "@/components/ui/button";
import { api, ApiError, type Session } from "@/lib/api";

export function ActivityCancellation({
  activityId,
  session,
  onCancelled,
}: {
  activityId: string;
  session: Session;
  onCancelled: () => void;
}) {
  const [busy, setBusy] = useState(false);
  const [failure, setFailure] = useState("");

  async function cancel(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const reason = String(new FormData(event.currentTarget).get("reason")).trim();
    if (!reason) {
      setFailure("Nhập lý do hủy đợt.");
      return;
    }
    if (!window.confirm("Xác nhận hủy cả đợt và thông báo cho sinh viên đã đăng ký?")) return;
    setBusy(true);
    setFailure("");
    try {
      await api(`admin/activities/${activityId}/cancel`, session, "POST", { reason });
      onCancelled();
    } catch (error) {
      setFailure(error instanceof ApiError ? (error.fieldErrors.reason?.[0] ?? error.message) : (error as Error).message);
    } finally {
      setBusy(false);
    }
  }

  return (
    <details className="card form-card activity-cancel">
      <summary>Hủy cả đợt lao động</summary>
      <form onSubmit={cancel}>
        <div className="form-section">
          <div className="field">
            <label htmlFor="activity-cancellation-reason">Lý do hủy đợt</label>
            <textarea id="activity-cancellation-reason" name="reason" required maxLength={1000} rows={3} />
          </div>
          {failure && <p className="error" role="alert">{failure}</p>}
        </div>
        <div className="form-footer">
          <Button variant="outline" disabled={busy}>{busy ? "Đang hủy…" : "Xác nhận hủy đợt"}</Button>
        </div>
      </form>
    </details>
  );
}
