"use client";

import { CalendarDays, Clock3 } from "lucide-react";
import { useId, useState, type ComponentProps } from "react";

export const shortDate = (day: string) => day.split("-").reverse().join("/");

// Keep the native calendar, validation and keyboard editing. When idle, show the
// selected day in Vietnamese order even if the device uses month-first dates.
export function DateInput(props: ComponentProps<"input"> & { value: string }) {
  return (
    <span className="day-input">
      <input {...props} type="date" />
      <span aria-hidden="true">
        {props.value ? shortDate(props.value) : "Chọn ngày"}
        <CalendarDays size={16} />
      </span>
    </span>
  );
}

export type DateTimeParts = { day: string; hour: string; minute: string };

export function splitDateTime(value: string): DateTimeParts {
  return { day: value.slice(0, 10), hour: value.slice(11, 13), minute: value.slice(14, 16) };
}

export function localMinute({ day, hour, minute }: DateTimeParts) {
  return day && hour && minute ? day + "T" + hour + ":" + minute : "";
}

const numbers = Array.from({ length: 60 }, (_, number) => String(number).padStart(2, "0"));

type Props = {
  id?: string;
  name: string;
  label: string;
  defaultValue?: string;
  value?: DateTimeParts;
  onChange?: (value: DateTimeParts) => void;
  disabled?: boolean;
  optional?: boolean;
  invalid?: boolean;
  minDay?: string;
};

// FormData retains the API's local YYYY-MM-DDTHH:mm value. The browser locale
// can change the date presentation, but never the 24-hour clock.
export function DateTimeInput({ id, name, label, value, defaultValue = "", onChange, disabled, optional, invalid, minDay }: Props) {
  const fallbackId = useId();
  const [local, setLocal] = useState(() => splitDateTime(defaultValue));
  const parts = value ?? local;
  const required = !optional || !!(parts.day || parts.hour || parts.minute);
  const description = invalid && id ? id + "-error" : undefined;
  function update(change: Partial<DateTimeParts>) {
    const next = { ...parts, ...change };
    if (!value) setLocal(next);
    onChange?.(next);
  }

  return (
    <div className="date-time-pair">
      <DateInput id={id ?? fallbackId} aria-label={label} min={minDay} max="2099-12-31"
        required={required} disabled={disabled} value={parts.day} aria-invalid={!!invalid} aria-describedby={description}
        onChange={e => update(optional && !e.target.value ? splitDateTime("") : { day: e.target.value })} />
      <div className="clock-pair" data-invalid={!!invalid}>
        <Clock3 size={16} aria-hidden="true" />
        <select value={parts.hour} disabled={disabled} required={required} aria-label={"Giờ · " + label}
          aria-invalid={!!invalid} aria-describedby={description}
          onChange={e => update({ hour: e.target.value, minute: e.target.value ? parts.minute || "00" : "" })}>
          <option value="" disabled={required}>--</option>
          {numbers.slice(0, 24).map(hour => <option key={hour}>{hour}</option>)}
        </select>
        <span aria-hidden="true">:</span>
        <select value={parts.minute} disabled={disabled || !parts.hour} required={required} aria-label={"Phút · " + label}
          aria-invalid={!!invalid} aria-describedby={description} onChange={e => update({ minute: e.target.value })}>
          <option value="" disabled>--</option>
          {numbers.map(minute => <option key={minute}>{minute}</option>)}
        </select>
      </div>
      {optional && required && <button type="button" className="date-reset" onClick={() => update(splitDateTime(""))}>Xóa hạn</button>}
      <input type="hidden" name={name} value={localMinute(parts)} disabled={disabled} />
    </div>
  );
}
