"use client";

import { CalendarDays, ChevronLeft, ChevronRight } from "lucide-react";
import { useState } from "react";
import { shortDate } from "@/components/ui/date-time-input";

// Do calendar arithmetic on date-only values, independently of the device time zone.
export function vietnamDay() {
  return new Date(Date.now() + 7 * 3600000).toISOString().slice(0, 10);
}

export function addDays(day: string, delta: number) {
  const date = new Date(day + "T00:00:00Z");
  date.setUTCDate(date.getUTCDate() + delta);
  return date.toISOString().slice(0, 10);
}

const weekday = (day: string) => (new Date(day + "T00:00:00Z").getUTCDay() + 6) % 7;
const days = ["T2", "T3", "T4", "T5", "T6", "T7", "CN"];

type CalendarProps = {
  today: string;
  start: string;
  end: string;
  onSelect: (start: string, end: string) => void;
  disabled: boolean;
};

export function AvailabilityCalendar({ today, start, end, onSelect, disabled }: CalendarProps) {
  const [month, setMonth] = useState(() => (start >= today && start <= "2099-12-31" && start.length === 10 ? start : today).slice(0, 7));
  const [choosingEnd, setChoosingEnd] = useState(false);
  const first = month + "-01";
  const offset = weekday(first);
  const tomorrow = addDays(today, 1);
  const saturday = addDays(today, (5 - weekday(today) + 7) % 7 || 7);
  const presets = [
    ["Ngày mai", tomorrow, tomorrow],
    ["Cuối tuần", saturday, addDays(saturday, 1)],
    ["7 ngày tới", tomorrow, addDays(tomorrow, 6)],
  ];
  const year = month.slice(0, 4);
  const monthNumber = Number(month.slice(5));
  const after = addDays(first, 32).slice(0, 7);
  const before = addDays(first, -1).slice(0, 7);
  const rows = Math.ceil((offset + Number(addDays(after + "-01", -1).slice(8))) / 7);

  function selectDay(day: string) {
    if (choosingEnd && start && day >= start) {
      onSelect(start, day);
      setChoosingEnd(false);
    } else {
      onSelect(day, day);
      setChoosingEnd(true);
    }
  }

  return (
    <fieldset className="availability-calendar" disabled={disabled} aria-label="Lịch chọn ngày rảnh">
      <h2><CalendarDays size={20} aria-hidden="true"/> Chọn ngày rảnh</h2>
      <div className="day-shortcuts">
        {presets.map(([title, from, to]) =>
          <button key={title} type="button" aria-pressed={from === start && to === end}
            onClick={() => { onSelect(from, to); setMonth(from.slice(0, 7)); setChoosingEnd(false); }}>
            {title}
          </button>)}
      </div>
      <div className="month-switch">
        <button type="button" aria-label="Tháng trước" disabled={month <= today.slice(0, 7)} onClick={() => setMonth(before)}>
          <ChevronLeft size={18}/>
        </button>
        <strong aria-live="polite">Tháng {monthNumber}, {year}</strong>
        <button type="button" aria-label="Tháng sau" disabled={month >= "2099-12"} onClick={() => setMonth(after)}>
          <ChevronRight size={18}/>
        </button>
      </div>
      <div className="day-grid">
        {days.map(day => <span key={day}>{day}</span>)}
        {Array.from({ length: rows * 7 }, (_, index) => {
          const day = addDays(first, index - offset);
          const inMonth = day.startsWith(month);
          const active = day === start || day === end;
          const between = !!start && day > start && day < end;
          return (
            <button key={day} type="button" aria-label={shortDate(day)} aria-pressed={active || between}
              aria-current={day === today ? "date" : undefined} disabled={!inMonth || day < today}
              className={!inMonth ? "outside-month" : active ? "range-edge" : between ? "in-range" : ""}
              onClick={() => selectDay(day)}>
              {Number(day.slice(8))}
            </button>
          );
        })}
      </div>
      <p className="calendar-hint" aria-live="polite">
        {choosingEnd ? "Đã chọn một ngày. Chọn thêm ngày kết thúc nếu bạn rảnh lâu hơn." : "Chọn một ngày hoặc lần lượt chọn ngày đầu và ngày cuối."}
      </p>
    </fieldset>
  );
}
