"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { useState, type FormEvent, type ReactNode } from "react";
import { ClipboardList, Search, Send, Users } from "lucide-react";
import { BackLink } from "@/components/ui/back-link";
import { Button } from "@/components/ui/button";
import { DateInput, DateTimeInput, shortDate } from "@/components/ui/date-time-input";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeading } from "@/components/ui/page-heading";
import { studentName } from "@/lib/display-labels";
import { useData } from "@/lib/use-data";
import {
  activityTime,
  api,
  ApiError,
  genderEligibilities,
  labels,
  studentGenders,
  time,
  workCategories,
  workIntensities,
  type Activity,
  type Page,
  type Session,
} from "@/lib/api";

export type ClassRequestStatus = "Draft" | "Pending" | "NeedsRevision" | "Rejected" | "ActivityCreated";
type Session2 = "Morning" | "Afternoon";
type Work = keyof typeof workCategories;

type Summary = {
  id: string;
  title: string;
  className: string;
  faculty: string;
  representativeCode: string;
  representativeName: string;
  preferredDate: string;
  preferredSession: Session2;
  preferredWork: Work | null;
  status: ClassRequestStatus;
  memberCount: number;
  updatedAt: string;
  submittedAt: string | null;
  activityId: string | null;
};
type Member = {
  studentId: string;
  studentCode: string;
  fullName: string;
  className: string;
  enrollmentCode: string | null;
  enrollmentMessage: string | null;
  registrationStatus: string | null;
  gender?: keyof typeof studentGenders | null;
};
type RequestEvent = { action: string; actorName: string; memberCount: number; reason: string | null; at: string };
type Detail = {
  summary: Summary;
  availabilityNote: string | null;
  note: string | null;
  decisionReason: string | null;
  preferredStartAt: string;
  submitDeadline: string;
  members: Member[];
  events: RequestEvent[];
  activity: Activity | null;
  outsideClassCount: number | null;
  canEdit: boolean;
  canSubmit: boolean;
  supplement: ClassSupplementScope | null;
};
type Outcome = { studentCode: string; registrationId: string | null; code: string | null; message: string | null };
export type ClassSupplementScope = "None" | "SameClass" | "SameFaculty" | "WholeSchool" | "ClassPriorityThenSchool";
type RepresentativeStatus = {
  isClassRepresentative: boolean;
  className: string;
  faculty: string;
  submitLeadHours: number;
  approveLeadHours: number;
};
const supplements: Record<ClassSupplementScope, string> = {
  None: "Tắt bổ sung: chỉ nhận danh sách lớp",
  SameClass: "Mở suất trống cho sinh viên cùng lớp",
  SameFaculty: "Mở suất trống cho sinh viên cùng khoa",
  WholeSchool: "Mở suất trống cho toàn trường",
  ClassPriorityThenSchool: "Ưu tiên cùng lớp, sau đó mở toàn trường",
};
type Classmate = { id: string; studentCode: string; fullName: string; className: string };

export const classRequestStatuses: Record<ClassRequestStatus, string> = {
  Draft: "Bản nháp",
  Pending: "Chờ duyệt",
  NeedsRevision: "Cần chỉnh sửa",
  Rejected: "Từ chối",
  ActivityCreated: "Đã tạo đợt",
};
const statusTone: Record<ClassRequestStatus, string> = {
  Draft: "status-draft",
  Pending: "status-closed",
  NeedsRevision: "status-absent",
  Rejected: "status-cancelled",
  ActivityCreated: "status-completed",
};
const sessions: Record<Session2, string> = { Morning: "Buổi sáng (từ 07:00)", Afternoon: "Buổi chiều (từ 13:00)" };
const actions: Record<string, string> = {
  Created: "Lập yêu cầu",
  Updated: "Cập nhật",
  Submitted: "Gửi cán bộ",
  RevisionRequested: "Yêu cầu chỉnh sửa",
  Rejected: "Từ chối",
  Approved: "Duyệt và tạo đợt",
};

function StatusBadge({ status }: { status: ClassRequestStatus }) {
  return <span className={"badge " + statusTone[status]}>{classRequestStatuses[status]}</span>;
}

function Problem({ error, loading }: { error: string; loading: boolean }) {
  if (error) return <p role="alert" className="error">{error}</p>;
  if (loading) return <p role="status">Đang tải dữ liệu…</p>;
  return null;
}

function FieldError({ errors, name }: { errors: Record<string, string[]>; name: string }) {
  const message = errors[name]?.[0];
  return message ? <small id={name + "-error"} className="error">{message}</small> : null;
}

function preferredLabel(summary: Pick<Summary, "preferredDate" | "preferredSession">) {
  return shortDate(summary.preferredDate) + " · " + sessions[summary.preferredSession];
}

