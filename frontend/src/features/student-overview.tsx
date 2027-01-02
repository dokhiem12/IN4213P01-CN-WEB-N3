"use client";

import Link from "next/link";
import { useState } from "react";
import {
  ArrowRight, Briefcase, CalendarCheck, CalendarClock, CalendarDays, ChevronRight,
  CircleCheck, ClipboardList, Leaf, NotebookText, ScanLine, Sparkles, Sprout, type LucideIcon,
} from "lucide-react";
import { ActivityCover } from "@/components/activity-cover";
import { GardenTree, type GardenPlant } from "@/components/garden";
import { Button } from "@/components/ui/button";
import { StudentCompletionCard } from "@/features/completion";
import { NoticesCard } from "@/features/notices";
import { ActivityBadge } from "@/features/portal-shared";
import { StudentQrScannerModal } from "@/features/qr-attendance";
import { activityLocation, activityTitle } from "@/lib/display-labels";
import { useData } from "@/lib/use-data";
import {
  activityTime,
  dateParts,
  formatSessions,
  laborCreditLabel,
  time,
  type Activity,
  type History,
  type LaborProgress,
  type Page,
  type Session,
  type StudentDashboard,
} from "@/lib/api";

type JournalEntry = { key: string; title: string; note: string; href?: string } & (
  | { activity: History }
  | { tone: GardenPlant; plants: GardenPlant[] }
);

const maxLabelledGroups = 6;
const plants = (count: number, plant: GardenPlant): GardenPlant[] => Array.from({ length: Math.max(0, count) }, () => plant);
const gardenDate = (value: string, includeYear = false) =>
  new Intl.DateTimeFormat("vi-VN", {
    day: "2-digit", month: "2-digit", year: includeYear ? "numeric" : undefined, timeZone: "Asia/Ho_Chi_Minh",
  }).format(new Date(value)).replaceAll("-", "/");

/** Show recent credited activities. The dashboard remains the source of the overall total. */
function recognizedGroups(total: number, results: History[] | undefined): JournalEntry[] {
  if (total <= 0) return [];
  const counted = (results ?? []).filter((x) => (x.recognizedSessions ?? 0) > 0)
    .sort((a, b) => Date.parse(a.startAt) - Date.parse(b.startAt))
    .slice(-maxLabelledGroups);
  if (counted.length) return counted.map((x) => ({
    key: x.id, title: activityTitle(x.title), note: gardenDate(x.startAt),
    href: "/student/activities/" + x.activityId, activity: x,
  }));
  return [{ key: "recognized", title: "Đã công nhận", note: formatSessions(total) + " buổi", tone: "grown",
    plants: [...plants(Math.floor(total), "grown"), ...plants(total % 1 ? 1 : 0, "young")] }];
}

function gardenGroups(data: StudentDashboard, required: number | null, results: History[] | undefined) {
  const total = data.totalRecognizedSessions;
  const groups = recognizedGroups(total, results);
  const free = required === null ? null : Math.max(0, required - Math.ceil(total));
  const planned = data.upcoming.reduce((sum, x) => sum + (x.creditSessions ?? 0), 0);
  const plannedPlants = free === null ? planned : Math.min(planned, free);
  if (plannedPlants > 0) groups.push({ key: "planned", title: "Sắp tham gia",
    note: `Dự kiến ${planned} buổi`, tone: "planned", plants: plants(plannedPlants, "planned") });
  if (free !== null && free > plannedPlants) groups.push({ key: "empty", title: "Xem các đợt đang mở",
    href: "/student/activities?status=Available", note: "Đăng ký thêm buổi lao động", tone: "empty", plants: plants(free - plannedPlants, "empty") });
  return groups;
}

function headline(total: number) {
  if (total <= 0) return "Chưa có buổi lao động được công nhận";
  return <>Bạn đã tích lũy <span>{`${formatSessions(total)} buổi`}</span> lao động</>;
}

function subline(progress: LaborProgress | null) {
  switch (progress?.status) {
    case "InProgress":
      return progress.remainingSessions != null
        ? `Bạn cần thêm ${formatSessions(progress.remainingSessions)} buổi để đủ điều kiện cấp giấy xác nhận.`
        : "Theo dõi số buổi được công nhận trong mục Tiến độ lao động.";
    case "AwaitingCertificate":
      return "Bạn đã đủ số buổi theo yêu cầu và đang chờ cấp giấy xác nhận.";
    case "ReadyForPickup":
      return progress.certificate?.pickupFrom
        ? `Bạn có thể nhận giấy xác nhận từ ngày ${gardenDate(progress.certificate.pickupFrom, true)}.`
        : "Giấy xác nhận của bạn đã được cấp.";
    case "Collected":
      return "Bạn đã nhận giấy xác nhận. Vui lòng nộp giấy về khoa.";
    default:
      return "Số buổi được tính sau khi cán bộ công nhận kết quả lao động.";
  }
}

