"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { useEffect, useRef, useState, type FormEvent } from "react";
import { ArrowRight, ChevronLeft, ChevronRight, Megaphone, Pin } from "lucide-react";
import { BackLink } from "@/components/ui/back-link";
import { Button } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeading } from "@/components/ui/page-heading";
import { api, ApiError, type AdminNotice, type Notice, type Page, type Session } from "@/lib/api";
import { useData } from "@/lib/use-data";

const previewCount = 3;

/** Today in Vietnam as yyyy-MM-dd, optionally shifted by whole days. */
function vietnamDay(days = 0) {
  const day = new Date(Date.now() + 7 * 3_600_000);
  day.setUTCDate(day.getUTCDate() + days);
  return day.toISOString().slice(0, 10);
}

/** Accepts a plain day or an instant; the year appears only when it is not the current one. */
function shortDate(value: string) {
  const day = value.length === 10 ? value : new Date(Date.parse(value) + 7 * 3_600_000).toISOString().slice(0, 10);
  const [year, month, date] = day.split("-");
  return `${date}/${month}` + (year === vietnamDay().slice(0, 4) ? "" : "/" + year);
}

function PinnedTag() {
  return <span className="notice-pin"><Pin size={13} aria-hidden="true" /> Ghim</span>;
}

function NoticeItem({ item, selected }: { item: Notice; selected?: boolean }) {
  const card = useRef<HTMLLIElement>(null);
  useEffect(() => {
    if (!selected) return;
    card.current?.focus({ preventScroll: true });
    card.current?.scrollIntoView({ block: "center" });
  }, [selected]);
  return (
    <li ref={card} tabIndex={selected ? -1 : undefined} aria-current={selected || undefined} className={item.isPinned ? "pinned" : undefined}>
      {item.isPinned && <PinnedTag />}
      <h3>{item.title}</h3>
      <p>{item.content}</p>
      <small>Đăng {shortDate(item.publishedAt)} · Hết hạn {shortDate(item.expiresOn)}</small>
    </li>
  );
}

function NoticeCards({ items, selectedId }: { items: Notice[]; selectedId?: string | null }) {
  return <ul className="notice-cards">{items.map((item) => <NoticeItem key={item.id} item={item} selected={selectedId === item.id} />)}</ul>;
}

/** One row of notices that moves one card at a time; the arrows appear only when some cards are out of view. */
function NoticeSlider({ items }: { items: Notice[] }) {
  const track = useRef<HTMLUListElement>(null);
  const [edges, setEdges] = useState({ start: true, end: true });
  useEffect(() => {
    const list = track.current!;
    const update = () => setEdges({
      start: list.scrollLeft < 2,
      end: list.scrollLeft + list.clientWidth > list.scrollWidth - 2,
    });
    const observer = new ResizeObserver(update);
    observer.observe(list);
    list.addEventListener("scroll", update, { passive: true });
    return () => {
      observer.disconnect();
      list.removeEventListener("scroll", update);
    };
  }, [items]);

  function move(direction: 1 | -1) {
    const list = track.current!;
    const gap = parseFloat(getComputedStyle(list).columnGap) || 0;
    list.scrollBy({ left: direction * (list.firstElementChild!.getBoundingClientRect().width + gap) });
  }

  const scrollable = !edges.start || !edges.end;
  // aria-disabled keeps keyboard focus on the arrow when it reaches the last card.
  return (
    <div className={"notice-slider" + (scrollable ? " scrollable" : "")}>
      {scrollable && (
        <button type="button" aria-label="Thông báo trước" aria-disabled={edges.start} onClick={() => move(-1)}>
          <ChevronLeft size={22} aria-hidden="true" />
        </button>
      )}
      <ul ref={track} className="notice-cards notice-track">
        {items.map((item) => <NoticeItem key={item.id} item={item} />)}
      </ul>
      {scrollable && (
        <button type="button" aria-label="Thông báo tiếp theo" aria-disabled={edges.end} onClick={() => move(1)}>
          <ChevronRight size={22} aria-hidden="true" />
        </button>
      )}
    </div>
  );
}

