"use client";

import { activityTitle, activityLocation, studentName } from "@/lib/display-labels";
import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { useState } from "react";
import { Briefcase, CalendarDays, ClipboardList, MapPin, QrCode, ScanLine, Star } from "lucide-react";
import { BackLink } from "@/components/ui/back-link";
import { Button } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeading } from "@/components/ui/page-heading";
import { CorrectionDialog } from "@/features/corrections";
import { ParticipationReview, ReviewDialog } from "@/features/feedback";
import { ParticipationActions, type ParticipationAction } from "@/features/participation-actions";
import { AdminQrModal, StudentQrScannerModal } from "@/features/qr-attendance";
import { WeatherAction, WeatherUndo, WorkAreaPanel } from "@/features/field-operations";
import { useData } from "@/lib/use-data";
import {
  api,
  laborCreditLabel,
  labels,
  activityTime,
  time,
  weatherConditions,
  type Session,
  type Page,
  type Activity,
  type History,
  type LocationCheckStatus,
} from "@/lib/api";
import { Feedback, Pagination } from "@/features/portal-shared";

const historyViews = [
  ["Credited", "Buổi đã công nhận"],
  ["Participations", "Đợt đã đăng ký (không gồm lượt hủy)"],
  ["Completed", "Đã hoàn thành"],
  ["Upcoming", "Sắp tham gia"],
];

