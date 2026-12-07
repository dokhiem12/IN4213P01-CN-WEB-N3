"use client";

import { useState, type FormEvent } from "react";
import { Button } from "@/components/ui/button";
import { api, ApiError, type Session } from "@/lib/api";

type AssignmentOutcome = {
  studentCode: string;
  registrationId: string | null;
  message: string | null;
};

export function RosterAssignment({
  activityId,
  session,
  onAssigned,
}: {
  activityId: string;
  session: Session;
  onAssigned: () => void;
}) {
  const [busy, setBusy] = useState(false);
  const [failure, setFailure] = useState("");
  const [outcomes, setOutcomes] = useState<AssignmentOutcome[]>([]);
  const assigned = outcomes.filter(row => row.registrationId).length;

  async function assign(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const value = String(new FormData(event.currentTarget).get("studentCodes"));
    const studentCodes = value.split(/[\n,;]+/).map(code => code.trim()).filter(Boolean);
    if (studentCodes.length < 1 || studentCodes.length > 200) {
      setFailure("Nhập từ 1 đến 200 mã sinh viên.");
      return;
    }
    if (!window.confirm(`Xác nhận ghi danh cho ${studentCodes.length} mã sinh viên?`)) return;
    setBusy(true);
    setFailure("");
    setOutcomes([]);
    try {
      const results = await api<AssignmentOutcome[]>(`admin/activities/${activityId}/registrations/assign`,
        session, "POST", { studentCodes });
      setOutcomes(results);
      onAssigned();
    } catch (error) {
      setFailure(error instanceof ApiError ? (error.fieldErrors.studentCodes?.[0] ?? error.message) : (error as Error).message);
    } finally {
      setBusy(false);
    }
  }

  return (
    <section className="card form-card roster-assignment" aria-labelledby="roster-heading">
      <form onSubmit={assign}>
        <div className="form-section">
          <div className="form-section-head">
            <h2 id="roster-heading">Gán danh sách sinh viên</h2>
            <p>Sinh viên được gán thành công sẽ thấy đợt trong Lao động của tôi.</p>
          </div>
          <div className="field">
            <label htmlFor="roster-codes">Danh sách mã sinh viên</label>
            <textarea id="roster-codes" name="studentCodes" required rows={4} maxLength={8400}
              aria-describedby="roster-help" />
            <small id="roster-help">Nhập mỗi mã một dòng hoặc phân cách bằng dấu phẩy.</small>
          </div>
          {failure && <p className="error" role="alert">{failure}</p>}
        </div>
        <div className="form-footer">
          <Button disabled={busy}>{busy ? "Đang gán…" : "Gán danh sách"}</Button>
        </div>
      </form>
      {outcomes.length > 0 && (
        <div className="form-section">
          <p role="status">{assigned} đã gán · {outcomes.length - assigned} cần kiểm tra</p>
          <ul className="roster-outcomes">
            {outcomes.map((row, index) => (
              <li key={index}>
                <strong>{row.studentCode}</strong>
                <span>{row.message ?? "Đã gán"}</span>
              </li>
            ))}
          </ul>
        </div>
      )}
    </section>
  );
}
