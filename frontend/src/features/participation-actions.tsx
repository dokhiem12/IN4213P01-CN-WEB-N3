"use client";

import type { FormEvent } from "react";
import { Button } from "@/components/ui/button";
import type { History } from "@/lib/api";

type VisitKind = "CheckIn" | "CheckOut";
export type ParticipationAction =
  | { path: "attendance"; body: { status: "Absent" } }
  | { path: "attendance/visit"; body: { kind: VisitKind; occurredAt?: string } }
  | { path: "confirm"; body?: { recognizedSessions: number; reason: string } };

export function ParticipationActions({
  record,
  busy,
  update,
}: {
  record: History;
  busy: boolean;
  update: (action: ParticipationAction) => void;
}) {
  const closed = record.status === "Completed";
  const attended = record.attendance === "Present";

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
            <label>Thời điểm (giờ Việt Nam)
              <input name="occurredAt" type="datetime-local" required max="2099-12-31T23:59" />
            </label>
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
