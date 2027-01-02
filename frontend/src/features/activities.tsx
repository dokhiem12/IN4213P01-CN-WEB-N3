"use client";

import { activityTitle, activityLocation } from "@/lib/display-labels";
import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { useState } from "react";
import {
  ArrowRight,
  Briefcase,
  CalendarDays,
  ChevronDown,
  List,
  ListFilter,
  Copy,
  MapPin,
  Plus,
  Search,
  Users,
  Lock,
} from "lucide-react";
import { Button } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeading } from "@/components/ui/page-heading";
import { ActivityWeek } from "@/features/activity-week";
import { weekStart } from "@/features/activity-week-data";
import { useData } from "@/lib/use-data";
import {
  dateParts,
  genderEligibilities,
  laborCreditLabel,
  labels,
  activityTime,
  workIntensities,
  type Session,
  type Page,
  type Activity,
} from "@/lib/api";
import { ActivityBadge, Feedback, Pagination } from "@/features/portal-shared";

function ActivityCard({
  activity,
  href,
  showAvailability,
}: {
  activity: Activity;
  href: string;
  showAvailability: boolean;
}) {
  const date = dateParts(activity.startAt);
  const genderLocked = showAvailability &&
    (activity.registrationBlockCode === "GENDER_PROFILE_MISSING" || activity.registrationBlockCode === "GENDER_NOT_ELIGIBLE");
  const lockReason = activity.registrationBlockCode === "GENDER_PROFILE_MISSING"
    ? "Hồ sơ của bạn chưa có thông tin giới tính. Vui lòng liên hệ Admin để cập nhật hồ sơ."
    : activity.registrationBlockCode === "GENDER_NOT_ELIGIBLE"
      ? (activity.genderEligibility === "MaleOnly"
        ? "Đợt lao động này chỉ dành cho sinh viên nam."
        : "Đợt lao động này chỉ dành cho sinh viên nữ.")
      : null;
  return (
    <article className={"card activity-card" + (genderLocked ? " activity-card-locked" : "")}>
      <div className="activity-head">
        <ActivityBadge activity={activity} availability={showAvailability} />
        <span className="hours-chip">{laborCreditLabel(activity.creditSessions)}</span>
      </div>
      <div className="activity-title">
        <div className="date-tile" aria-hidden="true">
          <span>{date.month}</span>
          <strong>{date.day}</strong>
        </div>
        <h2><Link href={href}>{activityTitle(activity.title)}</Link></h2>
      </div>
      <ul className="meta">
        <li>
          <CalendarDays size={14} strokeWidth={1.75} aria-hidden="true" />
          <span>{activityTime(activity.startAt, activity.endAt)}</span>
        </li>
        <li>
          <MapPin size={14} strokeWidth={1.75} aria-hidden="true" />
          <span>{activityLocation(activity.location)}</span>
        </li>
        {(activity.genderEligibility && activity.genderEligibility !== "All") || activity.workIntensity ? (
          <li>
            <Users size={14} strokeWidth={1.75} aria-hidden="true" />
            <span>
              {genderEligibilities[activity.genderEligibility ?? "All"]}
              {activity.workIntensity ? ` · Mức độ: ${workIntensities[activity.workIntensity]}` : ""}
            </span>
          </li>
        ) : null}
      </ul>
      {lockReason && (
        <p className="activity-lock-note" role="note">
          <Lock size={14} aria-hidden="true" />
          <span>{lockReason}</span>
        </p>
      )}
      <div className="activity-foot">
        <div
          className="meter"
          aria-hidden="true"
          title="Tỷ lệ chỗ đã đăng ký"
        >
          <span
            style={{
              width:
                Math.min(
                  100,
                  Math.max(
                    0,
                    ((activity.capacity - activity.remainingSlots) /
                      Math.max(1, activity.capacity)) *
                    100,
                  ),
                ) + "%",
            }}
          />
        </div>
        <div className="row between">
          <small>
            {activity.remainingSlots} / {activity.capacity} chỗ còn lại
          </small>
        </div>
        <div className="activity-card-actions">
          <Link
            className="btn sm"
            href={href}
          >
            Xem chi tiết
          </Link>
          {!showAvailability && (
            <Link
              className="btn sm"
              href={"/admin/activities/new?clone=" + activity.id}
            >
              <Copy size={14} aria-hidden="true" />
              Nhân bản
            </Link>
          )}
        </div>
      </div>
    </article>
  );
}
export function Activities({ session, admin }: { session: Session; admin: boolean }) {
  const searchParams = useSearchParams();
  const weekly = !admin && searchParams.get("view") === "week";
  const start = weekStart(searchParams.get("from"));
  const query = searchParams.get("search") ?? "";
  const [search, setSearch] = useState(query);
  const options = admin
    ? ["Draft", "Open", "Closed", "AwaitingResults", "Completed", "Cancelled"]
    : ["Available", "Open", "Closed", "Completed", "Cancelled"];
  const selected = admin && searchParams.get("phase") === "AwaitingResults"
    ? "AwaitingResults" : searchParams.get("status");
  const status = selected && options.includes(selected) ? selected : "";
  const requestedPage = Number(searchParams.get("page"));
  const page = Number.isSafeInteger(requestedPage) && requestedPage > 0 ? requestedPage : 1;
  const listPath = admin ? "/admin/activities" : "/student/activities";
  const base = admin ? "admin/activities" : "activities";
  const statusQuery = status === "AwaitingResults"
    ? "&phase=AwaitingResults"
    : !admin && status === "Available" ? "&availableOnly=true"
    : (status ? "&status=" + encodeURIComponent(status) : "");
  const { data, error } = useData<Page<Activity>>(
    weekly ? null : base +
    "?search=" +
    encodeURIComponent(query) +
    "&page=" +
    page +
    statusQuery,
    session,
  );
  function listQuery(showWeek: boolean, from = start, term = query, state = status, number = 1) {
    const params = new URLSearchParams();
    if (showWeek) {
      params.set("view", "week");
      params.set("from", from);
    }
    if (term) params.set("search", term);
    if (state) params.set(state === "AwaitingResults" ? "phase" : "status", state);
    if (number > 1) params.set("page", String(number));
    return params.size ? "?" + params : "";
  }
  const listSearch = listQuery(false, start, query, status, page);
  function changeView(showWeek: boolean, from = start, term = query, state = status, number = 1) {
    window.history.replaceState(null, "", listPath + listQuery(showWeek, from, term, state, number));
  }
  const heading = (
    <PageHeading
      title="Đợt lao động"
      description={admin ? "Quản lý lịch, sức chứa và trạng thái các đợt lao động." : "Tra cứu lịch, địa điểm và số chỗ hiện tại."}
      icon={Briefcase}
      actions={admin ? (
        <span className="create-activity-label">
          <Plus size={22} strokeWidth={2.5} aria-hidden="true" />
          Tạo đợt lao động
          <ArrowRight size={20} aria-hidden="true" />
        </span>
      ) : (
        <div className="activity-view-switch" role="group" aria-label="Cách xem đợt lao động">
          <button type="button" aria-pressed={!weekly} onClick={() => changeView(false)}>
            <List size={16} aria-hidden="true" /> Danh sách
          </button>
          <button type="button" aria-pressed={weekly} onClick={() => changeView(true)}>
            <CalendarDays size={16} aria-hidden="true" /> Lịch tuần
          </button>
        </div>
      )}
    />
  );
  return (
    <>
      {admin ? (
        <Link className="btn create-activity" href="/admin/activities/new" aria-label="Tạo đợt lao động">
          {heading}
        </Link>
      ) : heading}
      <div className="filter-card">
        <form
          className="filter activity-filter"
          onSubmit={(e) => {
            e.preventDefault();
            changeView(weekly, start, search);
          }}
        >
          <div className="input-icon activity-search">
            <Search size={17} aria-hidden="true" />
            <input
              type="search"
              aria-label="Tìm tên đợt"
              placeholder="Tìm tên đợt lao động"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
            />
          </div>
          <div className="activity-status" data-activity-status={status}>
            {status ? <span className="status-dot" aria-hidden="true" /> : <ListFilter size={17} aria-hidden="true" />}
            <select
              aria-label="Trạng thái"
              value={status}
              onChange={(event) => changeView(weekly, start, query, event.target.value)}
            >
              <option value="" data-activity-status="">Mọi trạng thái</option>
              {options.map((value) => (
                <option key={value} value={value} data-activity-status={value}>{value === "Available" ? "Đang mở, còn chỗ" : labels[value]}</option>
              ))}
            </select>
            <ChevronDown size={16} aria-hidden="true" />
          </div>
          <Button>Tìm kiếm</Button>
        </form>
      </div>
      {weekly ? (
        <ActivityWeek session={session} start={start} query={query} status={status}
          onNavigate={day => changeView(true, day)} />
      ) : (
        <>
          <Feedback error={error} loading={!data} />
          <div className="grid">
            {data?.items.map((x) => (
              <ActivityCard
                key={x.id}
                activity={x}
                showAvailability={!admin}
                href={listPath + "/" + x.id + listSearch}
              />
            ))}
          </div>
          {data && !data.items.length && <EmptyState icon={Search}>Chưa có đợt phù hợp.</EmptyState>}
          {data && (page > 1 || data.hasMore) && (
            <Pagination page={page} hasMore={data.hasMore} onChange={(next) => changeView(false, start, query, status, next)} />
          )}
        </>
      )}
    </>
  );
}
