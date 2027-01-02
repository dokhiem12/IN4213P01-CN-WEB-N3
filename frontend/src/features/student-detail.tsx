"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { BackLink } from "@/components/ui/back-link";
import { studentListQuery } from "@/features/students";
import { useState, type KeyboardEvent } from "react";
import { Button } from "@/components/ui/button";
import { StudentCertificatePanel, StudentLaborReductionPanel } from "@/features/completion";
import { AccountLockPanel } from "@/features/account-lock";
import { RepresentativeToggle } from "@/features/class-requests";
import { useData } from "@/lib/use-data";
import { facultyName, studentName } from "@/lib/display-labels";
import {
  activityTime,
  ApiError,
  completionStatuses,
  formatSessions,
  studentGenders,
  time,
  unverifyStudentSchoolEmail,
  verifyStudentSchoolEmail,
  type AdminStudentHistory,
  type History,
  type LaborProgress,
  type Session,
  type Student,
} from "@/lib/api";

const tabs = [
  "Thông tin cá nhân",
  "Lịch sử lao động",
  "Lịch sử điểm danh",
  "Đánh giá của cán bộ",
  "Giảm lao động",
  "Giấy xác nhận",
];

const registrationStatuses = {
  Registered: "Đã đăng ký",
  Completed: "Hoàn thành",
  Absent: "Vắng",
  Cancelled: "Đã hủy",
};

function registrationLabel(item: History) {
  if (item.status === "Completed" && item.attendance === "Absent") return "Vắng";
  if (item.status === "Cancelled") {
    if (item.activityCancellationReason) return "Đợt bị hủy";
    if (item.removalReason) return "Bị gỡ";
    return "Tự hủy";
  }
  return registrationStatuses[item.status as keyof typeof registrationStatuses] ?? item.status;
}

function registrationReason(item: History) {
  return item.removalReason || item.activityCancellationReason || item.recognitionReason ||
    (item.status === "Cancelled" ? "Sinh viên tự hủy đăng ký" : null);
}

function LoadingError({ error, loading }: { error: string; loading: boolean }) {
  if (error) return <p className="error" role="alert">{error}</p>;
  if (loading) return <p role="status">Đang tải dữ liệu…</p>;
  return null;
}

