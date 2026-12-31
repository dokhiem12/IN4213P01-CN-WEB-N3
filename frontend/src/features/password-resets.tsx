"use client";

import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import { Copy, KeyRound, RotateCw } from "lucide-react";
import { BackLink } from "@/components/ui/back-link";
import { Button } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeading } from "@/components/ui/page-heading";
import { api, ApiError, time, type Page, type Session } from "@/lib/api";
import { studentName } from "@/lib/display-labels";
import { useData } from "@/lib/use-data";

type ResetRow = {
  id: string; studentId: string; studentCode: string; fullName: string; className: string;
  submittedAt: string; expiresAt: string | null; isActive: boolean;
};
type IssuedCode = { code: string; expiresAt: string; studentCode: string };

function CodeDialog({ issued, onClose }: { issued: IssuedCode; onClose: () => void }) {
  const modal = useRef<HTMLDialogElement>(null);
  const [message, setMessage] = useState("");
  useEffect(() => {
    const dialog = modal.current!;
    dialog.showModal();
    return () => dialog.close();
  }, []);
  async function copy() {
    try {
      await navigator.clipboard.writeText(issued.code);
      setMessage("Đã sao chép mã.");
    } catch {
      setMessage("Hãy chọn và sao chép mã thủ công.");
    }
  }
  return (
    <dialog className="reset-code-dialog" ref={modal} aria-labelledby="issued-title" onCancel={onClose}>
      <h2 id="issued-title">Mã khôi phục cho {issued.studentCode}</h2>
      <p>Chỉ chuyển mã trực tiếp cho sinh viên đã xác minh hoặc qua kênh chính thức của trường.</p>
      <code>{issued.code}</code>
      <p>Mã chỉ hiển thị một lần và hết hạn lúc {time(issued.expiresAt)}.</p>
      {message && <p role="status">{message}</p>}
      <div className="row between">
        <Button variant="outline" onClick={copy}><Copy size={16} /> Sao chép mã</Button>
        <Button onClick={onClose}>Đóng</Button>
      </div>
    </dialog>
  );
}

export function PasswordResets({ session }: { session: Session }) {
  const [page, setPage] = useState(1);
  const [busy, setBusy] = useState(false);
  const [issued, setIssued] = useState<IssuedCode | null>(null);
  const [notice, setNotice] = useState({ message: "", error: false });
  const { data, error, reload } = useData<Page<ResetRow>>("admin/password-resets?page=" + page, session);

  async function processRequest(row: ResetRow, issue: boolean) {
    const question = issue
      ? "Bạn đã xác minh danh tính sinh viên " + row.studentCode + " qua kênh chính thức và muốn cấp mã khôi phục?"
      : "Hủy yêu cầu của " + row.studentCode + " và vô hiệu hóa mã đã cấp (nếu có)?";
    if (busy || !window.confirm(question)) return;
    setBusy(true);
    setNotice({ message: "", error: false });
    const path = "admin/password-resets/" + row.id;
    try {
      if (issue) {
        const result = await api<IssuedCode>(path + "/issue", session, "POST");
        setIssued({ ...result, studentCode: row.studentCode });
      } else {
        await api(path, session, "DELETE");
        setNotice({ message: "Đã hủy yêu cầu của " + row.studentCode + ".", error: false });
        if (page > 1 && data?.items.length === 1) setPage(page - 1);
      }
    } catch (failure) {
      setNotice({ error: true, message: failure instanceof ApiError ? failure.message : "Không thể xử lý yêu cầu. Vui lòng thử lại." });
    } finally {
      reload();
      setBusy(false);
    }
  }

  return (
    <>
      <BackLink href="/admin/students">Sinh viên</BackLink>
      <PageHeading title="Khôi phục mật khẩu" icon={KeyRound}
        description="Xác minh danh tính qua kênh chính thức của trường trước khi cấp mã. Mã dùng một lần trong 15 phút và sẽ tự thu hồi OTP email đang hoạt động (nếu có). Yêu cầu sẽ biến mất khi sinh viên đặt lại mật khẩu."
        actions={<Button variant="outline" disabled={busy} onClick={reload}><RotateCw size={15} /> Tải lại</Button>} />
      {issued && <CodeDialog issued={issued} onClose={() => setIssued(null)} />}
      {notice.message && <p className={notice.error ? "error" : "success"} role={notice.error ? "alert" : "status"}>{notice.message}</p>}
      {error ? <p role="alert" className="error">{error}</p> : !data ? <p role="status">Đang tải yêu cầu…</p> :
        data.items.length === 0 ? <EmptyState icon={KeyRound}>Chưa có yêu cầu khôi phục mật khẩu.</EmptyState> :
        <div className="card scroll record-list">
          <table aria-label="Yêu cầu khôi phục mật khẩu">
            <thead><tr><th>Sinh viên</th><th>Ngày gửi</th><th>Trạng thái</th><th>Thao tác</th></tr></thead>
            <tbody>{data.items.map(row => (
              <tr key={row.id}>
                <td className="record-title">
                  <Link className="cell-title" href={"/admin/students/" + row.studentId + "/edit"}>{studentName(row.fullName)}</Link>
                  <div className="cell-sub">{row.studentCode} · {row.className}</div>
                </td>
                <td data-label="Ngày gửi">{time(row.submittedAt)}</td>
                <td data-label="Trạng thái">
                  <span className={"badge " + (row.isActive ? "status-open" : "status-closed")}>
                    {row.isActive ? "Đã cấp mã" : row.expiresAt ? "Mã hết hạn" : "Chờ xác minh"}
                  </span>
                  {row.isActive && row.expiresAt && <div className="cell-sub">Hết hạn {time(row.expiresAt)}</div>}
                </td>
                <td className="record-actions"><div className="row">
                  {!row.isActive && <Button className="sm" disabled={busy} onClick={() => processRequest(row, true)}>
                    <KeyRound size={15} />{row.expiresAt ? "Cấp lại mã" : "Cấp mã"}
                  </Button>}
                  <Button variant="outline" className="sm" disabled={busy} onClick={() => processRequest(row, false)}>Hủy yêu cầu</Button>
                </div></td>
              </tr>
            ))}</tbody>
          </table>
        </div>}
      {(page > 1 || data?.hasMore) && <div className="pagination">
        <Button variant="outline" disabled={page === 1 || busy} onClick={() => setPage(page - 1)}>Trang trước</Button>
        <span>Trang {page}</span>
        <Button variant="outline" disabled={!data?.hasMore || busy} onClick={() => setPage(page + 1)}>Trang sau</Button>
      </div>}
    </>
  );
}
