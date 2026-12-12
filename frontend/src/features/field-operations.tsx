"use client";

import { useState, type FormEvent } from "react";
import { Button } from "@/components/ui/button";
import { api, ApiError, weatherConditions, type Session } from "@/lib/api";

type Notify = { onDone: (message: string) => void; onError: (message: string) => void };

function errorText(error: unknown, field: string) {
  return error instanceof ApiError ? (error.fieldErrors[field]?.[0] ?? error.message) : (error as Error).message;
}

/**
 * Gathering-point flow of the current process: give students a work area, then inspect each area and let
 * its students leave (check-out) once it is clean. The backend re-checks every rule.
 */
export function WorkAreaPanel({
  session,
  activityId,
  selected,
  areas,
  started,
  onDone,
  onError,
}: Notify & {
  session: Session;
  activityId: string;
  selected: string[];
  areas: string[];
  started: boolean;
}) {
  const [busy, setBusy] = useState(false);

  async function assign(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const workArea = String(new FormData(event.currentTarget).get("workArea")).trim();
    if (selected.length === 0) {
      onError("Chọn ít nhất một sinh viên trong bảng để phân khu vực.");
      return;
    }
    setBusy(true);
    try {
      const result = await api<{ updatedCount: number }>(`admin/activities/${activityId}/registrations/work-area`,
        session, "PUT", { registrationIds: selected, workArea: workArea || null });
      onDone(workArea
        ? `Đã phân ${result.updatedCount} sinh viên vào khu vực "${workArea}".`
        : `Đã bỏ khu vực của ${result.updatedCount} sinh viên.`);
    } catch (error) {
      onError(errorText(error, "workArea"));
    } finally {
      setBusy(false);
    }
  }

  async function inspect(workArea: string) {
    if (!window.confirm(`Khu vực "${workArea}" đã sạch và kiểm tra xong? Sinh viên đã check-in của khu vực được check-out ngay.`))
      return;
    setBusy(true);
    try {
      const result = await api<{ checkedOutCount: number }>(`admin/activities/${activityId}/work-areas/inspect`,
        session, "POST", { workArea });
      onDone(result.checkedOutCount > 0
        ? `Đã nghiệm thu "${workArea}" và check-out ${result.checkedOutCount} sinh viên.`
        : `Khu vực "${workArea}" không còn sinh viên nào chờ check-out.`);
    } catch (error) {
      onError(errorText(error, "workArea"));
    } finally {
      setBusy(false);
    }
  }

  return (
    <section className="card form-card" aria-labelledby="work-area-heading">
      <form onSubmit={assign}>
        <div className="form-section">
          <div className="form-section-head">
            <h2 id="work-area-heading">Phân khu vực và nghiệm thu</h2>
            <p>
              Chọn sinh viên trong bảng rồi nhập khu vực làm việc. Sinh viên chỉ ra về sau khi khu vực đã sạch và
              được kiểm tra.
            </p>
          </div>
          <div className="field">
            <label htmlFor="work-area">Khu vực cho {selected.length} sinh viên đã chọn</label>
            <input id="work-area" name="workArea" maxLength={100} placeholder="vd. Sân trước nhà ăn"
              aria-describedby="work-area-help" />
            <small id="work-area-help">Để trống để bỏ khu vực của các sinh viên đã chọn.</small>
          </div>
        </div>
        <div className="form-footer">
          <Button disabled={busy}>Lưu khu vực</Button>
        </div>
      </form>
      {started && areas.length > 0 && (
        <div className="form-section">
          <p>Nghiệm thu khu vực:</p>
          <div className="badge-group">
            {areas.map((area) => (
              <Button key={area} variant="outline" className="sm" disabled={busy} onClick={() => void inspect(area)}>
                Nghiệm thu “{area}”
              </Button>
            ))}
          </div>
        </div>
      )}
    </section>
  );
}

/** Rain rule of the current process; recorded once per activity after it has started. */
export function WeatherAction({
  session,
  activityId,
  onDone,
  onError,
}: Notify & { session: Session; activityId: string }) {
  const [busy, setBusy] = useState(false);

  async function record(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const values = new FormData(event.currentTarget);
    const condition = String(values.get("condition")) as keyof typeof weatherConditions;
    const note = String(values.get("note") ?? "").trim();
    if (!window.confirm(`Ghi nhận ${weatherConditions[condition].toLowerCase()}? Mọi sinh viên đã có mặt và chưa có kết quả được công nhận đủ buổi; nếu đợt chưa hết giờ thì đợt kết thúc sớm. Chỉ ghi nhận được một lần.`))
      return;
    setBusy(true);
    try {
      const result = await api<{ confirmedCount: number; endedEarlyAt: string | null }>(
        `admin/activities/${activityId}/weather`, session, "POST", { condition, note: note || null });
      onDone(`Đã ghi nhận ${weatherConditions[condition].toLowerCase()}: công nhận ${result.confirmedCount} sinh viên có mặt`
        + (result.endedEarlyAt ? ", đợt kết thúc sớm." : "."));
    } catch (error) {
      onError(errorText(error, "condition"));
    } finally {
      setBusy(false);
    }
  }

  return (
    <details className="card form-card">
      <summary>Xử lý khi trời mưa</summary>
      <form onSubmit={record}>
        <div className="form-section">
          <p>
            Mưa nhỏ: sinh viên làm việc nhẹ rồi được ghi nhận buổi và cho nghỉ. Mưa lớn: sinh viên đã có mặt tại nơi tập
            trung vẫn được chấm hoàn thành buổi và cho ra về. Sinh viên chưa đến được xử lý như vắng.
          </p>
          <div className="form-grid">
            <div className="field">
              <label htmlFor="weather-condition">Tình trạng</label>
              <select id="weather-condition" name="condition" defaultValue="HeavyRain">
                {Object.entries(weatherConditions).map(([value, label]) => (
                  <option key={value} value={value}>{label}</option>
                ))}
              </select>
            </div>
            <div className="field">
              <label htmlFor="weather-note">Ghi chú (tùy chọn)</label>
              <input id="weather-note" name="note" maxLength={500} />
            </div>
          </div>
        </div>
        <div className="form-footer">
          <Button disabled={busy}>Ghi nhận</Button>
        </div>
      </form>
    </details>
  );
}

/** Undoes a mistaken rain record while the activity is not finalized; the backend refuses once a certificate exists. */
export function WeatherUndo({
  session,
  activityId,
  onDone,
  onError,
}: Notify & { session: Session; activityId: string }) {
  const [busy, setBusy] = useState(false);

  async function undo() {
    if (!window.confirm("Hoàn tác ghi nhận mưa? Các kết quả được công nhận do mưa bị xóa khỏi sổ buổi, sinh viên trở về trạng thái đã đăng ký và đợt dùng lại giờ kết thúc dự kiến."))
      return;
    setBusy(true);
    try {
      const result = await api<{ removedCount: number }>(`admin/activities/${activityId}/weather`, session, "DELETE");
      onDone(`Đã hoàn tác ghi nhận mưa, gỡ ${result.removedCount} kết quả công nhận do mưa.`);
    } catch (error) {
      onError(errorText(error, "condition"));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Button variant="outline" className="sm" disabled={busy} onClick={() => void undo()}>
      Hoàn tác ghi nhận mưa
    </Button>
  );
}