export function Registrations({
  session,
  activityId,
}: {
  session: Session;
  activityId?: string;
}) {
  const params = useSearchParams();
  const view = !activityId && historyViews.find(([value]) => value === params.get("view"))?.[0];
  const [page, setPage] = useState(1),
    [failure, setFailure] = useState(""),
    [message, setMessage] = useState(""),
    [busy, setBusy] = useState(false),
    [selected, setSelected] = useState<string[]>([]),
    [lateOnly, setLateOnly] = useState(false);
  const [review, setReview] = useState<History | null>(null);
  const [qrOpen, setQrOpen] = useState(false);
  const [correcting, setCorrecting] = useState<History | null>(null);
  const [scannerOpen, setScannerOpen] = useState(false);
  const base = "admin/activities/" + activityId + "/registrations";
  const { data, error, reload } = useData<Page<History>>(
    (activityId ? base : "students/me/registrations") + "?page=" + page + (activityId && lateOnly ? "&late=true" : "") + (view ? "&view=" + view : ""),
    session,
  );
  const activityResponse = useData<Activity>(activityId ? "admin/activities/" + activityId : null, session);
  const activity = activityResponse.data;
  // Phase is derived on the server clock, so the UI agrees with what the API will accept.
  const started = activity?.phase === "InProgress" || activity?.phase === "AwaitingResults";
  const ended = activity?.phase === "AwaitingResults";
  const locked = !activity || activity.status === "Draft" || activity.status === "Completed" || activity.status === "Cancelled";
  const showActions = Boolean(activityId || data?.items.some((item) => item.cancellationDeadline));
  const activeCodes = new Set(data?.items.filter((item) => item.status !== "Cancelled").map((item) => item.studentCode));
  const selectable = (item: History) => item.status === "Registered";
  const areas = [...new Set(data?.items.filter((item) => item.workArea && item.status !== "Cancelled")
    .map((item) => item.workArea as string))].sort();
  const toggle = (id: string) => setSelected((current) =>
    current.includes(id) ? current.filter((value) => value !== id) : [...current, id]);
  const fieldDone = (text: string) => {
    setFailure("");
    setMessage(text);
    setSelected([]);
    reload();
    activityResponse.reload();
  };
  const fieldError = (text: string) => {
    setMessage("");
    setFailure(text);
  };
  const prompts: Partial<Record<ParticipationAction["path"], string>> = {
    "attendance/reset": "Hủy lượt điểm danh này? Thao tác chỉ áp dụng khi chưa công nhận kết quả.",
    remove: "Loại sinh viên khỏi đợt và trả suất? Sinh viên sẽ không thể tự đăng ký lại đợt này.",
  };
  async function update(id: string, action: ParticipationAction) {
    if (action.path === "confirm" && !window.confirm(
      action.body ? "Lưu số buổi được công nhận và lý do?" : "Xác nhận công nhận đủ mức buổi của đợt?",
    )) return;
    const prompt = prompts[action.path];
    if (prompt && !window.confirm(prompt)) return;
    setBusy(true);
    setFailure("");
    setMessage("");
    try {
      await api(
        base + "/" + id + "/" + action.path,
        session,
        action.path === "attendance" || action.path === "attendance/visit" ? "PUT" : "POST",
        action.body,
      );
      reload();
    } catch (error) {
      setFailure((error as Error).message);
    } finally {
      setBusy(false);
    }
  }
  // Activity-level actions on the roster; the backend re-checks every precondition.
  async function activityAction<T>(path: string, prompt: string, describe: (result: T) => string) {
    if (!window.confirm(prompt)) return;
    setBusy(true);
    setFailure("");
    setMessage("");
    try {
      const result = await api<T>("admin/activities/" + activityId + "/" + path, session, "POST");
      setMessage(describe(result));
      reload();
      activityResponse.reload();
    } catch (error) {
      setFailure((error as Error).message);
    } finally {
      setBusy(false);
    }
  }
  const markUnrecordedAbsent = () => activityAction<{ markedCount: number }>("attendance/mark-unrecorded-absent",
    "Ghi vắng cho mọi sinh viên chưa có check-in, check-out hoặc điểm danh? Người đã có ghi nhận được giữ nguyên.",
    (result) => result.markedCount > 0
      ? `Đã ghi vắng ${result.markedCount} sinh viên chưa điểm danh.`
      : "Không còn sinh viên nào chưa điểm danh.");
  const confirmPresent = () => activityAction<{ confirmedCount: number }>("results/confirm-present",
    "Công nhận đủ mức buổi của đợt cho mọi sinh viên có mặt và chưa có kết quả? Trường hợp một phần hoặc 0 buổi hãy xử lý riêng trước.",
    (result) => result.confirmedCount > 0
      ? `Đã công nhận đủ buổi cho ${result.confirmedCount} sinh viên.`
      : "Không còn sinh viên có mặt nào chờ công nhận.");
  async function setLeader(item: History) {
    const isLeader = !item.isAreaLeader;
    if (!window.confirm(isLeader
      ? `Đặt ${item.fullName} phụ trách khu vực "${item.workArea}"? Người phụ trách cũ của khu vực (nếu có) được bỏ.`
      : `Bỏ vai trò phụ trách khu vực của ${item.fullName}?`)) return;
    setBusy(true);
    setFailure("");
    setMessage("");
    try {
      await api(base + "/" + item.id + "/area-leader", session, "PUT", { isLeader });
      setMessage(isLeader ? `Đã đặt ${item.fullName} phụ trách khu vực "${item.workArea}".` : "Đã bỏ vai trò phụ trách khu vực.");
      reload();
    } catch (error) {
      setFailure((error as Error).message);
    } finally {
      setBusy(false);
    }
  }
  const restore = (item: History) => activityAction<unknown>("registrations/" + item.id + "/restore",
    "Khôi phục đăng ký cho sinh viên này? Hệ thống kiểm tra lại sức chứa và lịch.", () => "Đã khôi phục đăng ký.");
  async function cancel(item: History) {
    if (!window.confirm("Hủy đăng ký đợt này và trả suất cho người khác?")) return;
    setBusy(true);
    setFailure("");
    setMessage("");
    try {
      await api("activities/" + item.activityId + "/registrations/" + item.id + "/cancel", session, "POST");
      setMessage("Đã hủy đăng ký và trả suất.");
      reload();
    } catch (error) {
      setFailure((error as Error).message);
      reload();
    } finally {
      setBusy(false);
    }
  }
  return (
    <>
      {activityId && (
        <BackLink href={"/admin/activities/" + activityId}>Về chi tiết đợt lao động</BackLink>
      )}
      <PageHeading
        title={activityId ? "Điểm danh & kết quả" : "Lao động của tôi"}
        description={activityId
          ? "Điểm danh, công nhận kết quả và đánh giá từng sinh viên sau khi hoàn tất đợt."
          : "Theo dõi điểm danh, số buổi được công nhận và đánh giá của cán bộ theo từng đợt."}
        icon={ClipboardList}
        actions={activityId ? (
          started && !locked && (
            <>
              <Button variant="outline" disabled={busy} onClick={() => setQrOpen(true)}>
                <QrCode size={15} strokeWidth={1.75} aria-hidden="true" />
                Mở QR điểm danh
              </Button>
              {ended && (
                <>
                  <Button variant="outline" disabled={busy} onClick={() => void markUnrecordedAbsent()}>
                    Ghi vắng người chưa điểm danh
                  </Button>
                  <Button disabled={busy} onClick={() => void confirmPresent()}>
                    Công nhận đủ cho người có mặt
                  </Button>
                </>
              )}
            </>
          )
        ) : (
          <>
            <Button variant="outline" onClick={() => setScannerOpen(true)}>
              <ScanLine size={15} strokeWidth={1.75} aria-hidden="true" />
              Quét QR điểm danh
            </Button>
            <Link className="btn primary" href="/student/activities">
              <Briefcase size={15} strokeWidth={1.75} aria-hidden="true" />
              Tìm đợt lao động
            </Link>
          </>
        )}
      />
      {!activityId && (
        <div className="filter-card history-filter">
          <label>Hiển thị
            <select value={view || ""} onChange={(event) => {
              const next = event.target.value;
              setPage(1);
              window.history.replaceState(null, "", "/student/registrations" + (next ? "?view=" + next : ""));
            }}>
              <option value="">Tất cả lượt đăng ký</option>
              {historyViews.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
            </select>
          </label>
        </div>
      )}
      {activityId && activity && qrOpen && (
        <AdminQrModal
          session={session}
          activityId={activityId}
          title={activity.title}
          onRefresh={reload}
          onClose={() => setQrOpen(false)}
        />
      )}
      {!activityId && scannerOpen && (
        <StudentQrScannerModal
          session={session}
          onClose={() => setScannerOpen(false)}
          onSuccess={() => reload()}
        />
      )}
      <Feedback error={error || activityResponse.error} loading={!data || Boolean(activityId && !activity)} />
      {activityId && activityResponse.error && (
        <Button variant="outline" onClick={activityResponse.reload}>Tải lại thông tin đợt</Button>
      )}
      {failure && <p className="error" role="alert">{failure}</p>}
      {message && <p className="success" role="status">{message}</p>}
      {review && activity && session.account.role === "Admin" &&
        <ReviewDialog session={session} activity={activity} participant={review} onClose={() => setReview(null)}
        onDone={() => {
          setReview(null);
          setFailure("");
          setMessage("Đã gửi đánh giá cho sinh viên " + review.studentCode + ".");
          reload();
        }} />}
      {activityId && activity?.weather && (
        <p className="note-box" role="status">
          <span>
            Đã ghi nhận {weatherConditions[activity.weather].toLowerCase()}
            {activity.endedEarlyAt ? ", đợt kết thúc sớm lúc " + time(activity.endedEarlyAt) : ""}.
          </span>
          {!locked && <WeatherUndo session={session} activityId={activityId} onDone={fieldDone} onError={fieldError} />}
        </p>
      )}
      {activityId && started && (
        <label className="inline-check">
          <input type="checkbox" checked={lateOnly} onChange={(event) => { setLateOnly(event.target.checked); setPage(1); }} />
          Chỉ hiện sinh viên đến muộn
        </label>
      )}
      {activityId && activity && !locked && data && data.items.length > 0 && (
        <WorkAreaPanel session={session} activityId={activityId} selected={selected} areas={areas}
          started={started} onDone={fieldDone} onError={fieldError} />
      )}
      {activityId && activity && started && !locked && !activity.weather && (
        <WeatherAction session={session} activityId={activityId} onDone={fieldDone} onError={fieldError} />
      )}
      {data && data.items.length === 0 && (
        <EmptyState icon={ClipboardList}>{lateOnly ? "Không có sinh viên đến muộn." : view ? "Chưa có lượt phù hợp với bộ lọc." : "Chưa có đăng ký."}</EmptyState>
      )}
      {data && data.items.length > 0 && (
        <div className="card scroll record-list">
          <table aria-label={activityId ? "Danh sách điểm danh" : "Lịch sử đăng ký"} role="table">
            <thead>
              <tr>
                {activityId && !locked && <th><span className="sr-only">Chọn</span></th>}
                <th>{activityId ? "Sinh viên" : "Đợt lao động"}</th>
                <th>Đăng ký lúc</th>
                <th>Trạng thái</th>
                <th>Điểm danh</th>
                <th>Kết quả công nhận</th>
                {showActions && <th>Thao tác</th>}
              </tr>
            </thead>
            <tbody role="rowgroup">
              {data.items.map((x) => (
                <tr key={x.id} role="row">
                  {activityId && !locked && (
                    <td role="cell" data-label="Chọn">
                      {selectable(x) && (
                        <input type="checkbox" checked={selected.includes(x.id)} onChange={() => toggle(x.id)}
                          aria-label={"Chọn " + (studentName(x.fullName) ?? x.studentCode ?? "sinh viên")} />
                      )}
                    </td>
                  )}
                  <td role="cell" className="record-title">
                    {activityId ? (
                      <>
                        {x.studentId ? (
                          <Link className="cell-title" href={"/admin/students/" + x.studentId}>
                            {studentName(x.fullName)} <span className="cell-sub">{x.studentCode}</span>
                          </Link>
                        ) : <span className="cell-title">{studentName(x.fullName)} · {x.studentCode}</span>}
                        <div className="cell-sub">{x.className}</div>
                      </>
                    ) : (
                      <>
                        <Link
                          className="cell-title"
                          href={"/student/activities/" + x.activityId}
                        >
                          {activityTitle(x.title)}
                        </Link>
                        <div className="cell-meta">
                          <span>
                            <CalendarDays
                              size={13}
                              strokeWidth={1.75}
                              aria-hidden="true"
                            />
                            {activityTime(x.startAt, x.endAt)}
                          </span>
                          <span>
                            <MapPin
                              size={13}
                              strokeWidth={1.75}
                              aria-hidden="true"
                            />
                            {activityLocation(x.location)}
                          </span>
                        </div>
                      </>
                    )}
                  </td>
                  <td role="cell" data-label="Đăng ký lúc" className="num muted-cell">{time(x.registeredAt)}</td>
                  <td role="cell" data-label="Trạng thái">
                    <span
                      className={"badge status-" + x.status.toLowerCase()}
                    >
                      {x.status === "Completed" && x.recognizedSessions === 0 ? "Đã xét kết quả" : labels[x.status]}
                    </span>
                    {x.cancelledAt && <div className="cell-sub">{time(x.cancelledAt)}</div>}
                    {x.isAssigned && <div className="cell-sub">Cán bộ gán</div>}
                    {x.activityCancellationReason && <div className="cell-sub">{x.activityCancellationReason}</div>}
                    {x.removalReason && <div className="cell-sub">Bị loại: {x.removalReason}</div>}
                    {x.workArea && <div className="cell-sub">Khu vực: {x.workArea}</div>}
                    {x.isAreaLeader && (
                      <div className="cell-sub">
                        <span className="badge status-registered">Phụ trách khu vực</span>
                      </div>
                    )}
                  </td>
                  <td role="cell" data-label="Điểm danh">
                    {x.attendance ? (
                      <span
                        className={"badge status-" + x.attendance.toLowerCase()}
                      >
                        {labels[x.attendance]}
                      </span>
                    ) : (
                      <span className="muted-cell">Chưa điểm danh</span>
                    )}
                    {x.checkedInAt && <div className="cell-sub">Check-in {time(x.checkedInAt)}</div>}
                    {x.isLate && (
                      <div className="cell-sub">
                        <span className="badge status-closed">Đến muộn</span>
                      </div>
                    )}
                    <LocationWarningBadge
                      status={x.checkInLocationStatus}
                      distanceMeters={x.checkInDistanceMeters}
                      accuracyMeters={x.checkInAccuracyMeters}
                    />
                    {x.checkedOutAt && <div className="cell-sub">Check-out {time(x.checkedOutAt)}</div>}
                    <LocationWarningBadge
                      status={x.checkOutLocationStatus}
                      distanceMeters={x.checkOutDistanceMeters}
                      accuracyMeters={x.checkOutAccuracyMeters}
                    />
                  </td>
                  <td role="cell" data-label="Kết quả công nhận">
                    {x.recognizedSessions != null ? (
                      <span className="hours-chip accent">
                        {laborCreditLabel(x.recognizedSessions)}
                      </span>
                    ) : (
                      <span className="muted-cell">{x.status === "Absent" ? "0 buổi" : "Chưa công nhận"}</span>
                    )}
                    {x.recognitionReason && <div className="cell-sub">{x.recognitionReason}</div>}
                    {x.review && <ParticipationReview review={x.review} />}
                  </td>
                  {showActions && <td role="cell" data-label="Thao tác" className="record-actions">
                    {activityId && activity && !locked && !started && x.removalReason && !activeCodes.has(x.studentCode) && (
                      <Button variant="outline" className="sm" disabled={busy} onClick={() => void restore(x)}>
                        Khôi phục
                      </Button>
                    )}
                    {activityId && activity && !locked && x.workArea && x.status !== "Cancelled" && (
                      <Button variant="outline" className="sm" disabled={busy} onClick={() => void setLeader(x)}>
                        {x.isAreaLeader ? "Bỏ phụ trách" : "Đặt phụ trách"}
                      </Button>
                    )}
                    {activityId && activity && !locked && x.status !== "Cancelled" && (
                      <ParticipationActions record={x} busy={busy} started={started}
                        update={(action) => update(x.id, action)} />
                    )}
                    {activityId && activity?.status === "Completed" && activity.creditSessions != null &&
                      (x.status === "Completed" || x.status === "Absent") && (
                      <Button variant="outline" className="sm" onClick={() => setCorrecting(x)}>
                        Lập phiếu điều chỉnh
                      </Button>
                    )}
                    {activityId && activity && session.account.role === "Admin" && x.canReview && (
                      <Button variant="outline" className="sm" onClick={() => setReview(x)}>
                        <Star size={15} aria-hidden="true" /> Đánh giá
                      </Button>
                    )}
                    {!activityId && x.cancellationDeadline && (
                      <div>
                        {x.canCancel && (
                          <Button variant="outline" className="sm" disabled={busy} onClick={() => cancel(x)}>
                            Tự hủy
                          </Button>
                        )}
                        <div className="cell-sub">
                          {x.canCancel ? "Hạn tự hủy " + time(x.cancellationDeadline) : "Đã hết hạn tự hủy"}
                        </div>
                      </div>
                    )}
                  </td>}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {data && (page > 1 || data.hasMore) && (
        <Pagination page={page} hasMore={data.hasMore} onChange={setPage} />
      )}
      {correcting && activityId && activity?.creditSessions != null && (
        <CorrectionDialog session={session} activityId={activityId} registrationId={correcting.id}
          studentLabel={correcting.studentCode + " · " + correcting.fullName} maxSessions={activity.creditSessions}
          onClose={() => setCorrecting(null)}
          onSaved={() => { setCorrecting(null); fieldDone("Đã gửi phiếu, chờ cán bộ khác duyệt."); }} />
      )}
    </>
  );
}
function LocationWarningBadge({
  status,
  distanceMeters,
  accuracyMeters,
}: {
  status?: LocationCheckStatus | null;
  distanceMeters?: number | null;
  accuracyMeters?: number | null;
}) {
  if (!status || status === "NotConfigured") return null;
  const dist = distanceMeters != null ? Math.round(distanceMeters) : null;
  const acc = accuracyMeters != null ? Math.round(accuracyMeters) : null;
  if (status === "OutOfRange") {
    return (
      <div className="cell-sub">
        <span className="badge status-closed">
          Ngoài vùng{dist != null ? ` (cách ${dist}m${acc != null ? `, ±${acc}m` : ""})` : ""}
        </span>
      </div>
    );
  }
  if (status === "Unavailable") {
    return (
      <div className="cell-sub">
        <span className="badge status-draft">Không có GPS</span>
      </div>
    );
  }
  return (
    <div className="cell-sub">
      <span className="badge status-registered">
        Đúng vị trí{dist != null ? ` (cách ${dist}m)` : ""}
      </span>
    </div>
  );
}