function Pages({ page, hasMore, onChange }: { page: number; hasMore?: boolean; onChange: (page: number) => void }) {
  if (page === 1 && !hasMore) return null;
  return (
    <div className="pagination">
      <Button variant="outline" disabled={page === 1} onClick={() => onChange(page - 1)}>Trang trước</Button>
      <span>Trang {page}</span>
      <Button variant="outline" disabled={!hasMore} onClick={() => onChange(page + 1)}>Trang sau</Button>
    </div>
  );
}

/** Homepage section. Notices are public, so it loads without a session. */
export function PublicNotices() {
  const [expanded, setExpanded] = useState(false);
  const [page, setPage] = useState(1);
  const { data, error } = useData<Page<Notice>>("notices?page=" + page, null);
  // The login dialog shares this page, so an unexpected answer must only affect this section.
  const items = Array.isArray(data?.items) ? data.items : null;
  return (
    <section id="thong-bao" className="welcome-wrap" aria-labelledby="public-notices-heading">
      <div className="notice-heading">
        <h2 id="public-notices-heading">Thông báo chung</h2>
        {(expanded || Boolean(items?.length)) && (
          <button type="button" className="panel-link" aria-expanded={expanded}
            onClick={() => { setExpanded(!expanded); setPage(1); }}>
            {expanded ? "Thu gọn" : <>Xem tất cả <ArrowRight size={15} aria-hidden="true" /></>}
          </button>
        )}
      </div>
      {error || (data && !items) ? <p>Chưa tải được thông báo. Bạn thử lại sau nhé.</p>
        : !items ? <p role="status">Đang tải thông báo…</p>
        : items.length === 0 ? <p>Hiện chưa có thông báo nào.</p>
        : expanded ? <NoticeCards items={items} /> : <NoticeSlider items={items} />}
      {expanded && <Pages page={page} hasMore={data?.hasMore} onChange={setPage} />}
    </section>
  );
}

