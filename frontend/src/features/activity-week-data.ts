import { apiRequest, type Activity, type History, type Page, type Session } from "@/lib/api";
import { addDays, vietnamDay } from "./availability-calendar";

export function weekStart(value: string | null) {
  if (!value || !/^20\d\d-\d\d-\d\d$/.test(value) || value > "2099-12-25" ||
    !Number.isFinite(Date.parse(value)) || addDays(value, 0) !== value) return vietnamDay();
  return value;
}

export function localDay(timestamp: string) {
  return new Date(Date.parse(timestamp) + 7 * 3600000).toISOString().slice(0, 10);
}

export const localTime = new Intl.DateTimeFormat("vi-VN", {
  timeZone: "Asia/Ho_Chi_Minh", hour: "2-digit", minute: "2-digit", hourCycle: "h23",
});

export type WeekItem = { activity: Activity; registered: boolean; available: boolean };
export type WeekData = { items: WeekItem[]; planned: number };

async function allPages<T extends { id: string }>(path: string, session: Session, signal: AbortSignal) {
  const rows = new Map<string, T>();
  for (let page = 1; ; page++) {
    const response = await apiRequest(path + "&page=" + page, session, "GET", undefined, signal);
    const result: Page<T> = await response.json();
    if (!Array.isArray(result.items) || (result.pageNumber != null && result.pageNumber !== page))
      throw new Error("Không thể tải đầy đủ lịch tuần. Vui lòng thử lại.");
    for (const row of result.items) rows.set(row.id, row);
    if (!result.hasMore) return [...rows.values()];
  }
}

export async function loadWeek(session: Session, filters: string, start: string, signal: AbortSignal): Promise<WeekData> {
  const range = new URLSearchParams({ from: start, to: addDays(start, 6) });
  const [activities, registrations] = await Promise.all([
    allPages<Activity>(`activities?${range}&${filters}`, session, signal),
    allPages<History>(`students/me/registrations?${range}&status=Registered`, session, signal),
  ]);
  const mine = new Set(registrations.map(x => x.activityId));
  // The list only describes the activity. Only the detail endpoint checks the student's
  // class, schedule, removals and priority. Bound simultaneous reads and abort stale weeks.
  const items: WeekItem[] = [];
  const candidates = activities.filter(a => a.status === "Open" && !a.registrationBlockCode && !mine.has(a.id));
  const details = new Map<string, Activity>();
  for (let i = 0; i < candidates.length; i += 4) {
    await Promise.all(candidates.slice(i, i + 4).map(async a => {
      const response = await apiRequest("activities/" + a.id, session, "GET", undefined, signal);
      const detail: Activity = await response.json();
      if (detail.id !== a.id) throw new Error("Không thể xác minh thông tin đợt lao động.");
      details.set(a.id, detail);
    }));
  }
  for (const row of activities) {
    const activity = details.get(row.id) ?? row;
    const registered = mine.has(row.id) || activity.registrationBlockCode === "ALREADY_REGISTERED";
    const available = details.has(row.id) && activity.status === "Open" && !registered &&
      !activity.registrationBlockCode && activity.remainingSlots > 0;
    items.push({ activity, registered, available });
  }
  items.sort((a, b) => Date.parse(a.activity.startAt) - Date.parse(b.activity.startAt));
  return { items, planned: registrations.reduce((sum, r) => sum + (r.creditSessions ?? 0), 0) };
}