function RequestTable({ items, admin }: { items: Summary[]; admin: boolean }) {
  const base = admin ? "/admin/class-requests/" : "/student/class-requests/";
  return (
    <div className="card scroll record-list">
      <table aria-label="Danh sách yêu cầu theo lớp">
        <thead>
          <tr>
            <th>Yêu cầu</th>
            {admin && <th>Lớp và lớp phó</th>}
            <th>Buổi mong muốn</th>
            <th>Số người</th>
            <th>Trạng thái</th>
          </tr>
        </thead>
        <tbody>
          {items.map((item) => (
            <tr key={item.id}>
              <td className="record-title" data-label="Yêu cầu">
                <Link className="cell-title" href={base + item.id}>{item.title}</Link>
                <div className="cell-sub">Cập nhật {time(item.updatedAt)}</div>
              </td>
              {admin && (
                <td data-label="Lớp và lớp phó">
                  {item.className}
                  <div className="cell-sub">{studentName(item.representativeName)} · {item.representativeCode}</div>
                </td>
              )}
              <td data-label="Buổi mong muốn">{preferredLabel(item)}</td>
              <td data-label="Số người">{item.memberCount}</td>
              <td data-label="Trạng thái"><StatusBadge status={item.status} /></td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function Pager({ page, hasMore, onChange }: { page: number; hasMore: boolean; onChange: (page: number) => void }) {
  if (page === 1 && !hasMore) return null;
  return (
    <div className="pagination">
      <Button variant="outline" className="sm" disabled={page === 1} onClick={() => onChange(page - 1)}>Trang trước</Button>
      <span>Trang {page}</span>
      <Button variant="outline" className="sm" disabled={!hasMore} onClick={() => onChange(page + 1)}>Trang sau</Button>
    </div>
  );
}

/** Request content, member results and history; shared by the representative and organizer views. */
function RequestDetails({ detail, children }: { detail: Detail; children?: ReactNode }) {
  const { summary } = detail;
  const enrolled = detail.members.filter((x) => x.enrollmentCode === "ENROLLED").length;
  return (
    <>
      <section className="card student-summary" aria-label="Nội dung yêu cầu">
        <div className="panel-head">
          <h2>{summary.title}</h2>
          <StatusBadge status={summary.status} />
        </div>
        <dl className="profile-details">
          <div><dt>Lớp</dt><dd>{summary.className} · {summary.faculty}</dd></div>
          <div><dt>Lớp phó</dt><dd>{studentName(summary.representativeName)} ({summary.representativeCode})</dd></div>
          <div><dt>Buổi mong muốn</dt><dd>{preferredLabel(summary)}</dd></div>
          <div><dt>Công việc</dt><dd>{summary.preferredWork ? workCategories[summary.preferredWork] : "Linh hoạt"}</dd></div>
          <div><dt>Khoảng thời gian lớp đồng ý</dt><dd>{detail.availabilityNote || "Không ghi"}</dd></div>
          <div><dt>Ghi chú</dt><dd>{detail.note || "Không có"}</dd></div>
          {summary.submittedAt && <div><dt>Gửi lúc</dt><dd>{time(summary.submittedAt)}</dd></div>}
        </dl>
        {detail.decisionReason && (
          <p className="note-box"><strong>Lý do của cán bộ:</strong> {detail.decisionReason}</p>
        )}
        {detail.activity && (
          <p className="success">
            Đã tạo đợt <strong>{detail.activity.title}</strong>, {activityTime(detail.activity.startAt, detail.activity.endAt)} tại{" "}
            {detail.activity.location}. Ghi danh {enrolled}/{detail.members.length} bạn trong lớp, đang giữ{" "}
            {detail.activity.registeredCount}/{detail.activity.capacity} suất
            {detail.outsideClassCount ? `, trong đó ${detail.outsideClassCount} người ngoài lớp` : ""}.
            {detail.supplement && <> Suất trống: {supplements[detail.supplement].toLowerCase()}</>}
            {detail.activity.priorityClassName && detail.activity.priorityUntil &&
              <> (ưu tiên lớp đến {time(detail.activity.priorityUntil)})</>}
            {detail.supplement && "."}
          </p>
        )}
      </section>
      {children}
      <section className="card" aria-label="Danh sách thành viên">
        <div className="panel-head"><h2>Thành viên ({detail.members.length})</h2></div>
        {detail.members.length === 0 ? <p className="cell-sub">Chưa chọn thành viên.</p> : (
          <div className="scroll record-list">
            <table aria-label="Thành viên trong yêu cầu">
              <thead>
                <tr><th>Mã sinh viên</th><th>Họ tên</th><th>Kết quả ghi danh</th><th>Trạng thái hiện tại</th></tr>
              </thead>
              <tbody>
                {detail.members.map((member) => (
                  <tr key={member.studentId}>
                    <td data-label="Mã sinh viên"><span className="code-chip">{member.studentCode}</span></td>
                    <td data-label="Họ tên">{studentName(member.fullName)}</td>
                    <td data-label="Kết quả ghi danh">{member.enrollmentMessage ?? "Chưa xét"}</td>
                    <td data-label="Trạng thái hiện tại">
                      {member.registrationStatus ? labels[member.registrationStatus] ?? member.registrationStatus : "—"}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>
      <section className="card" aria-label="Lịch sử xử lý">
        <div className="panel-head"><h2>Lịch sử xử lý</h2></div>
        <ol className="request-history">
          {detail.events.map((item, index) => (
            <li key={index}>
              <strong>{actions[item.action] ?? item.action}</strong> · {item.actorName} · {time(item.at)}
              <div className="cell-sub">
                {item.action === "Approved" ? `${item.memberCount} bạn được ghi danh` : `${item.memberCount} thành viên`}
                {item.reason ? ` · Lý do: ${item.reason}` : ""}
              </div>
            </li>
          ))}
        </ol>
      </section>
    </>
  );
}

// Representative ---------------------------------------------------------------------------------

export function StudentClassRequests({ session }: { session: Session }) {
  const [page, setPage] = useState(1);
  const status = useData<RepresentativeStatus>("class-requests/status", session);
  const list = useData<Page<Summary>>("class-requests?page=" + page, session);
  const representative = status.data?.isClassRepresentative;
  return (
    <>
      <PageHeading
        title="Đăng ký theo lớp"
        icon={Users}
        description="Lớp phó chọn những bạn đã đồng ý, đề xuất ngày, buổi và công việc rồi gửi cán bộ. Gửi yêu cầu chưa giữ suất."
        actions={representative && <Link className="btn primary" href="/student/class-requests/new">Lập yêu cầu mới</Link>}
      />
      <Problem error={status.error || list.error} loading={!status.data || !list.data} />
      {status.data && (
        <p className="note-box">
          {representative
            ? <>Bạn là lớp phó lớp <strong>{status.data.className}</strong>. Yêu cầu phải gửi trước buổi mong muốn ít nhất{" "}
              {status.data.submitLeadHours} giờ (mốc DEMO). Đăng ký cá nhân vẫn dùng mục Đợt lao động như mọi sinh viên.</>
            : "Bạn chưa được cán bộ cấp quyền lớp phó, nên chỉ xem lại các yêu cầu đã lập trước đây."}
        </p>
      )}
      {list.data && list.data.items.length === 0 && <EmptyState icon={ClipboardList}>Chưa có yêu cầu nào.</EmptyState>}
      {list.data && list.data.items.length > 0 && <RequestTable items={list.data.items} admin={false} />}
      {list.data && <Pager page={page} hasMore={list.data.hasMore} onChange={setPage} />}
    </>
  );
}

export function StudentClassRequestView({ session, id }: { session: Session; id: string }) {
  const { data, error, reload } = useData<Detail>("class-requests/" + id, session);
  const [busy, setBusy] = useState(false);
  const [failure, setFailure] = useState("");
  async function submit() {
    if (!data || !window.confirm(`Gửi yêu cầu với ${data.members.length} thành viên tới cán bộ? Sau khi gửi bạn không sửa được cho tới khi cán bộ trả lại.`)) return;
    setBusy(true);
    setFailure("");
    try {
      await api("class-requests/" + id + "/submit", session, "POST");
      reload();
    } catch (problem) {
      setFailure((problem as Error).message);
    } finally {
      setBusy(false);
    }
  }
  return (
    <>
      <BackLink href="/student/class-requests">Về danh sách yêu cầu</BackLink>
      <Problem error={error} loading={!data} />
      {data && (
        <RequestDetails detail={data}>
          {(data.canEdit || data.summary.status === "Rejected") && (
            <section className="card" aria-label="Thao tác">
              {data.canEdit && (
                <p className="cell-sub">
                  Hạn gửi theo mốc DEMO: <strong>{time(data.submitDeadline)}</strong>.
                  {!data.canSubmit && data.members.length > 0 && " Đã quá hạn gửi cho buổi này, hãy chọn ngày muộn hơn."}
                </p>
              )}
              <div className="row">
                {data.canEdit && <Link className="btn" href={"/student/class-requests/" + id + "/edit"}>Sửa yêu cầu</Link>}
                {data.canEdit && (
                  <Button disabled={busy || !data.canSubmit} onClick={submit}>
                    <Send size={16} aria-hidden="true" /> {busy ? "Đang gửi…" : "Gửi cán bộ"}
                  </Button>
                )}
                {data.summary.status === "Rejected" && (
                  <Link className="btn" href={"/student/class-requests/new?from=" + id}>Dùng lại danh sách cho yêu cầu mới</Link>
                )}
              </div>
              {failure && <p role="alert" className="error">{failure}</p>}
            </section>
          )}
        </RequestDetails>
      )}
    </>
  );
}

type Picked = Map<string, Classmate>;

export function ClassRequestEditor({ session, id }: { session: Session; id?: string }) {
  const router = useRouter();
  const from = useSearchParams().get("from");
  const sourceId = id ?? from;
  const source = useData<Detail>(sourceId ? "class-requests/" + sourceId : null, session);
  const status = useData<RepresentativeStatus>("class-requests/status", session);
  const [search, setSearch] = useState("");
  const [query, setQuery] = useState("");
  const [page, setPage] = useState(1);
  const classmates = useData<Page<Classmate>>(
    "class-requests/classmates?page=" + page + (query ? "&search=" + encodeURIComponent(query) : ""), session);
  const [picked, setPicked] = useState<Picked | null>(null);
  const [busy, setBusy] = useState(false);
  const [failure, setFailure] = useState("");
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({});
  const [date, setDate] = useState<string | null>(null);
  // Earliest selectable day is tomorrow in Vietnam time; the backend still enforces the DEMO lead time.
  const [minDay] = useState(() => new Date(Date.now() + 7 * 3600000 + 86400000).toISOString().slice(0, 10));

  // Until the representative changes the list, start from the stored members (editing or reusing a rejected request).
  const selected: Picked = picked ?? new Map((source.data?.members ?? []).map((x) => [x.studentId,
    { id: x.studentId, studentCode: x.studentCode, fullName: x.fullName, className: x.className }]));
  const loading = !status.data || (!!sourceId && !source.data);
  const values = id ? source.data : from ? source.data : null;
  const preferredDate = date ?? values?.summary.preferredDate ?? "";

  function toggle(student: Classmate, on: boolean) {
    const next = new Map(selected);
    if (on) next.set(student.id, student); else next.delete(student.id);
    setPicked(next);
  }

  async function chooseWholeClass() {
    setFailure("");
    try {
      const next = new Map(selected);
      for (let current = 1; current <= 10; current++) {
        const result = await api<Page<Classmate>>("class-requests/classmates?page=" + current, session);
        result.items.forEach((x) => next.set(x.id, x));
        if (!result.hasMore) break;
      }
      setPicked(next);
    } catch (problem) {
      setFailure((problem as Error).message);
    }
  }

  async function save(element: HTMLFormElement, send: boolean) {
    if (busy) return;
    const form = new FormData(element);
    const body = {
      title: String(form.get("title") ?? ""),
      preferredDate: String(form.get("preferredDate") ?? "") || null,
      preferredSession: String(form.get("preferredSession") ?? "") || null,
      preferredWork: String(form.get("preferredWork") ?? "") || null,
      availabilityNote: String(form.get("availabilityNote") ?? ""),
      note: String(form.get("note") ?? ""),
      memberIds: [...selected.keys()],
    };
    if (send && !window.confirm(`Lưu và gửi yêu cầu với ${selected.size} thành viên tới cán bộ?`)) return;
    setBusy(true);
    setFailure("");
    setFieldErrors({});
    try {
      const result = await api<Detail>(id ? "class-requests/" + id : "class-requests", session, id ? "PUT" : "POST", body);
      if (send) await api("class-requests/" + result.summary.id + "/submit", session, "POST");
      router.push("/student/class-requests/" + result.summary.id);
    } catch (problem) {
      setFailure((problem as Error).message);
      if (problem instanceof ApiError) setFieldErrors(problem.fieldErrors);
      setBusy(false);
    }
  }

  return (
    <>
      <BackLink href={id ? "/student/class-requests/" + id : "/student/class-requests"}>
        {id ? "Về yêu cầu" : "Về danh sách yêu cầu"}
      </BackLink>
      <PageHeading
        title={id ? "Sửa yêu cầu theo lớp" : "Lập yêu cầu theo lớp"}
        icon={Users}
        description={status.data
          ? `Lớp ${status.data.className}. Chỉ chọn những bạn đã đồng ý tham gia. Gửi trước buổi mong muốn ít nhất ${status.data.submitLeadHours} giờ (mốc DEMO).`
          : undefined}
      />
      <Problem error={status.error || source.error} loading={loading} />
      {status.data && !status.data.isClassRepresentative && (
        <p role="alert" className="error">Chỉ lớp phó được cán bộ cấp quyền mới lập yêu cầu theo lớp.</p>
      )}
      {!loading && status.data?.isClassRepresentative && (
        <form className="card form-card" onSubmit={(event) => { event.preventDefault(); void save(event.currentTarget, false); }}
          key={values?.summary.id ?? "new"}>
          <div className="form-section">
            <div className="form-section-head">
              <h2>Nội dung đề xuất</h2>
              <p>Cán bộ quyết định lịch, địa điểm và sức chứa chính thức khi duyệt.</p>
            </div>
            <div className="form-grid">
              <div className="field field-full">
                <label htmlFor="title">Tên yêu cầu</label>
                <input id="title" name="title" maxLength={200} required defaultValue={values?.summary.title ?? ""}
                  aria-invalid={!!fieldErrors.title} />
                <FieldError errors={fieldErrors} name="title" />
              </div>
              <div className="field">
                <label htmlFor="preferredDate">Ngày mong muốn</label>
                <DateInput id="preferredDate" name="preferredDate" required min={minDay} max="2099-12-31"
                  value={preferredDate} onChange={(event) => setDate(event.target.value)}
                  aria-invalid={!!fieldErrors.preferredDate} />
                <FieldError errors={fieldErrors} name="preferredDate" />
              </div>
              <div className="field">
                <label htmlFor="preferredSession">Buổi</label>
                <select id="preferredSession" name="preferredSession" defaultValue={values?.summary.preferredSession ?? "Morning"}>
                  {Object.entries(sessions).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
                </select>
                <FieldError errors={fieldErrors} name="preferredSession" />
              </div>
              <div className="field">
                <label htmlFor="preferredWork">Công việc đã trao đổi</label>
                <select id="preferredWork" name="preferredWork" defaultValue={values?.summary.preferredWork ?? ""}>
                  <option value="">Linh hoạt</option>
                  {Object.entries(workCategories).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
                </select>
              </div>
              <div className="field">
                <label htmlFor="availabilityNote">Khoảng thời gian lớp có thể tham gia</label>
                <input id="availabilityNote" name="availabilityNote" maxLength={500}
                  placeholder="Ví dụ: sáng thứ Năm đến thứ Bảy tuần này"
                  defaultValue={values?.availabilityNote ?? ""} />
                <FieldError errors={fieldErrors} name="availabilityNote" />
              </div>
              <div className="field field-full">
                <label htmlFor="note">Ghi chú</label>
                <textarea id="note" name="note" maxLength={1000} rows={3} defaultValue={values?.note ?? ""} />
                <FieldError errors={fieldErrors} name="note" />
              </div>
            </div>
          </div>
          <div className="form-section">
            <div className="form-section-head">
              <h2>Thành viên đã đồng ý ({selected.size})</h2>
              <p>Chỉ hiện mã, họ tên và lớp của bạn cùng lớp. Có thể chọn chính mình.</p>
            </div>
            <div className="filter">
              <div className="input-icon">
                <Search size={17} aria-hidden="true" />
                <input type="search" aria-label="Tìm bạn cùng lớp" placeholder="Tìm theo mã hoặc họ tên"
                  value={search} onChange={(event) => setSearch(event.target.value)}
                  onKeyDown={(event) => {
                    if (event.key === "Enter") { event.preventDefault(); setQuery(search.trim()); setPage(1); }
                  }} />
              </div>
              <Button type="button" variant="outline" onClick={() => { setQuery(search.trim()); setPage(1); }}>Tìm</Button>
              <Button type="button" variant="outline" onClick={chooseWholeClass}>Chọn cả lớp</Button>
              {selected.size > 0 && <Button type="button" variant="outline" onClick={() => setPicked(new Map())}>Bỏ chọn tất cả</Button>}
            </div>
            <Problem error={classmates.error} loading={!classmates.data} />
            {classmates.data && (
              <ul className="member-picker" aria-label="Bạn cùng lớp">
                {classmates.data.items.map((student) => (
                  <li key={student.id}>
                    <label>
                      <input type="checkbox" checked={selected.has(student.id)}
                        onChange={(event) => toggle(student, event.target.checked)} />
                      <span className="code-chip">{student.studentCode}</span> {studentName(student.fullName)}
                    </label>
                  </li>
                ))}
                {classmates.data.items.length === 0 && <li className="cell-sub">Không tìm thấy bạn phù hợp.</li>}
              </ul>
            )}
            {classmates.data && <Pager page={page} hasMore={classmates.data.hasMore} onChange={setPage} />}
            <FieldError errors={fieldErrors} name="memberIds" />
          </div>
          {failure && <div className="form-alert"><p role="alert" className="error">{failure}</p></div>}
          <div className="form-footer">
            <Link className="btn" href={id ? "/student/class-requests/" + id : "/student/class-requests"}>Hủy</Link>
            <Button type="submit" variant="outline" disabled={busy}>{busy ? "Đang lưu…" : "Lưu nháp"}</Button>
            <Button type="button" disabled={busy || selected.size === 0}
              onClick={(event) => {
                const form = event.currentTarget.form;
                if (form?.reportValidity()) void save(form, true);
              }}>
              <Send size={16} aria-hidden="true" /> Lưu và gửi cán bộ
            </Button>
          </div>
        </form>
      )}
    </>
  );
}

// Organizer --------------------------------------------------------------------------------------

export function AdminClassRequests({ session }: { session: Session }) {
  const [status, setStatus] = useState<ClassRequestStatus | "">("Pending");
  const [page, setPage] = useState(1);
  const { data, error } = useData<Page<Summary>>(
    "admin/class-requests?page=" + page + (status ? "&status=" + status : ""), session);
  return (
    <>
      <PageHeading title="Yêu cầu đăng ký theo lớp" icon={Users}
        description="Xét yêu cầu do lớp phó gửi: duyệt và tạo đợt, trả lại để chỉnh sửa hoặc từ chối." />
      <div className="filter-card">
        <div className="filter">
          <label htmlFor="class-request-status">Trạng thái</label>
          <select id="class-request-status" value={status}
            onChange={(event) => { setStatus(event.target.value as ClassRequestStatus | ""); setPage(1); }}>
            <option value="">Tất cả (trừ bản nháp)</option>
            {(["Pending", "NeedsRevision", "Rejected", "ActivityCreated"] as const).map((value) => (
              <option key={value} value={value}>{classRequestStatuses[value]}</option>
            ))}
          </select>
        </div>
      </div>
      <Problem error={error} loading={!data} />
      {data && data.items.length === 0 && <EmptyState icon={ClipboardList}>Không có yêu cầu phù hợp.</EmptyState>}
      {data && data.items.length > 0 && <RequestTable items={data.items} admin />}
      {data && <Pager page={page} hasMore={data.hasMore} onChange={setPage} />}
    </>
  );
}

export function AdminClassRequestView({ session, id }: { session: Session; id: string }) {
  const { data, error, reload } = useData<Detail>("admin/class-requests/" + id, session);
  const [outcomes, setOutcomes] = useState<Outcome[] | null>(null);
  return (
    <>
      <BackLink href="/admin/class-requests">Về danh sách yêu cầu</BackLink>
      <Problem error={error} loading={!data} />
      {data && (
        <RequestDetails detail={data}>
          {outcomes && <ApprovalOutcomes outcomes={outcomes} />}
          {data.summary.status === "Pending" && (
            <>
              <ApproveForm session={session} detail={data} onDone={(result) => { setOutcomes(result); reload(); }} />
              <DecisionForm session={session} id={id} onDone={reload} />
            </>
          )}
          {data.activity && (
            <p><Link className="btn" href={"/admin/activities/" + data.activity.id + "/registrations"}>Mở danh sách đợt đã tạo</Link></p>
          )}
        </RequestDetails>
      )}
    </>
  );
}

function ApprovalOutcomes({ outcomes }: { outcomes: Outcome[] }) {
  const failed = outcomes.filter((x) => x.code);
  return (
    <section className="card" aria-label="Kết quả ghi danh">
      <p className="success">Đã tạo đợt. Ghi danh {outcomes.length - failed.length}/{outcomes.length} sinh viên.</p>
      {failed.length > 0 && (
        <ul>
          {failed.map((x) => <li key={x.studentCode}><span className="code-chip">{x.studentCode}</span> {x.message}</li>)}
        </ul>
      )}
    </section>
  );
}

function ApproveForm({ session, detail, onDone }: { session: Session; detail: Detail; onDone: (outcomes: Outcome[]) => void }) {
  const { summary } = detail;
  const [busy, setBusy] = useState(false);
  const [failure, setFailure] = useState("");
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({});
  const [supplement, setSupplement] = useState<ClassSupplementScope>("None");
  const [genderEligibility, setGenderEligibility] = useState<keyof typeof genderEligibilities>("All");
  const startHour = summary.preferredSession === "Afternoon" ? "13" : "07";
  const endHour = summary.preferredSession === "Afternoon" ? "16" : "10";
  const maleCount = detail.members.filter((m) => m.gender === "Male").length;
  const femaleCount = detail.members.filter((m) => m.gender === "Female").length;
  const unknownGenderCount = detail.members.length - maleCount - femaleCount;
  const genderMismatchCount = genderEligibility === "MaleOnly"
    ? detail.members.length - maleCount
    : genderEligibility === "FemaleOnly"
      ? detail.members.length - femaleCount
      : 0;

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy) return;
    const form = Object.fromEntries(new FormData(event.currentTarget)) as Record<string, string>;
    const instant = (value: string) => value ? new Date(value + "+07:00").toISOString() : null;
    if (!window.confirm(`Tạo đợt và ghi danh ${summary.memberCount} sinh viên của lớp ${summary.className}? Hệ thống kiểm tra lại từng người.`)) return;
    setBusy(true);
    setFailure("");
    setFieldErrors({});
    try {
      // Enrollment mode and eligibility follow the supplementary scope; the backend sets them.
      const result = await api<{ outcomes: Outcome[] }>("admin/class-requests/" + summary.id + "/approve", session, "POST", {
        supplement,
        activity: {
          title: form.title,
          description: form.description,
          location: form.location,
          startAt: instant(form.startAt),
          endAt: instant(form.endAt),
          registrationDeadline: supplement === "None" ? null : instant(form.registrationDeadline),
          creditSessions: Number(form.creditSessions) || null,
          capacity: Number(form.capacity),
          completionCriteria: form.completionCriteria || null,
          workCategory: form.workCategory,
          workIntensity: form.workIntensity,
          genderEligibility,
        },
      });
      onDone(result.outcomes);
    } catch (problem) {
      setFailure((problem as Error).message);
      if (problem instanceof ApiError) setFieldErrors(problem.fieldErrors);
    } finally {
      setBusy(false);
    }
  }

  const field = (name: string, label: string, input: ReactNode, full = false) => (
    <div className={"field" + (full ? " field-full" : "")} key={name}>
      <label htmlFor={name}>{label}</label>
      {input}
      <FieldError errors={fieldErrors} name={name} />
    </div>
  );
  return (
    <form className="card form-card" onSubmit={submit} aria-label="Duyệt và tạo đợt">
      <div className="form-section">
        <div className="form-section-head">
          <h2>Duyệt và tạo đợt</h2>
          <p>Đã điền sẵn theo đề xuất của lớp. Chốt địa điểm, giờ, công việc, sức chứa và mức công nhận. Nếu cần đổi đáng kể kế hoạch, hãy trả lại lớp.
            Suất lớp không dùng và suất được trả lại tính chung sức chứa; người bổ sung vẫn qua đủ điều kiện đăng ký.
            Ưu tiên cùng lớp kéo dài theo mốc DEMO (mặc định 12 giờ kể từ lúc duyệt), sau đó mở cho toàn trường.</p>
        </div>
        <div className="form-grid">
          {field("title", "Tên đợt", <input id="title" name="title" required maxLength={200} defaultValue={summary.title} />, true)}
          {field("description", "Mô tả công việc", <textarea id="description" name="description" required maxLength={4000} rows={3}
            defaultValue={`Đợt theo yêu cầu của lớp ${summary.className}.${detail.note ? " " + detail.note : ""}`} />, true)}
          {field("location", "Địa điểm", <input id="location" name="location" required maxLength={300} />)}
          {field("workCategory", "Loại công việc", (
            <select id="workCategory" name="workCategory" defaultValue={summary.preferredWork ?? "CampusCleaning"}>
              {Object.entries(workCategories).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
            </select>
          ))}
          {field("workIntensity", "Mức độ công việc", (
            <select id="workIntensity" name="workIntensity" defaultValue="Mixed">
              {Object.entries(workIntensities).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
            </select>
          ))}
          {field("genderEligibility", "Đối tượng giới tính", (
            <>
              <select id="genderEligibility" name="genderEligibility" value={genderEligibility}
                onChange={(event) => setGenderEligibility(event.target.value as keyof typeof genderEligibilities)}>
                {Object.entries(genderEligibilities).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
              </select>
              <small>
                Danh sách lớp: {maleCount} nam, {femaleCount} nữ{unknownGenderCount > 0 ? `, ${unknownGenderCount} chưa cập nhật` : ""}.
              </small>
              {genderMismatchCount > 0 && (
                <small className="error" role="alert">
                  Có {genderMismatchCount} thành viên không đáp ứng điều kiện {genderEligibilities[genderEligibility]}. Hãy chọn lại đối tượng hoặc trả lại lớp phó trước khi duyệt.
                </small>
              )}
            </>
          ))}
          {field("startAt", "Bắt đầu", <DateTimeInput id="startAt" name="startAt" label="Bắt đầu"
            defaultValue={`${summary.preferredDate}T${startHour}:00`} invalid={!!fieldErrors.startAt} />)}
          {field("endAt", "Kết thúc", <DateTimeInput id="endAt" name="endAt" label="Kết thúc"
            defaultValue={`${summary.preferredDate}T${endHour}:00`} invalid={!!fieldErrors.endAt} />)}
          {field("capacity", "Sức chứa", <input id="capacity" name="capacity" type="number" min={1} required
            defaultValue={summary.memberCount || 1} />)}
          {field("creditSessions", "Số buổi công nhận", <input id="creditSessions" name="creditSessions" type="number" min={1} required />)}
          {field("supplement", "Bổ sung suất trống và suất trả lại", (
            <select id="supplement" value={supplement}
              onChange={(event) => setSupplement(event.target.value as ClassSupplementScope)}>
              {Object.entries(supplements).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
            </select>
          ), true)}
          {supplement !== "None" && field("registrationDeadline", "Hạn tự đăng ký (tùy chọn, mặc định đến giờ bắt đầu)",
            <DateTimeInput id="registrationDeadline" name="registrationDeadline" label="Hạn tự đăng ký" optional
              invalid={!!fieldErrors.registrationDeadline} />)}
          {field("completionCriteria", "Tiêu chí hoàn thành (tùy chọn)",
            <textarea id="completionCriteria" name="completionCriteria" maxLength={4000} rows={2} />, true)}
        </div>
      </div>
      {failure && <div className="form-alert"><p role="alert" className="error">{failure}</p></div>}
      <div className="form-footer">
        <Button disabled={busy}>{busy ? "Đang tạo đợt…" : "Duyệt và tạo đợt"}</Button>
      </div>
    </form>
  );
}

function DecisionForm({ session, id, onDone }: { session: Session; id: string; onDone: () => void }) {
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState(false);
  const [failure, setFailure] = useState("");
  async function decide(kind: "request-revision" | "reject") {
    const text = reason.trim();
    if (!text) return setFailure("Vui lòng nhập lý do để lớp phó biết cần làm gì.");
    const question = kind === "reject"
      ? "Từ chối yêu cầu này? Lớp phó sẽ nhận lý do và không có đợt nào được tạo."
      : "Trả yêu cầu về lớp phó để chỉnh sửa?";
    if (!window.confirm(question)) return;
    setBusy(true);
    setFailure("");
    try {
      await api("admin/class-requests/" + id + "/" + kind, session, "POST", { reason: text });
      setReason("");
      onDone();
    } catch (problem) {
      setFailure((problem as Error).message);
    } finally {
      setBusy(false);
    }
  }
  return (
    <section className="card form-card" aria-label="Trả lại hoặc từ chối">
      <div className="form-section">
        <div className="form-section-head">
          <h2>Trả lại hoặc từ chối</h2>
          <p>Trả lại khi lịch vượt khoảng lớp đã đồng ý, công việc thay đổi đáng kể hoặc sức chứa thấp hơn danh sách.</p>
        </div>
        <div className="field field-full">
          <label htmlFor="decision-reason">Lý do gửi lớp phó</label>
          <textarea id="decision-reason" rows={3} maxLength={1000} value={reason} onChange={(event) => setReason(event.target.value)} />
        </div>
      </div>
      {failure && <div className="form-alert"><p role="alert" className="error">{failure}</p></div>}
      <div className="form-footer">
        <Button variant="outline" disabled={busy} onClick={() => decide("request-revision")}>Yêu cầu chỉnh sửa</Button>
        <Button variant="outline" disabled={busy} onClick={() => decide("reject")}>Từ chối</Button>
      </div>
    </section>
  );
}

/** Organizer grants or revokes the class representative role on an existing student account. */
export function RepresentativeToggle({ session, studentId, active, className, onDone }: {
  session: Session; studentId: string; active: boolean; className: string; onDone: () => void;
}) {
  const [busy, setBusy] = useState(false);
  const [failure, setFailure] = useState("");
  async function toggle() {
    const question = active
      ? "Thu hồi quyền lớp phó của sinh viên này? Các yêu cầu đã gửi vẫn được giữ lại."
      : `Cấp quyền lớp phó lớp ${className} cho sinh viên này? Mỗi lớp chỉ có một lớp phó (mốc DEMO).`;
    if (!window.confirm(question)) return;
    setBusy(true);
    setFailure("");
    try {
      await api("admin/students/" + studentId + "/class-representative", session, "PUT", { isClassRepresentative: !active });
      onDone();
    } catch (problem) {
      setFailure((problem as Error).message);
    } finally {
      setBusy(false);
    }
  }
  return (
    <div className="representative-toggle">
      <span className={"badge " + (active ? "status-registered" : "status-draft")}>
        {active ? "Lớp phó lao động" : "Chưa có quyền lớp phó"}
      </span>
      <Button variant="outline" className="sm" disabled={busy} onClick={toggle}>
        {active ? "Thu hồi quyền lớp phó" : "Cấp quyền lớp phó"}
      </Button>
      {failure && <p role="alert" className="error">{failure}</p>}
    </div>
  );
}
