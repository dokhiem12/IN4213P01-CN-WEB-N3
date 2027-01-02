"use client";

import Link from "next/link";
import { useEffect, useRef, useState, type FormEvent } from "react";
import { MessagesSquare, Reply, RotateCw, Send, Star } from "lucide-react";
import { Button } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeading } from "@/components/ui/page-heading";
import { api, ApiError, time, type Activity, type History, type Page, type Session } from "@/lib/api";
import { activityTitle, studentName } from "@/lib/display-labels";
import { useData } from "@/lib/use-data";

type FeedbackItem = {
  id: string;
  studentId?: string;
  studentCode: string;
  fullName: string;
  activityId: string | null;
  activityTitle: string | null;
  rating: number | null;
  message: string | null;
  submittedAt: string;
  reply: string | null;
  repliedAt: string | null;
};

const ratings = ["Cần cải thiện", "Còn hạn chế", "Đạt yêu cầu", "Tốt", "Rất tốt"];
const mine = "students/me/feedback";
const inbox = "admin/feedback";

type EditorProps = {
  session: Session;
  onDone: (created?: FeedbackItem) => void;
  onClose?: () => void;
} & ({ mode: "review"; activityId: string; registrationId: string } | { mode: "reply"; id: string } | { mode: "suggest" });

function FeedbackEditor(props: EditorProps) {
  const [rating, setRating] = useState(0);
  const [text, setText] = useState("");
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const review = props.mode === "review";
  const reply = props.mode === "reply";
  const action = review ? "Gửi đánh giá" : reply ? "Gửi phản hồi" : "Gửi góp ý";

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (busy) return;
    const message = text.trim();
    if (review && !rating) return setError("Vui lòng chọn số sao.");
    if (!review && !message) return setError("Vui lòng nhập nội dung.");
    if (reply && !window.confirm("Gửi phản hồi này cho sinh viên? Sau khi gửi, bạn không thể sửa nội dung.")) return;
    setBusy(true);
    setError("");
    try {
      const path = review ? "admin/activities/" + props.activityId + "/registrations/" + props.registrationId + "/review"
        : reply ? inbox + "/" + props.id + "/reply" : mine;
      const body = reply ? { reply: message } : review
        ? { rating, comment: message || null }
        : { message };
      const created = props.mode === "suggest"
        ? await api<FeedbackItem>(path, props.session, "POST", body)
        : (await api(path, props.session, "POST", body), undefined);
      setText("");
      props.onDone(created);
    } catch (failure) {
      setError(failure instanceof ApiError
        ? Object.values(failure.fieldErrors).flat()[0] ?? failure.message
        : "Chưa gửi được. Vui lòng kiểm tra kết nối và thử lại.");
    } finally {
      setBusy(false);
    }
  }

  return (
    <form onSubmit={submit} className="feedback-editor">
      {review && <fieldset disabled={busy}>
        <legend>Mức độ hoàn thành công việc của sinh viên</legend>
        <div className="row feedback-stars">
          {ratings.map((description, index) => (
            <label key={description} title={description}>
              <input type="radio" name="rating" value={index + 1} checked={rating === index + 1}
                aria-label={index + 1 + " sao"} onChange={() => { setRating(index + 1); setError(""); }} />
              <Star size={30} aria-hidden="true" fill={rating > index ? "currentColor" : "none"} />
            </label>
          ))}
        </div>
        <span aria-live="polite">{ratings[rating - 1] ?? "Chọn từ 1 đến 5 sao"}</span>
      </fieldset>}
      <label>
        <span className="row between">
          {review ? "Nhận xét (tùy chọn)" : reply ? "Nội dung phản hồi" : "Nội dung góp ý"}
          <small aria-hidden="true">{text.length}/1000</small>
        </span>
        <textarea value={text} maxLength={1000} rows={3} disabled={busy} required={!review}
          onChange={event => { setText(event.target.value); setError(""); }}
          placeholder={review ? "Nhận xét về tinh thần trách nhiệm, kết quả và điểm cần cải thiện…" : reply
            ? "Trả lời trực tiếp cho sinh viên…" : "Bạn muốn cải thiện điều gì trong quy trình lao động hoặc trên trang web?"} />
      </label>
      {error && <p className="error" role="alert">{error}</p>}
      <div className="row feedback-actions">
        {props.onClose && <Button type="button" variant="outline" disabled={busy} onClick={props.onClose}>Hủy</Button>}
        <Button type="submit" disabled={busy}>
          <Send size={15} aria-hidden="true" /> {busy ? "Đang gửi…" : action}
        </Button>
      </div>
    </form>
  );
}