function HistoryTable({ rows, kind }: { rows: History[]; kind: "labor" | "attendance" }) {
  if (rows.length === 0) return <p className="cell-sub">Chưa có dữ liệu.</p>;

  if (kind === "attendance") {
    return (
      <div className="card scroll record-list">
        <table aria-label="Lịch sử điểm danh">
          <thead>
            <tr><th>Đợt lao động</th><th>Trạng thái điểm danh</th><th>Giờ vào</th><th>Giờ ra</th><th>Đến muộn</th></tr>
          </thead>
          <tbody>
            {rows.map((item) => (
              <tr key={item.id}>
                <td className="record-title">
                  <Link className="cell-title" href={"/admin/activities/" + item.activityId}>{item.title}</Link>
                  <div className="cell-sub">{activityTime(item.startAt, item.endAt)}</div>
                </td>
                <td data-label="Trạng thái điểm danh">
                  {item.attendance === "Present" ? "Có mặt" : item.attendance === "Absent" ? "Vắng" : "Chưa ghi nhận"}
                </td>
                <td data-label="Giờ vào">{item.checkedInAt ? time(item.checkedInAt) : "—"}</td>
                <td data-label="Giờ ra">{item.checkedOutAt ? time(item.checkedOutAt) : "—"}</td>
                <td data-label="Đến muộn">
                  {item.checkedInAt ? (item.isLate ? "Có" : "Không") : "—"}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    );
  }

  return (
    <div className="card scroll record-list">
      <table aria-label="Lịch sử lao động">
        <thead>
          <tr><th>Đợt lao động</th><th>Thời gian</th><th>Khu vực</th><th>Trạng thái đăng ký</th><th>Số buổi công nhận</th><th>Lý do</th></tr>
        </thead>
        <tbody>
          {rows.map((item) => (
            <tr key={item.id}>
              <td className="record-title">
                <Link className="cell-title" href={"/admin/activities/" + item.activityId}>{item.title}</Link>
              </td>
              <td data-label="Thời gian">{activityTime(item.startAt, item.endAt)}</td>
              <td data-label="Khu vực">{item.workArea || "—"}</td>
              <td data-label="Trạng thái đăng ký">{registrationLabel(item)}</td>
              <td data-label="Số buổi công nhận">
                {item.recognizedSessions == null ? "—" : `${formatSessions(item.recognizedSessions)} buổi`}
              </td>
              <td data-label="Lý do">{registrationReason(item) || "—"}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function SchoolEmailVerificationToggle({
  session,
  student,
  onDone,
}: {
  session: Session;
  student: Student;
  onDone: () => void;
}) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const verified = Boolean(student.schoolEmailVerifiedAt);
  const hasEmail = Boolean(student.schoolEmail?.trim());

  async function toggle() {
    if (busy) return;
    const prompt = verified
      ? `Bỏ trạng thái xác minh email trường của ${student.studentCode}? Mọi mã OTP đang hoạt động sẽ bị thu hồi.`
      : `Xác nhận email "${student.schoolEmail}" thuộc về sinh viên ${student.studentCode} để bật khôi phục mật khẩu qua OTP?`;
    if (!window.confirm(prompt)) return;
    setBusy(true);
    setError("");
    try {
      if (verified) await unverifyStudentSchoolEmail(student.id, session);
      else await verifyStudentSchoolEmail(student.id, session);
      onDone();
    } catch (failure) {
      setError(failure instanceof ApiError ? failure.message : "Không thể cập nhật trạng thái xác minh email.");
    } finally {
      setBusy(false);
    }
  }

  return (
    <div style={{ marginTop: 6 }}>
      <div className="row" style={{ gap: 8, alignItems: "center", flexWrap: "wrap" }}>
        <span className={"badge " + (verified ? "status-open" : "status-closed")}>
          {verified ? "Đã xác minh" : "Chưa xác minh"}
        </span>
        {verified && student.schoolEmailVerifiedAt && (
          <small className="cell-sub">lúc {time(student.schoolEmailVerifiedAt)}</small>
        )}
        <Button
          type="button"
          variant="outline"
          className="sm"
          disabled={busy || (!verified && !hasEmail)}
          onClick={() => void toggle()}
        >
          {busy ? "Đang xử lý…" : verified ? "Bỏ xác minh" : "Xác minh email trường"}
        </Button>
      </div>
      {error && <p className="error" role="alert" style={{ marginTop: 6 }}>{error}</p>}
    </div>
  );
}

export function StudentDetail({ session, studentId }: { session: Session; studentId: string }) {
  const params = useSearchParams();
  const listQuery = studentListQuery(
    params.get("search") ?? "",
    Number(params.get("page")),
    params.get("faculty") ?? "",
    params.get("className") ?? "",
  );
  const [activeTab, setActiveTab] = useState(0);
  const [page, setPage] = useState(1);
  const [status, setStatus] = useState("");
  const student = useData<Student>(`admin/students/${studentId}`, session);
  const progress = useData<LaborProgress>(`admin/students/${studentId}/completion`, session);
  const showingHistory = activeTab >= 1 && activeTab <= 3;
  const historyPath = showingHistory
    ? `admin/students/${studentId}/registrations?page=${page}${activeTab === 1 && status ? `&status=${status}` : ""}${activeTab === 3 ? "&reviewedOnly=true" : ""}`
    : null;
  const history = useData<AdminStudentHistory>(historyPath, session);

  function activateTab(index: number) {
    if (index !== 1 && status) setStatus("");
    setPage(1);
    setActiveTab(index);
  }

  function handleTabKeyDown(event: KeyboardEvent<HTMLButtonElement>, index: number) {
    let next = index;
    if (event.key === "ArrowRight") next = (index + 1) % tabs.length;
    else if (event.key === "ArrowLeft") next = (index + tabs.length - 1) % tabs.length;
    else if (event.key === "Home") next = 0;
    else if (event.key === "End") next = tabs.length - 1;
    else return;
    event.preventDefault();
    activateTab(next);
    event.currentTarget.closest('[role="tablist"]')
      ?.querySelectorAll<HTMLButtonElement>('[role="tab"]')[next]?.focus();
  }

  return (
    <div className="student-detail">
      <BackLink href={"/admin/students" + listQuery}>Về danh sách sinh viên</BackLink>
      <section className="card student-summary" aria-label="Tóm tắt sinh viên">
        <div className="profile">
          <span className="avatar large" aria-hidden="true">
            {student.data?.fullName.slice(0, 1).toUpperCase() ?? "?"}
          </span>
          <div>
            <h1>{student.data ? studentName(student.data.fullName) : "Chi tiết sinh viên"}</h1>
            {student.data && <span className="code-chip">{student.data.studentCode}</span>}
            {student.data?.lockedAt && <span className="badge status-closed">Đã khóa</span>}
          </div>
        </div>
        <LoadingError error={student.error} loading={!student.data} />
        {student.data && (
          <p className="cell-sub">
            {student.data.className} · {facultyName(student.data.faculty)}
            {" · Giới tính: "}
            {student.data.gender ? studentGenders[student.data.gender] : "Chưa cập nhật"}
          </p>
        )}
        <LoadingError error={progress.error} loading={!progress.data} />
        {progress.data && (
          <div className="student-detail-progress">
            <strong>{`${formatSessions(progress.data.totalRecognizedSessions)} buổi đã công nhận`}</strong>
            <span>
              {progress.data.requiredSessions == null
                ? "Chưa cấu hình mức yêu cầu"
                : `${formatSessions(progress.data.totalRecognizedSessions)}/${progress.data.requiredSessions} buổi yêu cầu`}
            </span>
            <span className={"badge completion-" + progress.data.status.toLowerCase()}>
              {completionStatuses[progress.data.status]}
            </span>
          </div>
        )}
      </section>

      <div className="badge-group student-detail-tabs" role="tablist" aria-label="Thông tin sinh viên">
        {tabs.map((label, index) => (
          <Button
            key={label}
            id={`student-detail-tab-${index}`}
            role="tab"
            aria-selected={activeTab === index}
            aria-controls="student-detail-panel"
            tabIndex={activeTab === index ? 0 : -1}
            variant={activeTab === index ? "default" : "outline"}
            className="sm"
            onClick={() => activateTab(index)}
            onKeyDown={(event) => handleTabKeyDown(event, index)}
          >
            {label}
          </Button>
        ))}
      </div>

      <section
        id="student-detail-panel"
        className="student-detail-panel"
        role="tabpanel"
        aria-labelledby={`student-detail-tab-${activeTab}`}
        tabIndex={0}
      >
        {activeTab === 0 && (
          student.data ? (
            <>
            <section className="card profile-card">
              <div className="panel-head">
                <h2>Thông tin cá nhân</h2>
                <div className="row">
                  {!student.data.lockedAt && <RepresentativeToggle session={session} studentId={studentId}
                    active={!!student.data.isClassRepresentative} className={student.data.className} onDone={student.reload} />}
                  <Link className="btn sm" href={`/admin/students/${studentId}/edit`}>Sửa</Link>
                </div>
              </div>
              <dl className="profile-details">
                <div><dt>Mã sinh viên</dt><dd>{student.data.studentCode}</dd></div>
                <div><dt>Họ tên</dt><dd>{studentName(student.data.fullName)}</dd></div>
                <div><dt>Lớp</dt><dd>{student.data.className}</dd></div>
                <div><dt>Khoa</dt><dd>{facultyName(student.data.faculty)}</dd></div>
                <div><dt>Ngành học</dt><dd>{student.data.major || "Chưa cập nhật"}</dd></div>
                <div><dt>Khóa học</dt><dd>{student.data.cohort || "Chưa cập nhật"}</dd></div>
                <div><dt>Số điện thoại</dt><dd>{student.data.phone || "Chưa cập nhật"}</dd></div>
                <div className="profile-email">
                  <dt>Email trường</dt>
                  <dd>
                    <div>{student.data.schoolEmail || "Chưa cập nhật"}</div>
                    <SchoolEmailVerificationToggle session={session} student={student.data} onDone={student.reload} />
                  </dd>
                </div>
              </dl>
            </section>
            <AccountLockPanel session={session} student={student.data} onDone={student.reload} />
            </>
          ) : <LoadingError error={student.error} loading={!student.data} />
        )}
        {showingHistory && (
          <>
            <div className="panel-head">
              <h2>{tabs[activeTab]}</h2>
              {activeTab === 1 && (
                <div className="field student-history-filter">
                  <label htmlFor="student-history-status">Lọc trạng thái đăng ký</label>
                  <select id="student-history-status" value={status} onChange={(event) => { setStatus(event.target.value); setPage(1); }}>
                    <option value="">Tất cả trạng thái</option>
                    <option value="Registered">Đã đăng ký</option>
                    <option value="Completed">Hoàn thành</option>
                    <option value="Absent">Vắng</option>
                    <option value="Cancelled">Đã hủy</option>
                  </select>
                </div>
              )}
            </div>
            <LoadingError error={history.error} loading={!history.data} />
            {history.data && activeTab === 1 &&
              <HistoryTable rows={history.data.items} kind="labor" />}
            {history.data && activeTab === 2 &&
              <HistoryTable rows={history.data.items} kind="attendance" />}
            {history.data && activeTab === 3 && (
              <>
                <section className="card student-review-summary" aria-label="Tổng hợp đánh giá">
                  <strong>{history.data.reviewCount} lượt đánh giá</strong>
                  <span>
                    {history.data.averageRating == null
                      ? "Chưa có điểm trung bình"
                      : `Trung bình ${history.data.averageRating.toFixed(1)}/5 sao`}
                  </span>
                </section>
                {history.data.items.length === 0 ? (
                  <p className="cell-sub">Chưa có dữ liệu.</p>
                ) : (
                  <div className="card scroll record-list">
                    <table aria-label="Đánh giá của cán bộ">
                      <thead><tr><th>Đợt lao động</th><th>Số sao</th><th>Nhận xét</th><th>Thời điểm đánh giá</th></tr></thead>
                      <tbody>
                        {history.data.items.map((item) => (
                          <tr key={item.id}>
                            <td className="record-title">
                              <Link className="cell-title" href={"/admin/activities/" + item.activityId}>{item.title}</Link>
                            </td>
                            <td data-label="Số sao">{item.review!.rating}/5</td>
                            <td data-label="Nhận xét">{item.review!.comment || "Không có nhận xét"}</td>
                            <td data-label="Thời điểm đánh giá">{time(item.review!.reviewedAt)}</td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                )}
              </>
            )}
            {history.data && (page > 1 || history.data.hasMore) && (
              <div className="badge-group">
                <Button variant="outline" className="sm" disabled={page === 1} onClick={() => setPage(page - 1)}>Trang trước</Button>
                <Button variant="outline" className="sm" disabled={!history.data.hasMore} onClick={() => setPage(page + 1)}>Trang sau</Button>
              </div>
            )}
          </>
        )}
        {activeTab === 4 && (
          progress.data
            ? <StudentLaborReductionPanel session={session} studentId={studentId} progress={progress.data} reload={progress.reload} />
            : <LoadingError error={progress.error} loading={!progress.data} />
        )}
        {activeTab === 5 && (
          progress.data
            ? <StudentCertificatePanel session={session} studentId={studentId} progress={progress.data} reload={progress.reload} />
            : <LoadingError error={progress.error} loading={!progress.data} />
        )}
      </section>
    </div>
  );
}