export function StudentOverview({ session }: { session: Session }) {
  const [scannerOpen, setScannerOpen] = useState(false);
  const dashboard = useData<StudentDashboard>("students/me/dashboard", session);
  const completion = useData<LaborProgress>("students/me/completion", session);
  const results = useData<Page<History>>("students/me/registrations?status=Completed&page=1", session);
  const data = dashboard.data;
  return (
    <>
      <section className="garden card" aria-label="Tổng quan lao động">
        <div className="garden-top">
          <div className="garden-intro">
            <h1><Sprout size={18} aria-hidden="true" /> Tổng quan</h1>
            {data && <h2>{headline(data.totalRecognizedSessions)}</h2>}
            {data && <p>{subline(completion.data)}</p>}
            <div className="row">
              <Link className="btn primary" href="/student/activities">
                <Briefcase size={16} aria-hidden="true" /> Tìm đợt lao động
              </Link>
              <Button variant="outline" onClick={() => setScannerOpen(true)}>
                <ScanLine size={16} aria-hidden="true" /> Quét QR điểm danh
              </Button>
              <Link className="btn" href="/student/chat">
                <Sparkles size={16} aria-hidden="true" /> Hỏi Trợ lý AI
              </Link>
            </div>
          </div>
        </div>
        {data && <GardenStats data={data} />}
      </section>
      {scannerOpen && (
        <StudentQrScannerModal
          session={session}
          onClose={() => setScannerOpen(false)}
          onSuccess={dashboard.reload}
        />
      )}
      {dashboard.error
        ? <p role="alert" className="error">{dashboard.error}</p>
        : !data && <p role="status">Đang tải dữ liệu…</p>}
      {data && (
        <>
          {!!data.cancelledActivities?.length && (
            <section className="card activity-cancellation-notices" aria-labelledby="activity-cancellation-notice-title">
              <h2 id="activity-cancellation-notice-title">Thông báo hủy đợt</h2>
              <ul className="roster-outcomes">
                {data.cancelledActivities.map((item) => (
                  <li key={item.id}>
                    <Link href={"/student/activities/" + item.activityId}>{activityTitle(item.title)}</Link>
                    <span>{item.activityCancellationReason}</span>
                  </li>
                ))}
              </ul>
            </section>
          )}
          <div className="dash-grid garden-dashboard">
            <div className="dash-main">
              <Garden data={data} required={completion.data?.requiredSessions ?? null} results={results.data?.items} />
              <OpenActivities session={session} />
            </div>
            <div className="dash-side">
              <StudentCompletionCard data={completion.data} error={completion.error} />
              <NoticesCard session={session} />
              <UpcomingCard data={data} />
              <Link className="dash-banner" href="/student/recommendations">
                <span className="dash-banner-icon"><Sparkles size={21} aria-hidden="true" /></span>
                <span>
                  <strong>Gợi ý đợt phù hợp</strong>
                  <span className="dash-banner-description">Tìm hoạt động theo thời gian rảnh của bạn.</span>
                </span>
                <ArrowRight className="dash-banner-arrow" size={20} aria-hidden="true" />
              </Link>
            </div>
          </div>
        </>
      )}
    </>
  );
}

function GardenStats({ data }: { data: StudentDashboard }) {
  const stats: [string, number, LucideIcon, string][] = [
    ["Buổi đã công nhận", data.totalRecognizedSessions, Leaf, "Credited"],
    ["Đợt đã đăng ký", data.registrationCount, ClipboardList, "Participations"],
    ["Đã hoàn thành", data.completedCount, CircleCheck, "Completed"],
    ["Sắp tham gia", data.upcomingCount, CalendarClock, "Upcoming"],
  ];
  return (
    <div className="garden-stats">
      {stats.map(([label, value, Icon, view], index) => (
        <Link href={"/student/registrations?view=" + view} className={`stat stat-tone-${index + 1}`} key={label}>
          <span className="stat-icon"><Icon aria-hidden="true" /></span>
          <div><strong>{formatSessions(value)}</strong>{" "}<small>{label}</small></div>
        </Link>
      ))}
    </div>
  );
}

function Garden({ data, required, results }: { data: StudentDashboard; required: number | null; results?: History[] }) {
  const groups = gardenGroups(data, required, results);
  if (!groups.length) return null;
  return (
    <section className="card garden-journal" aria-labelledby="garden-journal-heading">
      <div className="garden-heading">
        <h2 id="garden-journal-heading"><NotebookText aria-hidden="true" /> Nhật ký lao động</h2>
        <Link className="panel-link" href="/student/registrations">Xem lịch sử <ChevronRight size={14} aria-hidden="true" /></Link>
      </div>
      <ul className="garden-plot">
        {groups.map((group, index) => (
          <li className="garden-group" key={group.key}>
            {"activity" in group ? (
              <ActivityCover title={group.title} location={group.activity.location} />
            ) : (
              <div className={`garden-trees garden-group-${group.tone}${group.plants.length > 4 ? " garden-dense" : ""}`} aria-hidden="true">
                {group.plants.map((plant, offset) => (
                  <GardenTree key={offset} plant={plant} index={index + offset} />
                ))}
              </div>
            )}
            <div className="garden-label">
              <strong>{group.href ? <Link href={group.href}>{group.title}</Link> : group.title}</strong>
              <span className="garden-note">{group.note}</span>
              {"activity" in group && (
                <span className="garden-credit">{laborCreditLabel(group.activity.recognizedSessions)}</span>
              )}
            </div>
            {group.href && <ChevronRight size={16} aria-hidden="true" />}
          </li>
        ))}
      </ul>
    </section>
  );
}

