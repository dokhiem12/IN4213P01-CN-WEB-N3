"use client";

import { studentName, facultyName } from "@/lib/display-labels";
import Link from "next/link";
import { ChevronRight, Clock, UserRound } from "lucide-react";
import { ChangePasswordCard } from "@/features/change-password";
import { PageHeading } from "@/components/ui/page-heading";
import { useData } from "@/lib/use-data";
import { laborCreditLabel, studentGenders, type Session, type Student } from "@/lib/api";
import { Feedback } from "@/features/portal-shared";

export function Profile({ session }: { session: Session }) {
  const { data, error } = useData<Student>("students/me", session);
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
                  <div><dt>Email trường</dt><dd>{data.schoolEmail || "Chưa cập nhật"}</dd></div>
                  <div><dt>Số điện thoại</dt><dd>{data.phone || "Chưa cập nhật"}</dd></div>
                  <div>
                    <dt>Giới tính</dt>
                    <dd>{data.gender ? studentGenders[data.gender] : "Chưa cập nhật (liên hệ Admin nếu cần bổ sung)"}</dd>
                  </div>
              </dl>
            </section>
            <section className="card profile-hours">
              <Clock size={23} aria-hidden="true" />
              <h2>Kết quả lao động</h2>
              <strong className="hours">
                {laborCreditLabel(data.totalRecognizedSessions)} đã công nhận
              </strong>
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
