"use client";

import { activityTitle, activityLocation } from "@/lib/display-labels";
import Link from "next/link";
import {
  ArrowRight,
  Briefcase,
  CalendarDays,
  CheckCircle2,
  ChevronRight,
  ClipboardList,
  FileText,
  MapPin,
  Plus,
  UserPlus,
  Users,
  GraduationCap,
  Activity as UsageIcon,
  type LucideIcon,
} from "lucide-react";
import { DashboardArt } from "@/components/dashboard-art";
import { ProgressRing, progressPercent } from "@/components/progress-ring";
import { useData } from "@/lib/use-data";
import { formatSessions, laborCreditLabel, activityTime, type Session, type AdminDashboard } from "@/lib/api";
import { ActivityBadge, Feedback, stage } from "@/features/portal-shared";

export function AdminOverview({ session }: { session: Session }) {
  const { data, error } = useData<AdminDashboard>("admin/dashboard", session);
  const completionRate = data ? progressPercent(data.completedCount, data.registrationCount) : 0;
  const metrics: [string, number | undefined, LucideIcon, string, string][] = [
    ["Sinh viên", data?.studentCount, Users, "Hồ sơ đang quản lý", "/admin/students"],
    ["Đợt lao động", data?.activityCount, Briefcase, "Tổng số đợt đã tạo", "/admin/activities"],
    ["Lượt đăng ký", data?.registrationCount, FileText, "Tổng lượt tham gia", "/admin/registrations"],
    [
      "Lượt hoàn thành",
      data?.completedCount,
      CheckCircle2,
      data?.registrationCount
        ? `Đạt ${completionRate}% lượt đăng ký`
        : "Chưa có lượt đăng ký",
      "/admin/registrations?completedOnly=true",
    ],
  ];
  const recentStages = data?.recentActivities.map(stage) ?? [];
  const systemStatuses = data?.phaseCounts
    ? [
      { label: "Đang mở", count: data.phaseCounts.open },
      { label: "Chốt danh sách", count: data.phaseCounts.rosterLocked },
      { label: "Đang diễn ra", count: data.phaseCounts.inProgress },
      { label: "Chờ xử lý kết quả", count: data.phaseCounts.awaitingResults },
      { label: "Hoàn thành", count: data.phaseCounts.completed },
      { label: "Bản nháp", count: data.phaseCounts.draft },
      { label: "Đã hủy", count: data.phaseCounts.cancelled },
    ].filter((item) => item.count > 0)
    : null;
  const statusBreakdown = systemStatuses ?? Array.from(new Set(recentStages.map(item => item.title)), label => ({
    label,
    count: recentStages.filter(item => item.title === label).length,
  }));
  return (
    <>
      <div className="dashboard-cover dashboard-heading-admin">
        <DashboardArt />
        <h1>Tổng quan</h1>
        <p>Quản lý các đợt lao động và theo dõi kết quả.</p>
        <div className="row">
          <Link className="btn primary" href="/admin/activities/new">
            <Plus size={17} aria-hidden="true" /> Tạo đợt
          </Link>
          <Link className="btn" href="/admin/students/new">
            <UserPlus size={16} aria-hidden="true" /> Thêm sinh viên
          </Link>
        </div>
      </div>
      <Feedback error={error} loading={!data} />
      {!!data?.awaitingResultsCount && (
        <div className="dashboard-task" role="status">
          <ClipboardList aria-hidden="true" />
          <p>
            <strong>{data.awaitingResultsCount} đợt đã kết thúc đang chờ xử lý kết quả.</strong>{" "}
            Hoàn tất điểm danh và công nhận để chốt đợt.{" "}
          </p>
          <Link href="/admin/activities?phase=AwaitingResults">Xem danh sách đợt <ArrowRight size={16} /></Link>
        </div>
      )}
      {!!data?.awaitingCertificateCount && (
        <div className="dashboard-task" role="status">
          <GraduationCap aria-hidden="true" />
          <p>
            <strong>{data.awaitingCertificateCount} sinh viên đã đủ buổi, đang chờ cấp giấy xác nhận.</strong>{" "}
          </p>
          <Link href="/admin/certificates">Xem danh sách giấy xác nhận <ArrowRight size={16} /></Link>
        </div>
      )}
      {data && (
        <>
          <div className="stats dashboard-metrics">
            {metrics.map(([label, value, Icon, note, href], idx) => (
              <Link href={href} className={"card stat stat-tone-" + (idx + 1)} key={label}>
                <div className="stat-head">
                  <small>{label}</small>
                  <span className="stat-icon" aria-hidden="true">
                    <Icon size={16} strokeWidth={1.75} />
                  </span>
                </div>
                <strong>{value === undefined ? "" : formatSessions(value)}</strong>
                <small className="stat-sub">{note}</small>
              </Link>
            ))}
          </div>
          <div className="dash-grid">
            <div className="dash-main">
              <section className="card">
                <div className="panel-head">
                  <div>
                    <h2>Đợt được tạo gần đây</h2>
                    <small className="stat-sub">Hiển thị tối đa 6 đợt mới nhất</small>
                  </div>
                  <Link className="panel-link" href="/admin/activities">
                    Xem tất cả
                    <ChevronRight size={14} strokeWidth={2} aria-hidden="true" />
                  </Link>
                </div>
                {data?.recentActivities.length ? (
                  <ul className="recent-list">
                    {data.recentActivities.map((x) => {
                      const pct = Math.min(
                        100,
                        Math.max(
                          0,
                          ((x.capacity - x.remainingSlots) /
                            Math.max(1, x.capacity)) *
                          100,
                        ),
                      );
                      return (
                        <li className="recent-item" key={x.id}>
                          <div className="recent-info">
                            <div className="recent-title-row">
                              <Link href={"/admin/activities/" + x.id}>
                                {activityTitle(x.title)}
                              </Link>
                              <ActivityBadge activity={x} />
                              <span className="hours-chip">
                                {laborCreditLabel(x.creditSessions)}
                              </span>
                            </div>
                            <div className="recent-meta">
                              <span>
                                <CalendarDays
                                  size={13}
                                  strokeWidth={1.75}
                                  aria-hidden="true"
                                />
                                {activityTime(x.startAt, x.endAt)}
                              </span>
                              <span>
                                <MapPin
                                  size={13}
                                  strokeWidth={1.75}
                                  aria-hidden="true"
                                />
                                {activityLocation(x.location)}
                              </span>
                            </div>
                          </div>
                          <div className="recent-slots">
                            <small>
                              {x.capacity - x.remainingSlots}/{x.capacity} chỗ
                            </small>
                            <div className="meter" aria-hidden="true">
                              <span style={{ width: pct + "%" }} />
                            </div>
                          </div>
                          <div className="row">
                            <Link
                              className="btn sm"
                              href={
                                "/admin/activities/" + x.id + (x.status === "Draft" || x.status === "Cancelled" ? "" : "/registrations")
                              }
                            >
                              {x.status === "Draft" || x.status === "Cancelled" ? "Xem đợt" : x.status === "Completed" ? "Xem kết quả" : "Điểm danh"}
                            </Link>
                          </div>
                        </li>
                      );
                    })}
                  </ul>
                ) : (
                  <p>Chưa có đợt lao động nào được tạo.</p>
                )}
              </section>
            </div>
            <div className="dash-side">
              <section className="card">
                <div className="panel-head">
                  <h2>Tỷ lệ hoàn thành</h2>
                </div>
                <ProgressRing value={data.completedCount} total={data.registrationCount}>
                  <strong>{`${data.completedCount} / ${data.registrationCount}`}</strong>
                  <small>lượt đăng ký đã hoàn thành</small>
                </ProgressRing>
                {statusBreakdown.length > 0 && (
                  <p className="stat-sub">
                    {systemStatuses ? "Giai đoạn đợt lao động (toàn hệ thống)" : "Giai đoạn của 6 đợt gần đây"}
                  </p>
                )}
                <div className="status-breakdown">
                  {statusBreakdown.map((item) => (
                    <div className="breakdown-item" key={item.label}>
                      <span>{item.label}</span>
                      <strong>{item.count}</strong>
                    </div>
                  ))}
                </div>
              </section>
              <section className="card">
                <div className="panel-head">
                  <h2>Thao tác nhanh</h2>
                </div>
                <ul className="quick-links">
                  <li>
                    <Link href="/admin/activities/new">
                      <Plus size={16} strokeWidth={1.75} aria-hidden="true" />
                      <span>Tạo đợt lao động mới</span>
                      <ChevronRight
                        size={15}
                        className="quick-arrow"
                        aria-hidden="true"
                      />
                    </Link>
                  </li>
                  <li>
                    <Link href="/admin/students/new">
                      <UserPlus
                        size={16}
                        strokeWidth={1.75}
                        aria-hidden="true"
                      />
                      <span>Thêm sinh viên mới</span>
                      <ChevronRight
                        size={15}
                        className="quick-arrow"
                        aria-hidden="true"
                      />
                    </Link>
                  </li>
                  <li>
                    <Link href="/admin/activities">
                      <Briefcase
                        size={16}
                        strokeWidth={1.75}
                        aria-hidden="true"
                      />
                      <span>Quản lý đợt &amp; điểm danh</span>
                      <ChevronRight
                        size={15}
                        className="quick-arrow"
                        aria-hidden="true"
                      />
                    </Link>
                  </li>
                  <li>
                    <Link href="/admin/ai-usage">
                      <UsageIcon
                        size={16}
                        strokeWidth={1.75}
                        aria-hidden="true"
                      />
                      <span>Xem thống kê sử dụng AI</span>
                      <ChevronRight
                        size={15}
                        className="quick-arrow"
                        aria-hidden="true"
                      />
                    </Link>
                  </li>
                </ul>
              </section>
            </div>
          </div>
        </>
      )}
    </>
  );
}
