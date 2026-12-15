"use client";

import { activityTitle, activityLocation } from "@/lib/display-labels";
import Link from "next/link";
import { useEffect, useRef, useState, type FormEvent } from "react";
import { CalendarDays, Clock3, MapPin, Sparkles, Sun, Sunrise, Sunset } from "lucide-react";
import { AvailabilityCalendar, addDays, vietnamDay } from "./availability-calendar";
import { DateTimeInput, localMinute, shortDate, splitDateTime, type DateTimeParts } from "@/components/ui/date-time-input";
import { Button } from "@/components/ui/button";
import { PageHeading } from "@/components/ui/page-heading";
import { activityTime, api, ApiError, laborCreditLabel, time, type Activity, type Session } from "@/lib/api";

type RecommendationResult = {
  mode: "Ai" | "Basic" | "Empty";
  fallbackCode: string | null;
  message: string;
  observedAt: string;
  recommendations: { activity: Activity; reason: string }[];
};

const fallbackLabels: Record<string, string> = {
  AI_NOT_CONFIGURED: "AI chưa được cấu hình.",
  AI_TIMEOUT: "AI phản hồi quá lâu.",
  AI_RATE_LIMITED: "Dịch vụ AI đang giới hạn lượt gọi.",
  AI_QUOTA_EXHAUSTED: "Dịch vụ AI đã hết hạn mức.",
  AI_INVALID_RESPONSE: "Kết quả AI không đáp ứng kiểm tra dữ liệu.",
  AI_CONTENT_BLOCKED: "Kết quả AI không vượt qua kiểm duyệt.",
  AI_CONTEXT_LIMIT: "Dữ liệu vượt giới hạn ngữ cảnh AI.",
};

