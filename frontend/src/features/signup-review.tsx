"use client";

import { useState } from "react";
import { ClipboardList, Check, RotateCw } from "lucide-react";
import { BackLink } from "@/components/ui/back-link";
import { PageHeading } from "@/components/ui/page-heading";
import { Button } from "@/components/ui/button";
import { api, ApiError, time, type Page, type Session } from "@/lib/api";
import { useData } from "@/lib/use-data";

type Signup = {
  id: string;
  studentCode: string;
  fullName: string;
  className: string;
  faculty: string;
  email: string;
  submittedAt: string;
};

export function SignupReview({ session }: { session: Session }) {
  const [page, setPage] = useState(1);
  const [pending, setPending] = useState("");
  const [feedback, setFeedback] = useState({ message: "", error: false });
  const { data, error, reload } = useData<Page<Signup>>("admin/signups?page=" + page, session);

  async function review(row: Signup, approve: boolean) {
    const question = approve
      ? "Bạn đã xác minh người gửi và đối chiếu hồ sơ? Kích hoạt tài khoản sinh viên cho "
      : "Từ chối và xóa yêu cầu đăng ký của ";
    if (pending || !window.confirm(question + row.fullName + " (" + row.studentCode + ")?")) return;
    setPending(row.id);
    setFeedback({ message: "", error: false });
    try {
      await api("admin/signups/" + row.id + (approve ? "/approve" : "/reject"), session, "POST");
      setFeedback({ message: (approve ? "Đã kích hoạt tài khoản " : "Đã từ chối yêu cầu của ") + row.studentCode + ".", error: false });
      if (page > 1 && data?.items.length === 1) setPage(page - 1);
      else reload();
    } catch (failure) {
      setFeedback({ message: failure instanceof ApiError ? failure.message : "Không thể xử lý yêu cầu. Vui lòng thử lại.", error: true });
      reload();
    } finally {
      setPending("");
    }
  }

  return (
    <>
      <BackLink href="/admin/students">Sinh viên</BackLink>
      <PageHeading title="Duyệt tài khoản" icon={ClipboardList}
        description="Đối chiếu MSSV, họ tên, lớp và khoa với hồ sơ trường. Xác minh người gửi qua kênh liên hệ chính thức trước khi duyệt. Email dưới đây do người đăng ký tự nhập."
        actions={<Button variant="outline" disabled={!!pending} onClick={reload}><RotateCw size={15}/> Tải lại</Button>} />
      {feedback.message && <p className={feedback.error ? "error" : "success"} role={feedback.error ? "alert" : "status"}>{feedback.message}</p>}
      {error ? <p role="alert" className="error">{error}</p> : !data ? <p role="status">Đang tải yêu cầu…</p> :
        data.items.length === 0 ? <p className="card">Chưa có yêu cầu nào chờ duyệt.</p> :
        <div className="card scroll record-list">
          <table aria-label="Tài khoản chờ duyệt">
            <thead><tr><th>Sinh viên</th><th>Lớp / khoa</th><th>Email trường</th><th>Ngày gửi</th><th>Thao tác</th></tr></thead>
            <tbody>
              {data.items.map(row => (
                <tr key={row.id}>
                  <td data-label="Sinh viên"><strong>{row.fullName}</strong><div className="cell-sub">{row.studentCode}</div></td>
                  <td data-label="Lớp / khoa">{row.className}<div className="cell-sub">{row.faculty}</div></td>
                  <td data-label="Email trường">{row.email}</td>
                  <td data-label="Ngày gửi">{time(row.submittedAt)}</td>
                  <td className="record-actions"><div className="row">
                    <Button className="sm" disabled={!!pending} onClick={() => review(row, true)}>
                      <Check size={15}/>{pending === row.id ? "Đang xử lý…" : "Duyệt"}
                    </Button>
                    <Button variant="outline" className="sm" disabled={!!pending} onClick={() => review(row, false)}>Từ chối</Button>
                  </div></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>}
      {(page > 1 || data?.hasMore) && <div className="pagination">
        <Button variant="outline" disabled={page === 1 || !!pending} onClick={() => setPage(page - 1)}>Trang trước</Button>
        <span>Trang {page}</span>
        <Button variant="outline" disabled={!data?.hasMore || !!pending} onClick={() => setPage(page + 1)}>Trang sau</Button>
      </div>}
    </>
  );
}
