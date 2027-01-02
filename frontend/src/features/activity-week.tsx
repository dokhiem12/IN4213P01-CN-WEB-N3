"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { useEffect, useRef, useState } from "react";
import { CalendarDays, Check, ChevronLeft, ChevronRight, Clock, MapPin, Sun, Sunrise, X } from "lucide-react";
import { shortDate } from "@/components/ui/date-time-input";
import { activityPhases, activityTime, api, formatSessions, labels, laborCreditLabel, type LaborProgress, type Session } from "@/lib/api";
import { activityLocation, activityTitle } from "@/lib/display-labels";
import { registrationPrompt } from "@/lib/registration";
import { useData } from "@/lib/use-data";
import { addDays, vietnamDay } from "./availability-calendar";
import { loadWeek, localDay, localTime, type WeekData, type WeekItem } from "./activity-week-data";

const weekdays = ["CN", "T2", "T3", "T4", "T5", "T6", "T7"];
const periods = ["Sáng", "Chiều"] as const;
type Slot = { day: string; period: typeof periods[number]; items: WeekItem[] };

function slotsFor(day: string, items: WeekItem[]): Slot[] {
  const slots = periods.map(period => ({ period, day, items: [] as WeekItem[] }));
  const midnight = Date.parse(day + "T00:00:00+07:00");
  for (const item of items) {
    const start = Date.parse(item.activity.startAt);
    const end = Date.parse(item.activity.endAt);
    if (end <= midnight || start >= midnight + 86400000) continue;
    // One card per day. A continuing overnight activity appears in the morning.
    slots[start < midnight + 12 * 3600000 ? 0 : 1].items.push(item);
  }
  return slots;
}

function itemLabel({ activity: a, available, registered }: WeekItem) {
  if (registered) return "Đã đăng ký";
  if (available) return `Còn ${a.remainingSlots} chỗ`;
  if (a.phase && a.phase !== "Open") return activityPhases[a.phase];
  if (a.registrationBlockCode) return labels[a.registrationBlockCode] ?? "Chưa thể đăng ký";
  return a.remainingSlots === 0 ? "Đã hết chỗ" : labels[a.status];
}

function timeRange({ activity }: WeekItem) {
  const { startAt, endAt } = activity;
  if (localDay(startAt) !== localDay(endAt)) return activityTime(startAt, endAt);
  return localTime.format(new Date(startAt)) + "–" + localTime.format(new Date(endAt));
}

function WeekSummary({ data, progress }: { data: WeekData; progress: LaborProgress | null }) {
  const available = data.items.filter(item => item.available).length;
  const total = progress?.totalRecognizedSessions;
  const required = progress?.requiredSessions;
  return (
    <header className="week-summary">
      <div>
        <small><CalendarDays size={16} aria-hidden="true" /> Trong 7 ngày đã chọn</small>
        <h2>{available ? `Bạn có thể đăng ký ${available} đợt` : "Chưa có đợt nào để đăng ký"}</h2>
      </div>
      {total != null && (
        <div className="week-credits">
          <div><strong>{`${formatSessions(total)} buổi đã công nhận`}</strong>{" "}
            {required != null && <span>{`Mục tiêu ${formatSessions(required)} buổi`}</span>}
          </div>
          {required != null && required > 0 && (
            <div className="week-meter" aria-hidden="true">
              <span style={{ width: Math.min(100, total / required * 100) + "%" }} />
              <span style={{ width: Math.min(Math.max(0, required - total), data.planned) / required * 100 + "%" }} />
              {required <= 50 && <i style={{ backgroundSize: 100 / required + "% 100%" }} />}
            </div>
          )}
          <span>{data.planned ? `${formatSessions(data.planned)} buổi dự kiến từ lịch đã đăng ký tuần này` : "Chưa có buổi dự kiến trong tuần này"}</span>
        </div>
      )}
    </header>
  );
}

type Props = { session: Session; start: string; query: string; status: string; onNavigate: (day: string) => void };