export function Recommendations({ session }: { session: Session }) {
  const [result, setResult] = useState<RecommendationResult | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({});

  const today = vietnamDay();
  const tomorrow = addDays(today, 1);
  const [from, setFrom] = useState(() => splitDateTime(tomorrow + "T07:00"));
  const [to, setTo] = useState(() => splitDateTime(tomorrow + "T17:00"));
  const [calendarRevision, setCalendarRevision] = useState(0);
  const [preference, setPreference] = useState("");
  const resultPanel = useRef<HTMLElement>(null);
  const singleDay = from.day === to.day;
  const periods = [
    { title: "Buổi sáng", start: "07", end: "11", Icon: Sunrise },
    { title: "Buổi chiều", start: "13", end: "17", Icon: Sun },
    { title: "Cả ngày", start: "07", end: "17", Icon: Sunset },
  ];

  useEffect(() => {
    if (result) resultPanel.current?.focus();
  }, [result]);

  function resetFeedback() {
    setResult(null);
    setError("");
    setFieldErrors({});
  }

  function editDateTime(isStart: boolean, next: DateTimeParts) {
    resetFeedback();
    const previous = isStart ? from : to;
    if (next.day !== previous.day) {
      setCalendarRevision(value => value + 1);
      if (isStart && (singleDay || to.day < next.day)) setTo({ ...to, day: next.day });
    }
    if (isStart) setFrom(next);
    else setTo(next);
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy) return;
    resetFeedback();
    const start = new Date(localMinute(from) + "+07:00");
    const end = new Date(localMinute(to) + "+07:00");
    if (start.getTime() <= Date.now() || end <= start || end.getTime() - start.getTime() > 90 * 86400000) {
      const startError = start.getTime() <= Date.now();
      const field = startError ? "availableFrom" : "availableTo";
      setFieldErrors({ [field]: [startError ? "Chọn thời điểm bắt đầu trong tương lai."
        : end <= start ? "Giờ kết thúc phải sau lúc bắt đầu. Nếu rảnh qua đêm, hãy chọn ngày kế tiếp." : "Khoảng thời gian tối đa là 90 ngày."] });
      event.currentTarget.querySelector<HTMLInputElement>("#" + field)?.focus();
      return;
    }
    setBusy(true);
    try {
      setResult(await api<RecommendationResult>("ai/recommendations", session, "POST", {
        availableFrom: start.toISOString(), availableTo: end.toISOString(), preference,
      }));
    } catch (failure) {
      setError(failure instanceof ApiError ? failure.message : "Không thể tải gợi ý. Vui lòng thử lại.");
      if (failure instanceof ApiError) setFieldErrors(failure.fieldErrors ?? {});
    } finally {
      setBusy(false);
    }
  }

  return <>
    <PageHeading title="Gợi ý phù hợp" icon={Sparkles}
      description="Chọn lịch rảnh và sở thích để tìm tối đa 3 đợt lao động phù hợp." />
    <form className="card recommendation-form" onSubmit={submit} aria-busy={busy}>
      <AvailabilityCalendar key={calendarRevision} today={today} start={from.day} end={to.day} disabled={busy}
        onSelect={(start, end) => {
          resetFeedback();
          setFrom({ ...from, day: start });
          setTo({ ...to, day: end });
        }}/>
      <div className="availability-options">
        <div className="row between">
          <h2><Clock3 size={20} aria-hidden="true"/> Thời gian tham gia</h2>
          <span className="zone-note">Giờ Việt Nam · UTC+7</span>
        </div>
        {singleDay && <div className="periods">
          {periods.map(({ title, start, end, Icon }) =>
            <button type="button" key={title} disabled={busy}
              aria-pressed={from.hour === start && to.hour === end && from.minute === "00" && to.minute === "00"}
              onClick={() => {
                resetFeedback();
                setFrom({ ...from, hour: start, minute: "00" });
                setTo({ ...to, hour: end, minute: "00" });
              }}>
              <Icon size={20} aria-hidden="true"/>
              <span>{title}<small>{start}:00 – {end}:00</small></span>
            </button>)}
        </div>}
        <div className="availability-fields">
          {([["availableFrom", "Rảnh từ", from], ["availableTo", "Rảnh đến", to]] as const).map(([name, label, value]) => (
            <div className="field" key={name}>
              <label htmlFor={name}>{label}</label>
              <DateTimeInput id={name} name={name} label={label} value={value} minDay={today} disabled={busy}
                invalid={!!fieldErrors[name]} onChange={next => editDateTime(name === "availableFrom", next)}/>
              {fieldErrors[name] && <span role="alert" id={name + "-error"} className="error">{fieldErrors[name].join(" ")}</span>}
            </div>
          ))}
        </div>
        <p className="range-caption" aria-live="polite">
          {from.day && to.day && <strong>{shortDate(from.day)}{!singleDay && " – " + shortDate(to.day)} · </strong>}
          {singleDay ? "Tối đa 90 ngày mỗi lần tìm." : "Tìm trong một khoảng liên tục, tối đa 90 ngày."}
        </p>
        <div className="field work-preference">
          <div className="row between">
            <label htmlFor="preference">Sở thích (không bắt buộc)</label>
            <small>{preference.length}/500</small>
          </div>
          <textarea id="preference" name="preference" maxLength={500} disabled={busy} value={preference}
            onChange={event => { setPreference(event.target.value); resetFeedback(); }}
            placeholder="Ví dụ: chăm sóc cây xanh, hỗ trợ sự kiện…"
            aria-invalid={!!fieldErrors.preference} aria-describedby={fieldErrors.preference ? "preference-error" : "preference-hint"}/>
          {fieldErrors.preference && <span id="preference-error" className="error">{fieldErrors.preference.join(" ")}</span>}
          <small id="preference-hint">Chỉ mô tả công việc bạn thích. Tránh nhập thông tin cá nhân.</small>
        </div>
        {error && <p role="alert" className="error">{error}</p>}
        <div className="recommendation-submit">
          <small>Nhận gợi ý chưa tạo đăng ký.</small>
          <Button disabled={busy}><Sparkles size={17} aria-hidden="true" />{busy ? "Đang tìm gợi ý…" : "Tìm gợi ý"}</Button>
        </div>
      </div>
    </form>
    {busy && <p role="status" className="status-line">Đang kiểm tra lịch và tìm đợt phù hợp…</p>}
    {result && <section ref={resultPanel} tabIndex={-1} className="recommendation-results" aria-label="Kết quả gợi ý">
      <div className="recommendation-summary">
        <div className="row between">
          <h2>Kết quả gợi ý</h2>
          <span className="badge status-completed">{result.mode === "Ai" ? "AI xếp hạng" : result.mode === "Basic" ? "Danh sách lọc cơ bản" : "Không có đợt phù hợp"}</span>
        </div>
        <p role="status">{result.message}</p>
        <small>Cập nhật lúc {time(result.observedAt)}. Hãy xem chi tiết và xác nhận để đăng ký.</small>
      </div>
      {result.fallbackCode && <p className="note-box">{fallbackLabels[result.fallbackCode] ?? "Dịch vụ AI tạm thời chưa khả dụng."}</p>}
      <div className="grid">
        {result.recommendations.map(({ activity, reason }) => <article className="card activity-card" key={activity.id}>
          <div className="activity-head">
            <span className={"badge status-" + activity.status.toLowerCase()}>Còn {activity.remainingSlots} chỗ</span>
            <span className="hours-chip">Dự kiến {laborCreditLabel(activity.creditSessions)}</span>
          </div>
          <h2>{activityTitle(activity.title)}</h2>
          <ul className="meta">
            <li>
              <CalendarDays size={14} strokeWidth={1.75} aria-hidden="true" />
              <span>{activityTime(activity.startAt, activity.endAt)}</span>
            </li>
            <li>
              <MapPin size={14} strokeWidth={1.75} aria-hidden="true" />
              <span>{activityLocation(activity.location)}</span>
            </li>
          </ul>
          <p className="note-box" style={{ marginBottom: "12px" }}>{reason}</p>
          <div className="activity-foot">
            <Link className="btn primary" href={"/student/activities/" + activity.id}>Xem chi tiết và đăng ký</Link>
          </div>
        </article>)}
      </div>
    </section>}
  </>;
}
