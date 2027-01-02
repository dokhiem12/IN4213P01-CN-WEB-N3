"use client";

import Link from "next/link";
import { useEffect, useRef, useState, type FormEvent } from "react";
import { FilePenLine } from "lucide-react";
import { Button } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeading } from "@/components/ui/page-heading";
import { api, time, type Page, type Session } from "@/lib/api";
import { useData } from "@/lib/use-data";

const statuses = { Pending: "Chờ duyệt", Approved: "Đã duyệt", Rejected: "Từ chối", Cancelled: "Đã hủy" };
const attendanceLabels = { Present: "Có mặt", Absent: "Vắng" };

type Correction = {
  id: string; activityId: string; activityTitle: string; studentCode: string; fullName: string;
  newAttendance: keyof typeof attendanceLabels; oldSessions: number; newSessions: number; reason: string;
  status: keyof typeof statuses; createdBy: string; createdByName: string; createdAt: string;
  decidedByName: string | null; decidedAt: string | null; decisionReason: string | null;
};

export function CorrectionDialog({ session, activityId, registrationId, studentLabel, maxSessions, onClose, onSaved }: {
  session: Session; activityId: string; registrationId: string; studentLabel: string; maxSessions: number;
  onClose: () => void; onSaved: () => void;
}) {
  const modal = useRef<HTMLDialogElement>(null);
  const [attendance, setAttendance] = useState<"Present" | "Absent">("Present");
  const [sessions, setSessions] = useState(String(maxSessions));
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState(false);
  const [failure, setFailure] = useState("");
  useEffect(() => {
    const dialog = modal.current!;
    dialog.showModal();
    return () => dialog.close();
  }, []);

  async function submit(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setFailure("");
    try {
      await api(`admin/activities/${activityId}/registrations/${registrationId}/corrections`, session, "POST",
        { attendance, sessions: attendance === "Absent" ? 0 : Number(sessions), reason });
      onSaved();
    } catch (error) {
      setFailure((error as Error).message);
      setBusy(false);
    }
  }

  return (
    <dialog className="reset-code-dialog" ref={modal} aria-labelledby="correction-title" onCancel={onClose}>
      <h2 id="correction-title">Lập phiếu điều chỉnh</h2>
      <p>{studentLabel}. Số buổi chỉ thay đổi sau khi một cán bộ khác duyệt.</p>
      <form onSubmit={submit}>
        <p><label>Kết quả đúng{" "}
          <select value={attendance} onChange={(e) => setAttendance(e.target.value as "Present" | "Absent")}>
            <option value="Present">Có mặt</option>
            <option value="Absent">Vắng</option>
          </select>
        </label></p>
        <p><label>Số buổi đúng{" "}
          <input type="number" min={0} max={maxSessions} step={0.01} required disabled={attendance === "Absent"}
            value={attendance === "Absent" ? "0" : sessions} onChange={(e) => setSessions(e.target.value)} />
        </label></p>
        <p><label>Lý do{" "}
          <textarea required maxLength={500} value={reason} onChange={(e) => setReason(e.target.value)} />
        </label></p>
        {failure && <p className="error" role="alert">{failure}</p>}
        <div className="row between">
          <Button type="button" variant="outline" onClick={onClose}>Đóng</Button>
          <Button type="submit" disabled={busy}>Gửi phiếu</Button>
        </div>
      </form>
    </dialog>
  );
}

export function Corrections({ session }: { session: Session }) {
  const [page, setPage] = useState(1);
  const [status, setStatus] = useState("Pending");
  const [busy, setBusy] = useState(false);
  const [failure, setFailure] = useState("");
  const { data, error, reload } = useData<Page<Correction>>(
    "admin/corrections?page=" + page + (status ? "&status=" + status : ""), session);

  async function decide(row: Correction, action: "approve" | "reject" | "cancel") {
    let body: { reason: string } | undefined;
    if (action === "reject") {
      const reason = window.prompt("Lý do từ chối:")?.trim();
      if (!reason) return;
      body = { reason };
    } else if (!window.confirm(action === "approve" ? "Duyệt phiếu và cập nhật số buổi?" : "Hủy phiếu này?")) return;
    setBusy(true);
    setFailure("");
    try {
      await api(`admin/corrections/${row.id}/${action}`, session, "POST", body);
    } catch (problem) {
      setFailure((problem as Error).message);
    } finally {
      reload();
      setBusy(false);
    }
  }

  return (
    <>
      <PageHeading title="Phiếu điều chỉnh" icon={FilePenLine}
        description="Sửa sai sót sau khi đợt đã hoàn tất. Người lập không tự duyệt được." />
      <p><label>Trạng thái{" "}
        <select value={status} onChange={(e) => { setStatus(e.target.value); setPage(1); }}>
          <option value="">Tất cả</option>
          {Object.entries(statuses).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
        </select>
      </label></p>
      {failure && <p className="error" role="alert">{failure}</p>}
      {error ? <p className="error" role="alert">{error}</p> : !data ? <p role="status">Đang tải phiếu…</p> :
        data.items.length === 0 ? <EmptyState icon={FilePenLine}>Không có phiếu nào.</EmptyState> :
        <div className="card scroll record-list">
          <table aria-label="Phiếu điều chỉnh">
            <thead><tr><th>Sinh viên</th><th>Thay đổi</th><th>Lý do</th><th>Trạng thái</th><th>Thao tác</th></tr></thead>
            <tbody>{data.items.map((row) => (
              <tr key={row.id}>
                <td className="record-title">
                  <span className="cell-title">{row.studentCode} · {row.fullName}</span>
                  <div className="cell-sub"><Link href={`/admin/activities/${row.activityId}/registrations`}>{row.activityTitle}</Link></div>
                </td>
                <td data-label="Thay đổi">{`${attendanceLabels[row.newAttendance]}: ${row.oldSessions} → ${row.newSessions} buổi`}</td>
                <td data-label="Lý do">{row.reason}
                  <div className="cell-sub">{row.createdByName} · {time(row.createdAt)}</div>
                </td>
                <td data-label="Trạng thái">{statuses[row.status]}
                  {row.decidedAt && <div className="cell-sub">{row.decidedByName} · {time(row.decidedAt)}</div>}
                  {row.decisionReason && <div className="cell-sub">{row.decisionReason}</div>}
                </td>
                <td className="record-actions">{row.status === "Pending" && <div className="row">
                  {row.createdBy === session.account.id ?
                    <Button variant="outline" className="sm" disabled={busy} onClick={() => void decide(row, "cancel")}>Hủy phiếu</Button> :
                    <>
                      <Button className="sm" disabled={busy} onClick={() => void decide(row, "approve")}>Duyệt</Button>
                      <Button variant="outline" className="sm" disabled={busy} onClick={() => void decide(row, "reject")}>Từ chối</Button>
                    </>}
                </div>}</td>
              </tr>
            ))}</tbody>
          </table>
        </div>}
      {(page > 1 || data?.hasMore) && <div className="pagination">
        <Button variant="outline" disabled={page === 1} onClick={() => setPage(page - 1)}>Trang trước</Button>
        <span>Trang {page}</span>
        <Button variant="outline" disabled={!data?.hasMore} onClick={() => setPage(page + 1)}>Trang sau</Button>
      </div>}
    </>
  );
}