export function ActivityWeek({ session, start, query, status, onNavigate }: Props) {
  const [revision, setRevision] = useState(0);
  const filters = new URLSearchParams({ search: query });
  if (status === "Available") filters.set("availableOnly", "true");
  else if (status) filters.set("status", status);
  const key = [session.account.id, start, filters, revision].join("/");
  const [response, setResponse] = useState<{ key: string; data?: WeekData; error?: string }>();
  const progress = useData<LaborProgress>("students/me/completion", session);
  const filterString = filters.toString();
  useEffect(() => {
    const controller = new AbortController();
    loadWeek(session, filterString, start, controller.signal).then(data => {
      if (!controller.signal.aborted) setResponse({ key, data });
    }).catch(error => {
      if (!controller.signal.aborted) setResponse({ key, error: error.message });
    });
    return () => controller.abort();
  }, [session, start, filterString, key]);

  const result = response?.key === key ? response : null;
  const today = vietnamDay();
  const [notice, setNotice] = useState<{ key: string; text: string; failed: boolean }>();
  const refresh = () => setRevision(value => value + 1);
  const scope = start + "/" + filterString;
  return (
    <section className="card activity-week" aria-label="Lịch tuần">
      {result?.data && <WeekSummary data={result.data} progress={progress.data} />}
      {progress.error && <p role="alert" className="error">Không tải được tiến độ. {progress.error}</p>}
      <div className="week-toolbar">
        <h2 aria-live="polite">{shortDate(start)} – {shortDate(addDays(start, 6))}</h2>
        <div>
          <button className="btn sm" aria-label="Tuần trước" disabled={start < "2000-01-08"} onClick={() => onNavigate(addDays(start, -7))}>
            <ChevronLeft size={16} aria-hidden="true" /><span>Tuần trước</span>
          </button>
          <button className="btn sm" onClick={() => onNavigate(today)}>Hôm nay</button>
          <button className="btn sm" aria-label="Tuần sau" disabled={start > "2099-12-18"} onClick={() => onNavigate(addDays(start, 7))}>
            <span>Tuần sau</span><ChevronRight size={16} aria-hidden="true" />
          </button>
        </div>
      </div>
      {notice?.key === scope && <p className={notice.failed ? "error" : "success"} role={notice.failed ? "alert" : "status"}>{notice.text}</p>}
      {!result && <p role="status">Đang tải lịch tuần…</p>}
      {result?.error && <div className="error" role="alert">{result.error} <button className="btn sm" onClick={refresh}>Thử lại</button></div>}
      {result?.data && <WeekGrid key={key} start={start} today={today} items={result.data.items} session={session}
        onResult={(text, failed) => { setNotice({ key: scope, text, failed }); refresh(); }} />}
    </section>
  );
}

type RegistrationProps = { session: Session; onResult: (text: string, failed: boolean) => void };

function WeekGrid({ start, today, items, session, onResult }: RegistrationProps & {
  start: string; today: string; items: WeekItem[];
}) {
  const days = Array.from({ length: 7 }, (_, index) => addDays(start, index));
  const slots = days.map(day => slotsFor(day, items));
  const first = items.find(item => item.available) ?? items[0];
  const firstDay = first && localDay(first.activity.startAt);
  const [selectedDay, setSelectedDay] = useState(firstDay && days.includes(firstDay) ? firstDay : start);
  const [selected, setSelected] = useState<WeekItem | undefined>(first);
  const [drawer, setDrawer] = useState<Slot | null>(null);
  const panel = useRef<HTMLDivElement>(null);

  function choose(day: string, item?: WeekItem) {
    setSelectedDay(day);
    setSelected(item);
    setDrawer(null);
    if (item) requestAnimationFrame(() => panel.current?.scrollIntoView({ block: "nearest" }));
  }

  return (
    <>
      <div className="week-grid">
        <div className="week-days">
          <span aria-hidden="true" />
          {days.map((day, index) => {
            const matches = slots[index].flatMap(slot => slot.items);
            return (
              <button key={day} aria-pressed={day === selectedDay} aria-current={day === today ? "date" : undefined}
                aria-label={`${shortDate(day)}, ${matches.length} đợt`}
                onClick={() => choose(day, matches.find(x => x.available) ?? matches[0])}>
                {weekdays[new Date(day).getUTCDay()]} <strong>{Number(day.slice(-2))}</strong>
                {matches.length > 0 && <i aria-hidden="true" />}
              </button>
            );
          })}
        </div>
        {periods.map((period, index) => {
          const Icon = index === 0 ? Sunrise : Sun;
          return (
            <div key={period} className="week-row">
              <span><Icon size={18} aria-hidden="true" />{period}</span>
              {slots.map(pair => {
                const slot = pair[index];
                return (
                  <div key={slot.day} className="week-cell" data-active={slot.day === selectedDay}
                    role="group" aria-label={period + " " + shortDate(slot.day)}>
                    {slot.items.slice(0, 2).map(item => (
                      <button key={item.activity.id} className="week-event"
                        data-tone={item.registered ? "registered" : item.available ? "available" : "blocked"}
                        aria-pressed={item === selected && slot.day === selectedDay}
                        onClick={() => choose(slot.day, item)}>
                        <span>{timeRange(item)}</span>
                        <strong>{activityTitle(item.activity.title)}</strong>
                        <small>
                          {item.activity.creditSessions != null && <span>{laborCreditLabel(item.activity.creditSessions)}</span>}
                          <span>{itemLabel(item)}</span>
                        </small>
                      </button>
                    ))}
                    {!slot.items.length && <span className="week-free">Không có đợt</span>}
                    {slot.items.length > 2 && (
                      <button className="week-more" aria-haspopup="dialog" onClick={() => setDrawer(slot)}>
                        +{slot.items.length - 2} đợt khác
                      </button>
                    )}
                  </div>
                );
              })}
            </div>
          );
        })}
      </div>
      <div className="week-key">
        <span>Có thể đăng ký</span>{" "}<span>Đã đăng ký</span>{" "}<span>Không thể đăng ký</span>
      </div>
      {!items.length && <p role="status">Không có đợt phù hợp trong 7 ngày này.</p>}
      <div ref={panel} aria-live="polite">
        {selected && <SelectedActivity item={selected} session={session} onResult={onResult} />}
      </div>
      {drawer && <SlotDrawer slot={drawer} onClose={() => setDrawer(null)} onChoose={item => choose(drawer.day, item)} />}
    </>
  );
}