/** Compact card on the student overview; it stays out of the way when there is nothing to read. */
export function NoticesCard({ session }: { session: Session }) {
  const { data, error } = useData<Page<Notice>>("notices?page=1", session);
  const items = Array.isArray(data?.items) ? data.items : [];
  if (!error && !items.length) return null;
  return (
    <section className="card notices-card" aria-labelledby="notices-card-heading">
      <div className="garden-heading">
        <h2 id="notices-card-heading"><Megaphone aria-hidden="true" /> Thông báo chung</h2>
        <Link className="panel-link" href="/student/notices">Xem tất cả <ChevronRight size={14} aria-hidden="true" /></Link>
      </div>
      {error ? <p>Chưa tải được thông báo chung.</p> : (
        <ul>
          {items.slice(0, previewCount).map((item) => (
            <li key={item.id}>
              {item.isPinned && <PinnedTag />}
              <Link className="cell-title" href={"/student/notices?notice=" + encodeURIComponent(item.id)}>{item.title}</Link>
              <small>Hết hạn {shortDate(item.expiresOn)}</small>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}

export function StudentNotices({ session }: { session: Session }) {
  const selectedId = useSearchParams().get("notice");
  const [page, setPage] = useState(1);
  const { data, error } = useData<Page<Notice>>("notices?page=" + page, session);
  return (
    <>
      <BackLink href="/student/dashboard">Tổng quan</BackLink>
      <PageHeading title="Thông báo chung" icon={Megaphone} description="Tin từ cán bộ gửi tới mọi sinh viên." />
      {error ? <p className="error" role="alert">{error}</p>
        : !data ? <p role="status">Đang tải thông báo…</p>
        : data.items.length === 0 ? <EmptyState icon={Megaphone}>Hiện chưa có thông báo nào.</EmptyState>
        : <NoticeCards items={data.items} selectedId={selectedId} />}
      {page === 1 && selectedId && data && !data.items.some(item => item.id === selectedId) && (
        <p role="status">Tin bạn chọn đã hết hạn, được gỡ hoặc chuyển sang trang khác.</p>
      )}
      <Pages page={page} hasMore={data?.hasMore} onChange={setPage} />
    </>
  );
}

export function AdminNotices({ session }: { session: Session }) {
  const [page, setPage] = useState(1);
  const [editing, setEditing] = useState<AdminNotice | null>(null);
  const [formKey, setFormKey] = useState(0);
  const [message, setMessage] = useState("");
  const [failure, setFailure] = useState("");
  const [removing, setRemoving] = useState("");
  const { data, error, reload } = useData<Page<AdminNotice>>("admin/notices?page=" + page, session);

  function openForm(notice: AdminNotice | null) {
    setEditing(notice);
    setFormKey((key) => key + 1);
  }

  function saved(text: string) {
    setMessage(text);
    setFailure("");
    openForm(null);
    setPage(1);
    reload();
  }

  async function remove(notice: AdminNotice) {
    if (!window.confirm(`Gỡ thông báo "${notice.title}"? Mọi người sẽ không thấy tin này nữa.`)) return;
    setRemoving(notice.id);
    setMessage("");
    setFailure("");
    try {
      await api(`admin/notices/${notice.id}`, session, "DELETE");
      if (editing?.id === notice.id) openForm(null);
      setMessage("Đã gỡ thông báo.");
      if (data?.items.length === 1 && page > 1) setPage(page - 1);
      reload();
    } catch (problem) {
      setFailure((problem as Error).message);
    } finally {
      setRemoving("");
    }
  }

  return (
    <>
      <PageHeading title="Thông báo chung" icon={Megaphone}
        description="Tin ngắn cho mọi người, hiện ở trang chủ và Tổng quan của sinh viên." />
      <div className="feedback-layout">
        <NoticeForm key={formKey} session={session} notice={editing} onCancel={() => openForm(null)} onSaved={saved} />
        <section className="notice-list" aria-labelledby="notice-list-heading">
          <h2 id="notice-list-heading">Đã đăng</h2>
          {message && <p role="status" className="success">{message}</p>}
          {failure && <p role="alert" className="error">{failure}</p>}
          {error ? <p className="error" role="alert">{error}</p>
            : !data ? <p role="status">Đang tải thông báo…</p>
            : data.items.length === 0 ? <EmptyState icon={Megaphone}>Chưa có thông báo nào.</EmptyState>
            : (
              <div className="card scroll record-list">
                <table aria-label="Thông báo đã đăng">
                  <thead><tr><th>Tiêu đề</th><th>Trạng thái</th><th>Hết hạn</th><th>Thao tác</th></tr></thead>
                  <tbody>{data.items.map((item) => (
                    <tr key={item.id}>
                      <td className="record-title">{item.title}<div className="cell-sub">{item.createdByName} đăng {shortDate(item.publishedAt)}</div></td>
                      <td data-label="Trạng thái"><NoticeStatus notice={item} /></td>
                      <td data-label="Hết hạn">{shortDate(item.expiresOn)}</td>
                      <td className="record-actions">
                        <div className="notice-actions">
                          <Button className="sm" variant="outline" aria-label={"Sửa " + item.title}
                            onClick={() => { setMessage(""); openForm(item); }}>Sửa</Button>
                          {!item.isExpired && (
                            <Button className="sm" variant="outline" aria-label={"Gỡ " + item.title}
                              disabled={removing === item.id} onClick={() => void remove(item)}>Gỡ</Button>
                          )}
                        </div>
                      </td>
                    </tr>
                  ))}</tbody>
                </table>
              </div>
            )}
          <Pages page={page} hasMore={data?.hasMore} onChange={setPage} />
        </section>
      </div>
    </>
  );
}

function NoticeStatus({ notice }: { notice: AdminNotice }) {
  if (notice.isExpired) return <span className="badge status-draft">Đã hết hạn</span>;
  return notice.isPinned
    ? <span className="badge status-open">Đang ghim</span>
    : <span className="badge status-closed">Đang hiện</span>;
}

function NoticeForm({ session, notice, onCancel, onSaved }: {
  session: Session; notice: AdminNotice | null; onCancel: () => void; onSaved: (message: string) => void;
}) {
  const [title, setTitle] = useState(notice?.title ?? "");
  const [content, setContent] = useState(notice?.content ?? "");
  // An expired notice needs a new date before it can be shown again.
  const [expiresOn, setExpiresOn] = useState(notice && !notice.isExpired ? notice.expiresOn : "");
  const [isPinned, setIsPinned] = useState(notice?.isPinned ?? false);
  const [busy, setBusy] = useState(false);
  const [errors, setErrors] = useState<Record<string, string[]>>({});
  const [failure, setFailure] = useState("");

  async function submit(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setErrors({});
    setFailure("");
    try {
      await api(notice ? `admin/notices/${notice.id}` : "admin/notices", session, notice ? "PUT" : "POST",
        { title, content, expiresOn: expiresOn || null, isPinned });
      onSaved(notice ? "Đã lưu thay đổi." : "Đã đăng thông báo.");
    } catch (problem) {
      const fields = problem instanceof ApiError ? problem.fieldErrors : {};
      setErrors(fields);
      if (!Object.keys(fields).length) setFailure((problem as Error).message);
      setBusy(false);
    }
  }

  const invalid = (name: string) => errors[name]
    ? { "aria-invalid": true, "aria-describedby": `notice-${name}-error` } : {};
  const problem = (name: string) => errors[name]
    && <small className="error" id={`notice-${name}-error`} role="alert">{errors[name][0]}</small>;

  return (
    <section className="card feedback-compose" aria-labelledby="notice-form-heading">
      <h2 id="notice-form-heading">{notice ? "Sửa thông báo" : "Viết thông báo"}</h2>
      <form className="announcement-form" onSubmit={submit}>
        <div className="field">
          <label htmlFor="notice-title">Tiêu đề</label>
          <input id="notice-title" required maxLength={150} value={title} disabled={busy} autoFocus={Boolean(notice)}
            onChange={(event) => setTitle(event.target.value)} {...invalid("title")} />
          {problem("title")}
        </div>
        <div className="field">
          <label htmlFor="notice-content">Nội dung ngắn</label>
          <textarea id="notice-content" required rows={5} maxLength={1000} value={content} disabled={busy}
            onChange={(event) => setContent(event.target.value)} {...invalid("content")} />
          {problem("content")}
        </div>
        <div className="field">
          <label htmlFor="notice-expires">Ngày hết hạn</label>
          <input id="notice-expires" type="date" required min={vietnamDay()} max={vietnamDay(365)} value={expiresOn}
            disabled={busy} onChange={(event) => setExpiresOn(event.target.value)} {...invalid("expiresOn")} />
          {problem("expiresOn") || <small>Tin tự ẩn khi hết ngày này.</small>}
        </div>
        <label className="inline-check announcement-choice">
          <input type="checkbox" checked={isPinned} disabled={busy} onChange={(event) => setIsPinned(event.target.checked)} />
          <span>Ghim lên đầu</span>
        </label>
        {failure && <p className="error" role="alert">{failure}</p>}
        <div className="row">
          <Button disabled={busy}>{busy ? "Đang lưu…" : notice ? "Lưu thay đổi" : "Đăng thông báo"}</Button>
          {notice && <Button type="button" variant="outline" disabled={busy} onClick={onCancel}>Hủy sửa</Button>}
        </div>
      </form>
    </section>
  );
}
