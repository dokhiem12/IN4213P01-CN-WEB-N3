"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { ClipboardList } from "lucide-react";
import { BackLink } from "@/components/ui/back-link";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeading } from "@/components/ui/page-heading";
import { Feedback, Pagination } from "@/features/portal-shared";
import { labels, time, type Page, type Session } from "@/lib/api";
import { studentName, activityTitle } from "@/lib/display-labels";
import { useData } from "@/lib/use-data";

type DashboardRegistration = {
  id: string;
  studentId: string;
  studentCode: string;
  fullName: string;
  activityId: string;
  title: string;
  registeredAt: string;
  status: string;
  zeroCredit: boolean;
};

export function DashboardRegistrations({ session }: { session: Session }) {
  const params = useSearchParams();
  const completed = params.get("completedOnly") === "true";
  const page = Number(params.get("page")) || 1;
  const title = completed ? "Lượt hoàn thành" : "Lượt đăng ký";
  const query = "?completedOnly=" + completed + "&page=";
  const { data, error } = useData<Page<DashboardRegistration>>("admin/dashboard/registrations" + query + page, session);
  return (
    <>
      <BackLink href="/admin/dashboard">Tổng quan</BackLink>
      <PageHeading title={title} icon={ClipboardList}
        description={completed ? "Các lượt đã hoàn thành, có tính kết quả điều chỉnh." : "Tất cả lượt tham gia, trừ lượt đã hủy."}
        actions={<Link className="btn" href={completed ? "/admin/registrations" : "/admin/registrations?completedOnly=true"}>
          {completed ? "Xem tất cả lượt đăng ký" : "Chỉ xem lượt hoàn thành"}
        </Link>} />
      <Feedback error={error} loading={!data} />
      {data && !data.items.length && <EmptyState icon={ClipboardList}>Chưa có lượt phù hợp.</EmptyState>}
      {data && data.items.length > 0 && (
        <div className="card scroll record-list">
          <table aria-label={title}>
            <thead><tr><th>Sinh viên</th><th>Đợt lao động</th><th>Đăng ký lúc</th><th>Trạng thái</th></tr></thead>
            <tbody>
              {data.items.map(item => (
                <tr key={item.id}>
                  <td className="record-title">
                    <Link className="cell-title" href={"/admin/students/" + item.studentId}>
                      {studentName(item.fullName)} · {item.studentCode}
                    </Link>
                  </td>
                  <td data-label="Đợt lao động">
                    <Link className="cell-title" href={"/admin/activities/" + item.activityId + "/registrations"}>
                      {activityTitle(item.title)}
                    </Link>
                  </td>
                  <td data-label="Đăng ký lúc">{time(item.registeredAt)}</td>
                  <td data-label="Trạng thái"><span className={"badge status-" + item.status.toLowerCase()}>{item.zeroCredit ? "Đã xét kết quả" : labels[item.status]}</span></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {data && (page > 1 || data.hasMore) && (
        <Pagination page={page} hasMore={data.hasMore}
          onChange={next => window.history.replaceState(null, "", query + next)} />
      )}
    </>
  );
}