function SlotDrawer({ slot, onClose, onChoose }: {
  slot: Slot; onClose: () => void; onChoose: (item: WeekItem) => void;
}) {
  const ref = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    const dialog = ref.current!;
    dialog.showModal();
    return () => dialog.close();
  }, []);
  return (
    <dialog ref={ref} className="week-drawer" aria-labelledby="week-drawer-heading" onCancel={onClose}
      onClick={event => { if (event.target === event.currentTarget) onClose(); }}>
      <div>
        <header>
          <h2 id="week-drawer-heading">{slot.period} {shortDate(slot.day)} · {slot.items.length} đợt</h2>
          <button className="btn sm" aria-label="Đóng" onClick={onClose}><X size={17} /></button>
        </header>
        {slot.items.map(item => (
          <button className="week-option" key={item.activity.id} onClick={() => onChoose(item)}>
            <span>{timeRange(item)} · {laborCreditLabel(item.activity.creditSessions)}</span>
            <strong>{activityTitle(item.activity.title)}</strong>
            <span>{activityLocation(item.activity.location)}</span>
            <b>{itemLabel(item)}</b>
          </button>
        ))}
      </div>
    </dialog>
  );
}

function SelectedActivity({ item, session, onResult }: RegistrationProps & { item: WeekItem }) {
  const params = useSearchParams();
  const [busy, setBusy] = useState(false);
  const a = item.activity;
  async function register() {
    if (busy || !item.available || !window.confirm(activityTitle(a.title) + "\n" + registrationPrompt(a))) return;
    setBusy(true);
    try {
      await api("activities/" + a.id + "/registrations", session, "POST");
      onResult("Đã đăng ký " + activityTitle(a.title) + ".", false);
    } catch (error) {
      onResult((error as Error).message, true);
    } finally {
      setBusy(false);
    }
  }
  return (
    <div className="week-selected">
      <div>
        <span><Clock size={15} aria-hidden="true" /> {activityTime(a.startAt, a.endAt)}</span>
        <h3>{activityTitle(a.title)}</h3>
        <span><MapPin size={15} aria-hidden="true" /> {activityLocation(a.location)}</span>
      </div>
      <div><strong>{laborCreditLabel(a.creditSessions)}</strong>{" "}<small>Mức công nhận</small></div>
      <div><strong>{`${a.remainingSlots} chỗ`}</strong>{" "}<small>{`còn lại trên ${a.capacity}`}</small></div>
      <div className="week-actions">
        {item.available ? (
          <button className="btn" disabled={busy} onClick={register}>{busy ? "Đang đăng ký…" : "Đăng ký đợt này"}</button>
        ) : <b>{item.registered && <Check size={16} aria-hidden="true" />} {itemLabel(item)}</b>}
        <Link href={`/student/activities/${a.id}?${params}`}>Xem chi tiết <ChevronRight size={14} aria-hidden="true" /></Link>
      </div>
    </div>
  );
}
