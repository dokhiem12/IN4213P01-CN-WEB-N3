"use client";

import { studentName, facultyName } from "@/lib/display-labels";
import Link from "next/link";
import { ChevronRight, Clock, UserRound } from "lucide-react";
import { ChangePasswordCard } from "@/features/change-password";
import { PageHeading } from "@/components/ui/page-heading";
import { useData } from "@/lib/use-data";
import { completionStatuses, formatSessions, laborCreditLabel, studentGenders, type LaborProgress, type Session, type Student } from "@/lib/api";
import { Feedback } from "@/features/portal-shared";

export function Profile({ session }: { session: Session }) {
  if (session.account.role === "Admin") {
    return (
      <>
        <PageHeading title="Tài khoản cán bộ" icon={UserRound} />
        <section className="card profile">
          <span className="avatar large" aria-hidden="true">{session.account.username.slice(0, 1).toUpperCase()}</span>
          <div><h2>{session.account.username}</h2><span>Quản trị viên</span></div>
        </section>
        <ChangePasswordCard />
      </>
    );
  }
  return <StudentProfile session={session} />;
}

function StudentProfile({ session }: { session: Session }) {
  const { data, error } = useData<Student>("students/me", session);
  const progress = useData<LaborProgress>("students/me/completion", session);
  const required = progress.data?.requiredSessions;
  const total = progress.data?.totalRecognizedSessions ?? data?.totalRecognizedSessions ?? null;
  return (
    <>
      <PageHeading title="Hồ sơ sinh viên" icon={UserRound} />
      <Feedback error={error} loading={!data} />
      {data && (
        <>
          <div className="profile-layout">
            <section className="card profile-card">
              <div className="profile">
                <span className="avatar large" aria-hidden="true">
                  {data.fullName.slice(0, 1).toUpperCase()}
                </span>
                <div>
                  <h2>{studentName(data.fullName)}</h2>
                  <span className="code-chip">{data.studentCode}</span>
                </div>
              </div>
              <dl className="profile-details">
                <div><dt>Lớp</dt><dd>{data.className}</dd></div>
                <div><dt>Khoa</dt><dd>{facultyName(data.faculty)}</dd></div>
                <div><dt>Ngành học</dt><dd>{data.major || "Chưa cập nhật"}</dd></div>
                <div><dt>Khóa học</dt><dd>{data.cohort || "Chưa cập nhật"}</dd></div>
                <div><dt>Giới tính</dt><dd>{data.gender ? studentGenders[data.gender] : "Chưa cập nhật"}</dd></div>
                <div><dt>Số điện thoại</dt><dd>{data.phone || "Chưa cập nhật"}</dd></div>
                <div className="profile-email">
                  <dt>Email trường</dt>
                  <dd>{data.schoolEmail || "Chưa cập nhật"}</dd>
                </div>
              </dl>
              <p className="profile-help">Liên hệ cán bộ phụ trách nếu cần bổ sung hoặc sửa thông tin.</p>
            </section>
            <section className="card profile-hours">
              <h2><Clock size={21} aria-hidden="true" /> Kết quả lao động</h2>
              <div className="credit-summary">
                <strong className="hours">{`${laborCreditLabel(total)} đã công nhận`}</strong>
                {required != null && required > 0 && total != null && (
                  <>
                    <progress aria-label="Tiến độ lao động" max={required} value={Math.min(total, required)} />
                    <span>{`Mức cần đạt${progress.data?.isReduced ? " sau giảm" : ""} · ${formatSessions(required)} buổi`}</span>
                  </>
                )}
                {progress.data && <p>{completionStatuses[progress.data.status]}</p>}
                {progress.error && <p role="alert">Chưa tải được tiến độ. <button type="button" onClick={progress.reload}>Thử lại</button></p>}
              </div>
              <Link href="/student/registrations" className="panel-link">
                Xem lịch sử lao động <ChevronRight size={15} aria-hidden="true" />
              </Link>
            </section>
          </div>
          <ChangePasswordCard />
        </>
      )}
    </>
  );
}
