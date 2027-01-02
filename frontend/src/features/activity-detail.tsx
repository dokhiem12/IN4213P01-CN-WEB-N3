"use client";

import { activityTitle, activityLocation, activityDescription } from "@/lib/display-labels";
import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { useState } from "react";
import { Briefcase, Bell, CalendarDays, Clock, Copy, MapPin, Users, Lock, Trash2 } from "lucide-react";
import { BackLink } from "@/components/ui/back-link";
import { Button } from "@/components/ui/button";
import { PageHeading } from "@/components/ui/page-heading";
import { RosterAssignment } from "@/features/roster-assignment";
import { ActivityCancellation } from "@/features/activity-cancellation";
import { AnnouncementDialog, inviteEligibleStudents } from "@/features/activity-announcement";
import { registrationPrompt } from "@/lib/registration";
import { useData } from "@/lib/use-data";
import {
  api,
  ApiError,
  enrollmentModes,
  genderEligibilities,
  laborCreditLabel,
  labels,
  time,
  weatherConditions,
  workCategories,
  workIntensities,
  type Session,
  type Activity,
} from "@/lib/api";
import { ActivityBadge, Feedback } from "@/features/portal-shared";

export function ActivityDetail({ session, id }: { session: Session; id: string }) {
  const admin = session.account.role === "Admin";
  const router = useRouter();
  const params = useSearchParams();
  const fromWeek = !admin && params.get("view") === "week";
  const listParams = new URLSearchParams();
  for (const key of ["search", "status", "phase", "page", ...(fromWeek ? ["view", "from"] : [])]) {
    const value = params.get(key);
    if (value) listParams.set(key, value);
  }
  const listHref = (admin ? "/admin/activities" : "/student/activities") + (listParams.size ? "?" + listParams : "");
  const base = admin ? "admin/activities" : "activities";
  const { data, error, reload } = useData<Activity>(base + "/" + id, session);
  const description = data && activityDescription(data.description);
  const [message, setMessage] = useState(""),
    [failure, setFailure] = useState(""),
    [busy, setBusy] = useState(false),
    [announcing, setAnnouncing] = useState(false),
    [notifyOnOpen, setNotifyOnOpen] = useState(false);

  async function deleteDraft() {
    if (busy || !admin || data?.status !== "Draft") return;
    if (!window.confirm(`Xóa đợt nháp “${activityTitle(data.title)}”? Thao tác này không thể hoàn tác.`)) return;
    setBusy(true);
    setFailure("");
    setMessage("");
    try {
      await api<void>(base + "/" + id, session, "DELETE");
      router.replace(listHref);
    } catch (error) {
      setBusy(false);
      setFailure(error instanceof ApiError ? error.message : "Không thể xác nhận việc xóa. Vui lòng tải lại trang để kiểm tra.");
      if (error instanceof ApiError && (error.status === 404 || error.code === "ACTIVITY_NOT_DRAFT")) reload();
    }
  }

  async function action(name: string, creditSessions?: number) {
    if (
      !window.confirm(
        creditSessions !== undefined
          ? `Áp dụng ${creditSessions} buổi cho toàn bộ kết quả đã duyệt của đợt này?`
          : name === "registrations"
          ? registrationPrompt(data)
          : name === "open" && notifyOnOpen
          ? "Mở đăng ký và gửi thông báo cho mọi sinh viên phù hợp?"
          : "Xác nhận thay đổi trạng thái đợt?",
      )
    )
      return;
    setBusy(true);
    setFailure("");
    setMessage("");
    try {
      await api(base + "/" + id + "/" + name, session,
        creditSessions === undefined ? "POST" : "PUT",
        creditSessions === undefined ? undefined : { creditSessions });
      if (name === "open" && notifyOnOpen) {
        const invited = await inviteEligibleStudents(id, session);
        if (invited.failed) setFailure(invited.text);
        else setMessage(invited.text);
        setNotifyOnOpen(false);
      } else setMessage("Đã lưu thành công.");
      reload();
    } catch (error) {
      setFailure((error as Error).message);
    } finally {
      setBusy(false);
    }
  }
  return (
    <>
      <BackLink href={listHref}>
        {fromWeek ? "Về lịch tuần" : "Về danh sách đợt lao động"}
      </BackLink>
      <Feedback error={error} loading={!data} />
      {data && (
        <>
          <PageHeading title={activityTitle(data.title)} icon={Briefcase} actions={
            <ActivityBadge activity={data} availability={!admin} />
          } />
          {data.cancellationReason && (
            <div className="note-box" role="status">
              <strong>{data.cancelledAt ? `Đợt đã hủy lúc ${time(data.cancelledAt)}` : "Đợt đã hủy"}</strong>
              <p>{data.cancellationReason}</p>
            </div>
          )}
          {data.weather && (
            <div className="note-box" role="status">
              <strong>
                {weatherConditions[data.weather]}
                {data.endedEarlyAt ? ": kết thúc sớm lúc " + time(data.endedEarlyAt) : ""}
              </strong>
              <p>Sinh viên có mặt được ghi nhận buổi lao động theo quy định xử lý khi mưa.{data.weatherNote ? " " + data.weatherNote : ""}</p>
            </div>
          )}
          <div className="activity-detail-layout">
            <section className="card activity-detail-body">
              <h2>Thông tin đợt lao động</h2>
              {description && <p className="message">{description}</p>}
              {data.completionCriteria && (
                <>
                  <h3>Tiêu chí hoàn thành</h3>
                  <p className="message">{data.completionCriteria}</p>
                </>
              )}
              <div className="detail-grid">
                {data.workCategory && (
                  <div className="detail-item">
                    <span><Briefcase size={16} aria-hidden="true" /> Loại công việc</span>
                    <strong>{workCategories[data.workCategory]}</strong>
                  </div>
                )}
                {data.workIntensity && (
                  <div className="detail-item">
                    <span><Briefcase size={16} aria-hidden="true" /> Mức độ công việc</span>
                    <strong>{workIntensities[data.workIntensity]}</strong>
                  </div>
                )}
                {data.genderEligibility && (
                  <div className="detail-item">
                    <span><Users size={16} aria-hidden="true" /> Đối tượng giới tính</span>
                    <strong>{genderEligibilities[data.genderEligibility]}</strong>
                  </div>
                )}
                <div className="detail-item">
                  <span><MapPin size={16} aria-hidden="true" /> Địa điểm</span>
                  <strong>{activityLocation(data.location)}</strong>
                </div>
                <div className="detail-item">
                  <span><CalendarDays size={16} aria-hidden="true" /> Bắt đầu</span>
                  <strong>{time(data.startAt)}</strong>
                </div>
                <div className="detail-item">
                  <span><Clock size={16} aria-hidden="true" /> Kết thúc</span>
                  <strong>{time(data.endAt)}</strong>
                </div>
              </div>
            </section>
            <section className="card activity-detail-aside">
              <h2>Thông tin đăng ký</h2>
              <div className="detail-metrics">
                <div><strong>{laborCreditLabel(data.creditSessions)}</strong>{" "}<small>Mức công nhận của đợt</small></div>
                <div><strong>{`${data.remainingSlots} / ${data.capacity}`}</strong>{" "}<small>Chỗ còn lại</small></div>
              </div>
              <p className="detail-registration-count">{`${data.registeredCount} đã đăng ký`}</p>
              {data.enrollmentMode && (
                <p className="detail-registration-count">{enrollmentModes[data.enrollmentMode]}</p>
              )}
              {data.eligibleFaculty && <p className="detail-registration-count">Khoa {data.eligibleFaculty}</p>}
              {data.eligibleClassName && <p className="detail-registration-count">Lớp {data.eligibleClassName}</p>}
              {data.priorityClassName && data.priorityUntil && (
                <p className="detail-registration-count">
                  Ưu tiên lớp {data.priorityClassName} đến {time(data.priorityUntil)}, sau đó mở cho toàn trường
                </p>
              )}
              {data.registrationDeadline && (
                <p className="detail-registration-count">Hạn đăng ký {time(data.registrationDeadline)}</p>
              )}
              {!admin && data.selfCancellationDeadline && data.status === "Open" && (
                <p className="detail-registration-count">
                  {!data.observedAt || new Date(data.selfCancellationDeadline) > new Date(data.observedAt)
                    ? "Có thể tự hủy đến " + time(data.selfCancellationDeadline)
                    : "Đã qua hạn tự hủy: sau khi đăng ký sẽ không thể tự hủy"}
                </p>
              )}
              {admin && data.creditSessions === null && (
                <form className="legacy-session-form" onSubmit={event => {
                  event.preventDefault();
                  const sessions = Number(new FormData(event.currentTarget).get("creditSessions"));
                  void action("session-credit", sessions);
                }}>
                  <div className="field">
                    <label htmlFor="legacy-credit-sessions">Số buổi công nhận</label>
                    <input id="legacy-credit-sessions" name="creditSessions" type="number"
                      required min={1} max={2147483647} step={1} disabled={busy}
                      aria-describedby="legacy-credit-hint" />
                    <small id="legacy-credit-hint">Mức này áp dụng cả cho kết quả đã duyệt của đợt.</small>
                  </div>
                  <Button disabled={busy}>Cài số buổi</Button>
                </form>
              )}
              <div className="row detail-actions">
                {admin ? (
                  <>
                    {data.status !== "Draft" && <Link
                      className="btn primary"
                      href={"/admin/activities/" + id + "/registrations"}
                    >
                      Điểm danh & kết quả
                    </Link>}
                    <Link className="btn" href={"/admin/activities/new?clone=" + id}>
                      <Copy size={15} aria-hidden="true" />
                      Nhân bản
                    </Link>
                    {data.status !== "Cancelled" && data.status !== "Completed" && (
                      <Link className="btn" href={"/admin/activities/" + id + "/edit"}>
                        Sửa thông tin
                      </Link>
                    )}
                    {data.status === "Draft" || data.status === "Closed" ? (
                      <Button variant="outline" disabled={busy} onClick={() => action("open")}>
                        Mở đăng ký
                      </Button>
                    ) : null}
                    {(data.phase === "Open" || data.phase === "RosterLocked") && (
                      <Button variant="outline" disabled={busy} onClick={() => setAnnouncing(true)}>
                        <Bell size={15} aria-hidden="true" />
                        Gửi thông báo
                      </Button>
                    )}
                    {(data.status === "Draft" || data.phase === "RosterLocked") && data.enrollmentMode !== "Assigned" && (
                      <label className="inline-check announcement-choice open-and-notify">
                        <input type="checkbox" checked={notifyOnOpen} disabled={busy}
                          onChange={(event) => setNotifyOnOpen(event.target.checked)} />
                        <span>Báo cho sinh viên phù hợp khi mở đăng ký</span>
                      </label>
                    )}
                    {data.status === "Draft" && (
                      <Button type="button" variant="outline" className="delete-draft" disabled={busy} onClick={deleteDraft}>
                        <Trash2 size={16} aria-hidden="true" />
                        Xóa đợt nháp
                      </Button>
                    )}
                    {data.status === "Open" && (
                      <Button variant="outline" disabled={busy} onClick={() => action("close")}>
                        Đóng đăng ký
                      </Button>
                    )}
                    {(data.status === "Closed" || data.phase === "AwaitingResults") && data.status !== "Completed" && (
                      <Button variant="outline" disabled={busy} onClick={() => action("complete")}>
                        Hoàn tất đợt
                      </Button>
                    )}
                  </>
                ) : (
                  <>
                    <Button
                      disabled={busy || !!data.registrationBlockCode}
                      onClick={() => action("registrations")}
                    >
                      {data.registrationBlockCode && <Lock size={16} aria-hidden="true" />}
                      {data.registrationBlockCode
                        ? labels[data.registrationBlockCode]
                        : "Đăng ký tham gia"}
                    </Button>
                    {(data.registrationBlockCode === "GENDER_PROFILE_MISSING" ||
                      data.registrationBlockCode === "GENDER_NOT_ELIGIBLE") && (
                      <p className="activity-lock-note" role="note">
                        <Lock size={14} aria-hidden="true" />
                        <span>
                          {data.registrationBlockCode === "GENDER_PROFILE_MISSING"
                            ? "Hồ sơ của bạn chưa có thông tin giới tính. Vui lòng liên hệ Admin để cập nhật hồ sơ."
                            : data.genderEligibility === "MaleOnly"
                              ? "Đợt lao động này chỉ dành cho sinh viên nam."
                              : "Đợt lao động này chỉ dành cho sinh viên nữ."}
                        </span>
                      </p>
                    )}
                  </>
                )}
              </div>
              {failure && (
                <p role="alert" className="error">
                  {failure}
                </p>
              )}
              {message && (
                <p role="status" className="success">
                  {message}
                </p>
              )}
            </section>
          </div>
          {announcing && (
            <AnnouncementDialog session={session} activity={data} onClose={() => setAnnouncing(false)}
              onSent={(text) => { setAnnouncing(false); setFailure(""); setMessage(text); }} />
          )}
          {admin && data.canAssign && <RosterAssignment activityId={id} session={session} onAssigned={reload} />}
          {admin && data.canCancel && <ActivityCancellation activityId={id} session={session} onCancelled={reload} />}
        </>
      )}
    </>
  );
}