export function ReviewDialog({ session, activity, participant, onClose, onDone }: {
  session: Session; activity: Activity; participant: History; onClose: () => void; onDone: () => void;
}) {
  const ref = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    const dialog = ref.current!;
    dialog.showModal();
    return () => dialog.close();
  }, []);
  return (
    <dialog ref={ref} className="feedback-dialog" aria-labelledby="review-title" onCancel={onClose}>
      <h2 id="review-title">Đánh giá sinh viên</h2>
      <p><strong>{studentName(participant.fullName)} · {participant.studentCode}</strong></p>
      <p>{activityTitle(activity.title)}</p>
      <p className="feedback-meta">Sinh viên sẽ thấy đánh giá này. Sau khi gửi, bạn không thể sửa. Số buổi đã công nhận vẫn giữ nguyên.</p>
      <FeedbackEditor mode="review" session={session} activityId={activity.id} registrationId={participant.id}
        onClose={onClose} onDone={onDone} />
    </dialog>
  );
}

export function ParticipationReview({ review }: { review: NonNullable<History["review"]> }) {
  return (
    <div className="participation-review">
      <div className="cell-sub">Đánh giá của cán bộ</div>
      <span className="feedback-rating">
        <Star size={15} fill="currentColor" aria-hidden="true" /> {review.rating}/5 · {ratings[review.rating - 1]}
      </span>
      {review.comment && <p className="feedback-text">{review.comment}</p>}
      <div className="feedback-meta">{time(review.reviewedAt)}</div>
    </div>
  );
}

