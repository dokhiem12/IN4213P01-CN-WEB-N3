"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { Button } from "@/components/ui/button";
import {
  api, ApiError, time,
  type AcademicClass, type AcademicFaculty, type Activity, type Announcement, type AnnouncementInput,
  type AnnouncementOverview, type Session,
} from "@/lib/api";
import { useData } from "@/lib/use-data";

const kinds = { Invitation: "Mời đăng ký", Participants: "Nhắn người đã đăng ký" };

function problemText(error: unknown) {
  return error instanceof ApiError
    ? Object.values(error.fieldErrors).flat()[0] ?? error.message
    : "Không thể gửi thông báo. Vui lòng thử lại.";
}

/** Invites eligible students to an activity that has just been opened; returns the text shown to the organizer. */
export async function inviteEligibleStudents(activityId: string, session: Session) {
  try {
    const sent = await api<Announcement>(`admin/activities/${activityId}/announcements`, session, "POST", { kind: "Invitation" });
    return { text: `Đã mở đăng ký và báo cho ${sent.recipientCount} sinh viên phù hợp.`, failed: false };
  } catch (error) {
    return { text: `Đã mở đăng ký nhưng chưa gửi được thông báo. ${problemText(error)}`, failed: true };
  }
}

export function AnnouncementDialog({ session, activity, onClose, onSent }: {
  session: Session; activity: Activity; onClose: () => void; onSent: (message: string) => void;
}) {
  const modal = useRef<HTMLDialogElement>(null);
  const path = `admin/activities/${activity.id}/announcements`;
  const { data: overview, error } = useData<AnnouncementOverview>(path, session);
  const { data: faculties } = useData<AcademicFaculty[]>("admin/catalog/faculties", session);
  const { data: classes } = useData<AcademicClass[]>("admin/catalog/classes", session);
  const [chosenKind, setChosenKind] = useState<AnnouncementInput["kind"] | null>(null);
  const [faculty, setFaculty] = useState(activity.eligibleFaculty ?? "");
  const [className, setClassName] = useState(activity.eligibleClassName ?? "");
  const [onlyMissing, setOnlyMissing] = useState(false);
  const [note, setNote] = useState("");
  const [preview, setPreview] = useState<{ recipientCount: number; title: string; message: string } | null>(null);
  const [busy, setBusy] = useState(false);
  const [failure, setFailure] = useState("");

  useEffect(() => {
    const dialog = modal.current!;
    dialog.showModal();
    return () => dialog.close();
  }, []);

  const kind = chosenKind ?? (overview?.invitationBlock ? "Participants" : "Invitation");
  const inviting = kind === "Invitation";
  const blocked = !overview || overview.remaining === 0 || Boolean(overview.nextAllowedAt);
  const input: AnnouncementInput = {
    kind, note,
    ...(inviting ? { faculty, className, onlyMissingSessions: onlyMissing } : {}),
  };

  async function run(operation: () => Promise<void>) {
    setBusy(true);
    setFailure("");
    try {
      await operation();
    } catch (problem) {
      setFailure(problemText(problem));
    } finally {
      setBusy(false);
    }
  }

  function showPreview(event: FormEvent) {
    event.preventDefault();
    void run(async () => setPreview(await api(path + "/preview", session, "POST", input)));
  }

  function send() {
    void run(async () => {
      const sent = await api<Announcement>(path, session, "POST", input);
      onSent(`Đã gửi thông báo tới ${sent.recipientCount} sinh viên.`);
    });
  }

  return (
    <dialog className="feedback-dialog announcement-dialog" ref={modal} aria-labelledby="announcement-title" onCancel={onClose}>
      <h2 id="announcement-title">Gửi thông báo</h2>
      {error && <p className="error" role="alert">{error}</p>}
      {!overview && !error && <p role="status">Đang tải…</p>}
      {overview && (
        <p className="cell-sub">
          {overview.remaining === 0
            ? `Đợt này đã gửi đủ ${overview.maxPerActivity} thông báo.`
            : overview.nextAllowedAt
              ? `Gửi tiếp được từ ${time(overview.nextAllowedAt)}.`
              : `Còn ${overview.remaining}/${overview.maxPerActivity} lần gửi, mỗi lần cách nhau ít nhất ${overview.minHoursBetween} giờ.`}
        </p>
      )}
      {overview && !blocked && !preview && (
        <form className="announcement-form" onSubmit={showPreview}>
          <fieldset>
            <legend>Người nhận</legend>
            {(Object.keys(kinds) as (keyof typeof kinds)[]).map((value) => (
              <label className="announcement-choice" key={value}>
                <input type="radio" name="kind" value={value} checked={kind === value}
                  disabled={busy || (value === "Invitation" && Boolean(overview.invitationBlock))}
                  onChange={() => setChosenKind(value)} />
                <span>
                  <strong>{kinds[value]}</strong>
                  <small>
                    {value === "Participants"
                      ? "Sinh viên đang có suất trong đợt."
                      : overview.invitationBlock ?? "Sinh viên đủ điều kiện và chưa đăng ký."}
                  </small>
                </span>
              </label>
            ))}
          </fieldset>
          {inviting && (
            <>
              <div className="field">
                <label htmlFor="announcement-faculty">Khoa</label>
                <select id="announcement-faculty" value={faculty} disabled={busy || Boolean(activity.eligibleFaculty)}
                  onChange={(event) => { setFaculty(event.target.value); setClassName(""); }}>
                  <option value="">Mọi khoa</option>
                  {activity.eligibleFaculty && <option>{activity.eligibleFaculty}</option>}
                  {!activity.eligibleFaculty && faculties?.map((item) => <option key={item.id}>{item.name}</option>)}
                </select>
              </div>
              <div className="field">
                <label htmlFor="announcement-class">Lớp</label>
                <select id="announcement-class" value={className}
                  disabled={busy || !faculty || Boolean(activity.eligibleClassName)}
                  onChange={(event) => setClassName(event.target.value)}>
                  <option value="">{faculty ? "Mọi lớp trong khoa" : "Chọn khoa trước"}</option>
                  {activity.eligibleClassName && <option>{activity.eligibleClassName}</option>}
                  {!activity.eligibleClassName && classes
                    ?.filter((item) => item.facultyName.toLowerCase() === faculty.toLowerCase())
                    .map((item) => <option key={item.id}>{item.name}</option>)}
                </select>
              </div>
              {overview.canFilterMissingSessions && (
                <label className="inline-check announcement-choice">
                  <input type="checkbox" checked={onlyMissing} disabled={busy}
                    onChange={(event) => setOnlyMissing(event.target.checked)} />
                  <span>Chỉ gửi cho người còn thiếu buổi</span>
                </label>
              )}
            </>
          )}
          <div className="field">
            <label htmlFor="announcement-note">Lời nhắn thêm (tùy chọn)</label>
            <textarea id="announcement-note" rows={3} maxLength={300} value={note} disabled={busy}
              placeholder="vd. Nhớ mang găng tay" onChange={(event) => setNote(event.target.value)} />
            <small>Tên đợt, giờ và địa điểm được điền sẵn.</small>
          </div>
          {failure && <p className="error" role="alert">{failure}</p>}
          <div className="row between">
            <Button type="button" variant="outline" onClick={onClose}>Đóng</Button>
            <Button disabled={busy}>{busy ? "Đang kiểm tra…" : "Xem trước"}</Button>
          </div>
        </form>
      )}
      {preview && (
        <section className="announcement-form" aria-label="Xem trước thông báo">
          <p>
            <strong>{preview.recipientCount > 0
              ? `Sẽ gửi tới ${preview.recipientCount} sinh viên.`
              : "Không có sinh viên nào phù hợp."}</strong>
          </p>
          <div className="note-box announcement-message">
            <strong>{preview.title}</strong>
            <p>{preview.message}</p>
          </div>
          {failure && <p className="error" role="alert">{failure}</p>}
          <div className="row between">
            <Button type="button" variant="outline" disabled={busy}
              onClick={() => { setPreview(null); setFailure(""); }}>Quay lại sửa</Button>
            <Button type="button" disabled={busy || preview.recipientCount === 0} onClick={send}>
              {busy ? "Đang gửi…" : "Gửi thông báo"}
            </Button>
          </div>
        </section>
      )}
      {overview && !preview && overview.items.length > 0 && (
        <section className="announcement-history" aria-label="Thông báo đã gửi">
          <h3>Đã gửi</h3>
          <ul>
            {overview.items.map((item) => (
              <li key={item.id}>
                <strong>{kinds[item.kind]} · {item.recipientCount} sinh viên</strong>
                <small>
                  {time(item.sentAt)} · {item.sentByName}
                  {item.className ? ` · Lớp ${item.className}` : item.faculty ? ` · Khoa ${item.faculty}` : ""}
                  {item.onlyMissingSessions ? " · Người còn thiếu buổi" : ""}
                </small>
                {item.note && <p>{item.note}</p>}
              </li>
            ))}
          </ul>
        </section>
      )}
      {(!overview || blocked) && (
        <div className="row"><Button type="button" variant="outline" onClick={onClose}>Đóng</Button></div>
      )}
    </dialog>
  );
}