function UpcomingCard({ data }: { data: StudentDashboard }) {
  const shown = data.upcoming.slice(0, 2);
  const more = data.upcomingCount - shown.length;
  return (
    <section className="card garden-upcoming" aria-labelledby="upcoming-heading">
      <div className="garden-heading">
        <h2 id="upcoming-heading"><CalendarDays aria-hidden="true" /> Lịch sắp tới</h2>
        <Link className="panel-link" href="/student/registrations?view=Upcoming">
          Lao động của tôi <ChevronRight size={14} aria-hidden="true" />
        </Link>
      </div>
      {shown.length ? (
        <ul className="upcoming-list">
          {shown.map((x) => {
            const date = dateParts(x.startAt);
            return (
              <li className="upcoming-item" key={x.id}>
                <div className="date-tile" aria-hidden="true"><span>{date.month}</span><strong>{date.day}</strong></div>
                <div className="upcoming-info">
                  <Link className="cell-title" href={"/student/activities/" + x.activityId}>{activityTitle(x.title)}</Link>
                  <div className="garden-upcoming-meta">
                    {activityTime(x.startAt, x.endAt)}, {activityLocation(x.location)}
                    {x.canCancel && x.cancellationDeadline && <><br />Tự hủy được đến {time(x.cancellationDeadline)}</>}
                  </div>
                </div>
              </li>
            );
          })}
        </ul>
      ) : (
        <div className="garden-no-schedule">
          <CalendarCheck size={26} aria-hidden="true" />
          <div><strong>Bạn chưa có lịch sắp tới</strong><p>Chọn một đợt đang mở để tham gia.</p></div>
        </div>
      )}
      {more > 0 && <p>{`Và ${more} đợt khác.`}</p>}
    </section>
  );
}

function OpenActivities({ session }: { session: Session }) {
  const { data, error } = useData<Page<Activity>>("activities?phase=Open&availableOnly=true", session);
  // The server filters open slots before pagination. Personal schedule checks still run on the detail page.
  const open = Array.isArray(data?.items)
    ? data.items.filter((x) => x.remainingSlots > 0 && !x.registrationBlockCode).slice(0, 4) : null;
  return (
    <section className="card open-activities" aria-labelledby="open-activities-heading">
      <div className="garden-heading">
        <h2 id="open-activities-heading"><Briefcase aria-hidden="true" /> Đợt đang mở, còn chỗ</h2>
        <Link className="panel-link" href="/student/activities?status=Available">Xem tất cả <ChevronRight size={14} aria-hidden="true" /></Link>
      </div>
      {error ? <p className="error" role="alert">{error}</p>
        : !open ? <p role="status">Đang tải danh sách đợt…</p>
        : open.length === 0 ? <p>{data?.hasMore
          ? "Các đợt gần nhất đã hết chỗ. Bấm Xem tất cả để tìm thêm."
          : "Hiện chưa có đợt nào còn chỗ. Bạn quay lại sau nhé."}</p> : (
          <ul>
            {open.map((x) => {
              const date = dateParts(x.startAt);
              const taken = x.capacity - x.remainingSlots;
              const limit = [x.eligibleClassName && "lớp " + x.eligibleClassName, x.eligibleFaculty && "khoa " + x.eligibleFaculty]
                .filter(Boolean).join(", ");
              return (
                <li key={x.id}>
                  <div className="date-tile" aria-hidden="true"><span>{date.month}</span><strong>{date.day}</strong></div>
                  <div className="open-activity-info">
                    <div className="recent-title-row">
                      <h3><Link href={"/student/activities/" + x.id}>{activityTitle(x.title)}</Link></h3>
                      <ActivityBadge activity={x} availability />
                    </div>
                    <p>{`${activityTime(x.startAt, x.endAt)}, ${activityLocation(x.location)}`}</p>
                    {limit && <p>{`Chỉ nhận ${limit}`}</p>}
                  </div>
                  <strong className="open-activity-credit">{laborCreditLabel(x.creditSessions)}</strong>
                  <div className={"open-activity-seats" + (taken / x.capacity >= 0.8 ? " nearly-full" : "")}>
                    <span><strong>{`Còn ${x.remainingSlots} chỗ`}</strong>{` ${taken}/${x.capacity}`}</span>
                    <div className="meter" aria-hidden="true"><span style={{ width: (taken / x.capacity) * 100 + "%" }} /></div>
                  </div>
                </li>
              );
            })}
          </ul>
        )}
    </section>
  );
}
