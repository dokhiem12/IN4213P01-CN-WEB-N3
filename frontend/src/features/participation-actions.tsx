"use client";

import type { FormEvent } from "react";
import { DateTimeInput } from "@/components/ui/date-time-input";
import { Button } from "@/components/ui/button";
import type { History } from "@/lib/api";

type VisitKind = "CheckIn" | "CheckOut";
export type ParticipationAction =
  | { path: "attendance"; body: { status: "Absent" } }
  | { path: "attendance/visit"; body: { kind: VisitKind; occurredAt?: string } }
  | { path: "confirm"; body?: { recognizedSessions: number; reason: string } }
  | { path: "attendance/reset"; body?: { kind: VisitKind } }
  | { path: "remove"; body: { reason: string } };

// Before the start the organizer can only remove a participant; after the start attendance and
// results are recorded. The backend enforces the same split, this only hides unusable controls.
export function ParticipationActions({
  record,
  busy,
  started,
  update,
}: {
  record: History;
  busy: boolean;
  started: boolean;
  update: (action: ParticipationAction) => void;
}) {
  const closed = record.status === "Completed";
  const attended = record.attendance === "Present";

  function remove(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    update({ path: "remove", body: { reason: String(new FormData(event.currentTarget).get("reason")) } });
  }

  if (!started) {
    if (record.status !== "Registered") return null;
    return (
      <div className="participation-actions">
        <details>
          <summary>Loại khỏi đợt</summary>
          <form onSubmit={remove}>
            <label>Lý do (sinh viên sẽ thấy)
              <textarea name="reason" required maxLength={1000} rows={2} />
            </label>
            <Button variant="outline" className="sm" disabled={busy}>Loại sinh viên</Button>
          </form>
        </details>
      </div>
    );
  }

  function recordTime(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const values = new FormData(event.currentTarget);
    const kind = values.get("kind") as VisitKind;
    const occurredAt = new Date(String(values.get("occurredAt")) + "+07:00").toISOString();
    update({ path: "attendance/visit", body: { kind, occurredAt } });
  }

  function recognize(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const values = new FormData(event.currentTarget);
    update({
      path: "confirm",
      body: {
        recognizedSessions: Number(values.get("recognizedSessions")),
        reason: String(values.get("reason")),
      },
    });
  }

  return (
    <div className="participation-actions">
      {!closed && (
        <div className="row">
          <Button type="button" variant="outline" className="sm" disabled={busy || !!record.checkedInAt}
            onClick={() => update({ path: "attendance/visit", body: { kind: "CheckIn" } })}>
            Check-in
          </Button>
          <Button type="button" variant="outline" className="sm" disabled={busy || !!record.checkedOutAt}
            onClick={() => update({ path: "attendance/visit", body: { kind: "CheckOut" } })}>
            Check-out
          </Button>
          <Button type="button" variant="outline" className="sm"
            disabled={busy || !!record.checkedInAt || !!record.checkedOutAt}
            onClick={() => update({ path: "attendance", body: { status: "Absent" } })}>
            Vắng
          </Button>
        </div>
      )}
      {!closed && (record.attendance || record.checkedInAt || record.checkedOutAt) && (
        <div className="row">
          {record.checkedInAt && (
            <Button type="button" variant="outline" className="sm" disabled={busy}
              onClick={() => update({ path: "attendance/reset", body: { kind: "CheckIn" } })}>
              Hủy check-in
            </Button>
          )}
          {record.checkedOutAt && (
            <Button type="button" variant="outline" className="sm" disabled={busy}
              onClick={() => update({ path: "attendance/reset", body: { kind: "CheckOut" } })}>
              Hủy check-out
            </Button>
          )}
          <Button type="button" variant="outline" className="sm" disabled={busy}
            onClick={() => update({ path: "attendance/reset" })}>
            Hủy điểm danh
          </Button>
        </div>
      )}
      {!closed && (
        <details>
          <summary>Ghi giờ tham gia thực tế</summary>
          <form onSubmit={recordTime}>
            <label>Loại điểm danh
              <select name="kind">
                <option value="CheckIn">Check-in</option>
                <option value="CheckOut">Check-out</option>
              </select>
            </label>
            <div className="field">
              <span>Thời điểm (giờ Việt Nam, 24 giờ)</span>
              <DateTimeInput name="occurredAt" label="Thời điểm (giờ Việt Nam)" disabled={busy} />
            </div>
            <Button className="sm" disabled={busy}>Lưu giờ</Button>
          </form>
        </details>
      )}
      <Button type="button" className="sm" disabled={busy || closed || !attended}
        onClick={() => update({ path: "confirm" })}>
        Công nhận kết quả
      </Button>
      {!closed && attended && (
        <details>
          <summary>Công nhận một phần hoặc 0 buổi</summary>
          <form onSubmit={recognize}>
            <label>Số buổi được công nhận
              <input name="recognizedSessions" type="number" inputMode="decimal" required min={0} step="0.01" />
            </label>
            <label>Lý do
              <textarea name="reason" required maxLength={1000} rows={2} />
            </label>
            <Button className="sm" disabled={busy}>Lưu kết quả</Button>
          </form>
        </details>
      )}
    </div>
  );
}