export function FeedbackPanel({ session }: { session: Session }) {
  const admin = session.account.role === "Admin";
  const [page, setPage] = useState(1);
  const [filter, setFilter] = useState("");
  const [responding, setResponding] = useState<string | null>(null);
  const [success, setSuccess] = useState("");
  const [optimisticItems, setOptimisticItems] = useState<FeedbackItem[]>([]);
  const path = (admin ? inbox : mine) + "?page=" + page + (filter ? "&replied=" + filter : "");
  const { data, error, reloading, reload } = useData<Page<FeedbackItem>>(path, session);

  function changePage(value: number, status = filter) {
    setPage(value);
    setFilter(status);
    setResponding(null);
    setSuccess("");
  }

  function sent(created?: FeedbackItem) {
    if (!admin) {
      if (created) {
        setOptimisticItems((prev) => [created, ...prev.filter((item) => item.id !== created.id)]);
      }
      setPage(1);
      setFilter("");
    } else if (filter === "false" && page > 1 && data?.items.length === 1) {
      setPage(page - 1);
    }
    setResponding(null);
    setSuccess(admin ? "Đã gửi phản hồi cho sinh viên." : "Đã gửi góp ý đến cán bộ phụ trách.");
    reload();
  }

  const serverItems = data?.items ?? [];
  const mergedItems = !admin && page === 1 && !filter
    ? [
      ...optimisticItems.filter((item) => !serverItems.some((existing) => existing.id === item.id)),
      ...serverItems,
    ]
    : serverItems;

  return (
    <>
      <PageHeading title="Góp ý & phản hồi" icon={MessagesSquare}
        description={admin ? "Tiếp nhận góp ý và trả lời riêng cho sinh viên."
          : "Chỉ bạn và cán bộ phụ trách xem được nội dung. Cán bộ sẽ thấy họ tên và mã sinh viên của bạn."}
        actions={<Button variant="outline" onClick={reload}><RotateCw size={15} /> Tải lại</Button>} />
      <div className={admin ? "" : "feedback-layout"}>
        {!admin && <section className="card feedback-compose">
          <h2>Góp ý chung</h2>
          <FeedbackEditor mode="suggest" session={session} onDone={sent} />
          <p className="feedback-hint">Xem đánh giá của cán bộ theo từng đợt trong <Link href="/student/registrations">Lao động của tôi</Link>.</p>
        </section>}
        <section className="feedback-list">
          <div className="row between feedback-toolbar">
            <h2>{admin ? "Ý kiến sinh viên" : "Ý kiến đã gửi"}</h2>
            <select aria-label="Trạng thái phản hồi" value={filter} onChange={e => changePage(1, e.target.value)}>
              <option value="">Tất cả trạng thái</option>
              <option value="false">Chờ phản hồi</option>
              <option value="true">Đã phản hồi</option>
            </select>
          </div>
          {success && <p className="success" role="status">{success}</p>}
          {error ? <p className="error" role="alert">{error}</p>
            : (!data && mergedItems.length === 0) || (reloading && mergedItems.length === 0)
              ? <p role="status">Đang tải ý kiến…</p>
              : !mergedItems.length ? <EmptyState icon={MessagesSquare}>
                {filter ? "Không có ý kiến ở trạng thái này." : admin ? "Chưa có ý kiến từ sinh viên." : "Bạn chưa gửi góp ý nào."}
              </EmptyState> : mergedItems.map(item => (
              <article className="card feedback-item" key={item.id}>
                <div className="row between">
                  <span className="feedback-meta">{admin && <strong>{item.studentId
                    ? <Link className="cell-title" href={"/admin/students/" + item.studentId}>{studentName(item.fullName)} · {item.studentCode}</Link>
                    : <>{studentName(item.fullName)} · {item.studentCode}</>} · </strong>}{time(item.submittedAt)}</span>
                  <span className={"badge " + (item.reply ? "status-completed" : "status-closed")}>
                    {item.reply ? "Đã phản hồi" : "Chờ phản hồi"}
                  </span>
                </div>
                <h3>{item.activityId && item.activityTitle
                  ? <Link href={(admin ? "/admin" : "/student") + "/activities/" + item.activityId}>{activityTitle(item.activityTitle)}</Link>
                  : "Góp ý chung"}</h3>
                {item.rating && <span className="feedback-rating"><Star size={16} fill="currentColor" aria-hidden="true" />
                  Ý kiến cũ của sinh viên · {item.rating}/5</span>}
                {item.message && <p className="feedback-text">{item.message}</p>}
                {item.reply && item.repliedAt ? <div className="feedback-reply">
                  <strong>Phản hồi của cán bộ</strong> <span className="feedback-meta">· {time(item.repliedAt)}</span>
                  <p className="feedback-text">{item.reply}</p>
                </div> : admin && (responding === item.id
                  ? <FeedbackEditor session={session} mode="reply" id={item.id} onDone={sent} onClose={() => setResponding(null)} />
                  : <Button variant="outline" className="sm" onClick={() => setResponding(item.id)}>
                    <Reply size={15} /> Phản hồi
                  </Button>)}
              </article>
            ))}
          {(page > 1 || data?.hasMore) && <div className="pagination">
            <Button variant="outline" disabled={page === 1} onClick={() => changePage(page - 1)}>Trang trước</Button>
            <span>Trang {page}</span>
            <Button variant="outline" disabled={!data?.hasMore} onClick={() => changePage(page + 1)}>Trang sau</Button>
          </div>}
        </section>
      </div>
    </>
  );
}
