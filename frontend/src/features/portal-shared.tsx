"use client";

import { Button } from "@/components/ui/button";
import { activityPhases, labels, type Activity } from "@/lib/api";

export function Feedback({ error, loading }: { error: string; loading: boolean }) {
  return error ? (
    <p role="alert" className="error">
      {error}
    </p>
  ) : loading ? (
    <p role="status">Đang tải dữ liệu…</p>
  ) : null;
}
export function Pagination({
  page,
  hasMore,
  onChange,
}: {
  page: number;
  hasMore: boolean;
  onChange: (page: number) => void;
}) {
  return (
    <div className="pagination">
      <Button
        variant="outline"
        className="sm"
        disabled={page === 1}
        onClick={() => onChange(page - 1)}
      >
        Trang trước
      </Button>
      <span>Trang {page}</span>
      <Button
        variant="outline"
        className="sm"
        disabled={!hasMore}
        onClick={() => onChange(page + 1)}
      >
        Trang sau
      </Button>
    </div>
  );
}
// The server can report an active or ended phase before the organizer closes registration.
export function stage(activity: Activity) {
  const phase = activity.phase;
  if (phase === "InProgress" || phase === "AwaitingResults" || phase === "RosterLocked") {
    return { title: activityPhases[phase], tone: phase === "InProgress" ? "registered" : "closed" };
  }
  return { title: labels[activity.status], tone: activity.status.toLowerCase() };
}

export function ActivityBadge({ activity, availability = false }: { activity: Activity; availability?: boolean }) {
  const { title, tone } = stage(activity);
  const block = availability && activity.status === "Open" && (!activity.phase || activity.phase === "Open")
    ? activity.registrationBlockCode : null;
  const primary = <span className={"badge activity-badge status-" + tone}>{title}</span>;
  if (!block) return primary;
  return (
    <span className="badge-group" style={{ gap: "6px" }}>
      {primary}
      <span className="badge activity-badge status-closed">{labels[block] ?? block}</span>
    </span>
  );
}
