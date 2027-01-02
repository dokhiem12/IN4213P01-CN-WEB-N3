"use client";

import { studentName, facultyName } from "@/lib/display-labels";
import { ProgressRing } from "@/components/progress-ring";
import Link from "next/link";
import { useState, type FormEvent } from "react";
import { FileText, Printer } from "lucide-react";
import { Button } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeading } from "@/components/ui/page-heading";
import {
  api,
  ApiError,
  completionStatuses,
  formatSessions,
  time,
  type Certificate,
  type CertificatePrint,
  type CompletionRow,
  type LaborProgress,
  type Page,
  type ReductionDecision,
  type Session,
} from "@/lib/api";
import { useData } from "@/lib/use-data";

function errorText(error: unknown, field?: string) {
  return error instanceof ApiError && field ? (error.fieldErrors[field]?.[0] ?? error.message) : (error as Error).message;
}

/** Asks for the revocation reason; null when the admin cancels. */
function askRevokeReason(certificate: Certificate) {
  const reason = window.prompt(
    `Thu hồi giấy số ${certificate.number}? Nhập lý do (bắt buộc). Sau khi thu hồi có thể cấp lại giấy mới.`);
  return reason === null ? null : reason.trim();
}

function Requirement({ progress }: { progress: LaborProgress }) {
  if (progress.requiredSessions == null) {
    return <>{`${formatSessions(progress.totalRecognizedSessions)} buổi`}</>;
  }
  const reducedNote = progress.isReduced && progress.standardRequiredSessions != null
    ? ` (đã giảm từ ${progress.standardRequiredSessions})`
    : "";
  return (
    <>
      {`${formatSessions(progress.totalRecognizedSessions)}/${progress.requiredSessions} buổi${reducedNote}`}
    </>
  );
}

function nextStep(progress: LaborProgress) {
  const certificate = progress.certificate;
  switch (progress.status) {
    case "InProgress":
      return `Còn thiếu ${formatSessions(progress.remainingSessions ?? 0)} buổi.`;
    case "AwaitingCertificate":
      return "Bộ phận phụ trách lập giấy xác nhận trong khung giờ dành cho thống kê (mặc định chiều thứ Bảy).";
    case "ReadyForPickup":
      return certificate ? `Nhận giấy số ${certificate.number} từ ${time(certificate.pickupFrom)}, sau đó nộp về khoa.` : "";
    case "Collected":
      return "Đã nhận giấy xác nhận. Hãy nộp giấy về khoa của bạn.";
    default:
      return "Chưa có thông tin về số buổi cần đạt.";
  }
}

/** Student view: progress toward the requirement and the certificate step, read from the backend. */
export function StudentCompletionCard({ data, error }: { data: LaborProgress | null; error: string }) {
  if (error) return <p className="error" role="alert">{error}</p>;
  // Render nothing until a response that matches the contract arrives.
  if (!data || !(data.status in completionStatuses)) return null;
  return (
    <section className="card" aria-labelledby="completion-heading">
      <div className="panel-head">
        <h2 id="completion-heading">Tiến độ lao động</h2>
        <span className={"badge completion-" + data.status.toLowerCase()}>{completionStatuses[data.status]}</span>
      </div>
      <ProgressRing value={data.totalRecognizedSessions} total={data.requiredSessions}>
        <strong><Requirement progress={data} /></strong>
        <p>{nextStep(data)}</p>
      </ProgressRing>
      <p className="cell-sub">Mốc tham khảo. Xem quy định chính thức của trường.</p>
    </section>
  );
}

function useCompletionActions(session: Session, reload: () => void, reloadHistory?: () => void) {
  const [busy, setBusy] = useState(false);
  const [failure, setFailure] = useState("");
  const [message, setMessage] = useState("");

  async function run<T>(method: string, path: string, body: unknown, done: (result: T) => string, field?: string) {
    setBusy(true);
    setFailure("");
    setMessage("");
    try {
      const result = await api<T>(path, session, method, body);
      setMessage(done(result));
      reload();
      reloadHistory?.();
    } catch (failed) {
      setFailure(errorText(failed, field));
    } finally {
      setBusy(false);
    }
  }

  return { busy, failure, message, run };
}

/** Admin controls for a student's reduced labor requirement and decision history. */
export function StudentLaborReductionPanel({
  session, studentId, progress, reload,
}: { session: Session; studentId: string; progress: LaborProgress; reload: () => void }) {
  const history = useData<ReductionDecision[]>(`admin/students/${studentId}/labor-reduction/history`, session);
  const { busy, failure, message, run } = useCompletionActions(session, reload, history.reload);
  const locked = Boolean(progress.certificate);

  function saveReduction(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const values = new FormData(event.currentTarget);
    if (!window.confirm("Lưu mức giảm lao động cho sinh viên này?")) return;
    void run("PUT", `admin/students/${studentId}/labor-reduction`, {
      requiredSessions: Number(values.get("requiredSessions")),
      evidenceReference: String(values.get("evidenceReference")),
    }, () => "Đã lưu mức giảm lao động.", "requiredSessions");
  }

  return (
    <section className="card form-card" aria-labelledby="student-reduction-heading">
      <div className="form-section">
        <div className="form-section-head">
          <h2 id="student-reduction-heading">Giảm lao động</h2>
          <p>Thay đổi số buổi phải đạt và xem lại các quyết định đã lưu.</p>
        </div>
      </div>
      {progress.standardRequiredSessions != null ? (
        <form className="form-section" onSubmit={saveReduction}>
          <div className="form-section-head">
            <p>
              Áp dụng khi sinh viên đã nộp giấy tờ minh chứng (ví dụ khó khăn đi lại, hen suyễn, dễ ngất). Chỉ ghi số hiệu
              hoặc mô tả giấy tờ, không ghi chẩn đoán.
            </p>
          </div>
          <div className="form-grid">
            <div className="field">
              <label htmlFor="reduction-sessions">Số buổi phải đạt sau giảm</label>
              <input id="reduction-sessions" name="requiredSessions" type="number" min={1}
                max={progress.standardRequiredSessions - 1} step="1" required disabled={locked}
                defaultValue={progress.reduction?.requiredSessions ?? ""} />
            </div>
            <div className="field">
              <label htmlFor="reduction-evidence">Căn cứ minh chứng</label>
              <input id="reduction-evidence" name="evidenceReference" maxLength={300} required disabled={locked}
                placeholder="Nhập số giấy xác nhận và ngày nộp"
                defaultValue={progress.reduction?.evidenceReference ?? ""} />
            </div>
          </div>
          {locked && <small>Sinh viên đã được cấp giấy xác nhận nên mức giảm được giữ nguyên.</small>}
          {!locked && (
            <div className="form-footer">
              {progress.reduction && (
                <Button type="button" variant="outline" disabled={busy} onClick={() => {
                  if (window.confirm("Bỏ mức giảm và áp dụng lại số buổi chuẩn?"))
                    void run("DELETE", `admin/students/${studentId}/labor-reduction`, undefined, () => "Đã bỏ mức giảm lao động.");
                }}>
                  Bỏ mức giảm
                </Button>
              )}
              <Button disabled={busy}>Lưu mức giảm</Button>
            </div>
          )}
        </form>
      ) : <p className="cell-sub">Chưa cấu hình số buổi phải đạt.</p>}
      {history.error && <p className="error" role="alert">{history.error}</p>}
      {!history.data && !history.error && <p role="status">Đang tải dữ liệu…</p>}
      {history.data && history.data.length > 0 && (
        <div className="form-section">
          <div className="form-section-head">
            <h3>Lịch sử quyết định giảm lao động</h3>
          </div>
          <ul aria-label="Lịch sử giảm lao động">
            {history.data.map((item) => (
              <li key={item.decidedAt + item.action}>
                {time(item.decidedAt)}:{" "}
                {item.action === "Set"
                  ? `đặt mức ${item.requiredSessions} buổi, căn cứ "${item.evidenceReference}"`
                  : "bỏ mức giảm, áp dụng lại số buổi chuẩn"}
              </li>
            ))}
          </ul>
        </div>
      )}
      {history.data && history.data.length === 0 && <p className="cell-sub">Chưa có dữ liệu.</p>}
      {failure && <p className="error" role="alert">{failure}</p>}
      {message && <p className="success" role="status">{message}</p>}
    </section>
  );
}

/** Admin controls for issuing, printing, and revoking a student's completion certificate. */
export function StudentCertificatePanel({
  session, studentId, progress, reload,
}: { session: Session; studentId: string; progress: LaborProgress; reload: () => void }) {
  const { busy, failure, message, run } = useCompletionActions(session, reload);
  const certificate = progress.certificate;

  return (
    <section className="card form-card" aria-labelledby="student-certificate-heading">
      <div className="form-section">
        <div className="form-section-head">
          <h2 id="student-certificate-heading">Giấy xác nhận</h2>
          <p><strong><Requirement progress={progress} /></strong> · {completionStatuses[progress.status]}</p>
        </div>
        {certificate && (
          <>
            <p className="cell-sub">
              Giấy số {certificate.number}, cấp {time(certificate.issuedAt)}, nhận từ {time(certificate.pickupFrom)}
              {certificate.collectedAt ? `, đã nhận ${time(certificate.collectedAt)}` : ""}.{" "}
              <Link href={"/admin/certificates/" + certificate.id}>Xem và in giấy</Link>
            </p>
            {!certificate.collectedAt && (
              <Button variant="outline" disabled={busy} onClick={() => {
                const reason = askRevokeReason(certificate);
                if (reason !== null)
                  void run("POST", `admin/certificates/${certificate.id}/revoke`, { reason },
                    () => `Đã thu hồi giấy số ${certificate.number}. Có thể cấp lại giấy mới.`, "reason");
              }}>
                Thu hồi giấy
              </Button>
            )}
          </>
        )}
        {progress.status === "AwaitingCertificate" && (
          <Button disabled={busy} onClick={() => {
            if (window.confirm("Lập giấy xác nhận hoàn thành cho sinh viên này?"))
              void run<{ number: string }>("POST", `admin/students/${studentId}/certificate`, undefined,
                (result) => `Đã cấp giấy số ${result.number}.`);
          }}>
            Cấp giấy xác nhận
          </Button>
        )}
        {!certificate && progress.status !== "AwaitingCertificate" && (
          <p className="cell-sub">Chưa có giấy xác nhận còn hiệu lực.</p>
        )}
        {failure && <p className="error" role="alert">{failure}</p>}
        {message && <p className="success" role="status">{message}</p>}
      </div>
    </section>
  );
}

const filters = {
  AwaitingCertificate: "Đủ buổi, chờ cấp giấy",
  ReadyForPickup: "Đã cấp, chờ nhận",
  Collected: "Đã nhận",
};

/** Admin list for the Saturday-afternoon processing: issue certificates and record pickups. */
export function CertificatesPanel({ session }: { session: Session }) {
  const [filter, setFilter] = useState<keyof typeof filters>("AwaitingCertificate");
  const [page, setPage] = useState(1);
  const [busy, setBusy] = useState(false);
  const [failure, setFailure] = useState("");
  const [message, setMessage] = useState("");
  const { data, error, reload } = useData<Page<CompletionRow>>(`admin/certificates?filter=${filter}&page=${page}`, session);

  async function act(path: string, prompt: string | null, done: string, body?: unknown) {
    if (prompt && !window.confirm(prompt)) return;
    setBusy(true);
    setFailure("");
    setMessage("");
    try {
      await api(path, session, "POST", body);
      setMessage(done);
      reload();
    } catch (failed) {
      setFailure(errorText(failed));
    } finally {
      setBusy(false);
    }
  }

  return (
    <>
      <PageHeading title="Giấy xác nhận hoàn thành" icon={FileText}
        description="Sinh viên đủ số buổi được cấp giấy xác nhận, nhận giấy từ ngày hôm sau và tự nộp về khoa." />
      <div className="badge-group" role="tablist" aria-label="Lọc giấy xác nhận">
        {Object.entries(filters).map(([value, label]) => (
          <Button key={value} role="tab" aria-selected={filter === value}
            variant={filter === value ? "default" : "outline"} className="sm"
            onClick={() => { setFilter(value as keyof typeof filters); setPage(1); }}>
            {label}
          </Button>
        ))}
      </div>
      {error && <p className="error" role="alert">{error}</p>}
      {!data && !error && <p role="status">Đang tải dữ liệu…</p>}
      {failure && <p className="error" role="alert">{failure}</p>}
      {message && <p className="success" role="status">{message}</p>}
      {data && data.items.length === 0 && <EmptyState icon={FileText}>Không có sinh viên nào trong mục này.</EmptyState>}
      {data && data.items.length > 0 && (
        <div className="card scroll record-list">
          <table aria-label="Danh sách giấy xác nhận">
            <thead>
              <tr>
                <th>Sinh viên</th>
                <th>Số buổi</th>
                <th>Giấy xác nhận</th>
                <th>Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {data.items.map((row) => (
                <tr key={row.studentId}>
                  <td className="record-title">
                    <Link className="cell-title" href={"/admin/students/" + row.studentId}>{studentName(row.fullName)}</Link>
                    <div className="cell-sub">{row.studentCode} · {row.className} · {facultyName(row.faculty)}</div>
                  </td>
                  <td data-label="Số buổi">
                    {formatSessions(row.totalSessions)}/{row.requiredSessions}
                    {row.isReduced && <div className="cell-sub">Đã giảm lao động</div>}
                  </td>
                  <td data-label="Giấy xác nhận">
                    {row.certificate ? (
                      <>
                        <Link className="cell-title" href={"/admin/certificates/" + row.certificate.id}>{row.certificate.number}</Link>
                        <div className="cell-sub">Nhận từ {time(row.certificate.pickupFrom)}</div>
                        {row.certificate.collectedAt && <div className="cell-sub">Đã nhận {time(row.certificate.collectedAt)}</div>}
                      </>
                    ) : <span className="muted-cell">Chưa cấp</span>}
                  </td>
                  <td data-label="Thao tác" className="record-actions">
                    {!row.certificate && (
                      <Button className="sm" disabled={busy} onClick={() => void act(`admin/students/${row.studentId}/certificate`,
                        `Cấp giấy xác nhận cho ${row.fullName}?`, `Đã cấp giấy xác nhận cho ${row.fullName}.`)}>
                        Cấp giấy
                      </Button>
                    )}
                    {row.certificate && !row.certificate.collectedAt && (
                      <Button variant="outline" className="sm" disabled={busy} onClick={() => void act(
                        `admin/certificates/${row.certificate!.id}/collect`,
                        `Xác nhận ${row.fullName} đã nhận giấy?`, `Đã ghi nhận ${row.fullName} nhận giấy.`)}>
                        Đã nhận giấy
                      </Button>
                    )}
                    {row.certificate && !row.certificate.collectedAt && (
                      <Button variant="outline" className="sm" disabled={busy} onClick={() => {
                        const certificate = row.certificate!;
                        const reason = askRevokeReason(certificate);
                        if (reason !== null)
                          void act(`admin/certificates/${certificate.id}/revoke`, null,
                            `Đã thu hồi giấy số ${certificate.number}.`, { reason });
                      }}>
                        Thu hồi
                      </Button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {data && (page > 1 || data.hasMore) && (
        <div className="badge-group">
          <Button variant="outline" className="sm" disabled={page === 1} onClick={() => setPage(page - 1)}>Trang trước</Button>
          <Button variant="outline" className="sm" disabled={!data.hasMore} onClick={() => setPage(page + 1)}>Trang sau</Button>
        </div>
      )}
    </>
  );
}

function formatIssuedDateLine(issuedAt: string) {
  const parts = new Intl.DateTimeFormat("vi-VN", {
    day: "2-digit",
    month: "2-digit",
    year: "numeric",
    timeZone: "Asia/Ho_Chi_Minh",
  }).formatToParts(new Date(issuedAt));
  const day = parts.find((p) => p.type === "day")?.value ?? "";
  const month = parts.find((p) => p.type === "month")?.value ?? "";
  const year = parts.find((p) => p.type === "year")?.value ?? "";
  return `Đồng Tháp, ngày ${day} tháng ${month} năm ${year}`;
}

function formatMaleCount(gender?: CertificatePrint["gender"]) {
  if (gender === "Male") return "01";
  if (gender === "Female") return "00";
  return "";
}

/** Printable certificate for the labor office. The system is a DEMO, so the page says it has no legal value. */
export function CertificatePrintView({ session, id }: { session: Session; id: string }) {
  const { data, error } = useData<CertificatePrint>(`admin/certificates/${id}`, session);
  const maleCount = data ? formatMaleCount(data.gender) : "";
  return (
    <>
      <div className="no-print">
        <Link href="/admin/certificates">Về danh sách giấy xác nhận</Link>
      </div>
      {error && <p className="error" role="alert">{error}</p>}
      {!data && !error && <p role="status">Đang tải dữ liệu…</p>}
      {data && (
        <>
          <article
            className={
              "card certificate-sheet" + (data.certificate.revokedAt ? " certificate-sheet--revoked" : "")
            }
            aria-labelledby="certificate-title"
          >
            <p className="certificate-watermark" aria-hidden="true">DEMO</p>

            <header className="certificate-header">
              <div className="certificate-org">
                <p className="certificate-org-top">Phòng Thiết bị và XDCB</p>
                <p className="certificate-org-sub"><strong>Tổ Quản trị và Môi trường</strong></p>
              </div>
              <div className="certificate-motto">
                <p className="certificate-motto-top"><strong>CỘNG HÒA XÃ HỘI CHỦ NGHĨA VIỆT NAM</strong></p>
                <p className="certificate-motto-sub"><strong>Độc lập – Tự do – Hạnh phúc</strong></p>
              </div>
            </header>

            <div className="certificate-title-block">
              <h1 id="certificate-title">BẢN XÁC NHẬN HOÀN THÀNH LAO ĐỘNG</h1>
              <p className="certificate-number">Số: {data.certificate.number}</p>
            </div>

            {data.certificate.revokedAt && (
              <div className="certificate-revoked-banner" role="alert">
                <span className="certificate-revoked-stamp">ĐÃ THU HỒI</span>
                <p>
                  Giấy đã bị thu hồi lúc {time(data.certificate.revokedAt)}.
                  {data.certificate.revocationReason ? ` Lý do: ${data.certificate.revocationReason}` : ""}
                </p>
              </div>
            )}

            <dl className="certificate-fields">
              <dt>Họ và tên</dt>
              <dd className="certificate-fullname">{data.fullName}</dd>
              <dt>Mã sinh viên</dt>
              <dd>{data.studentCode}</dd>
              <dt>Lớp</dt>
              <dd>{data.className}</dd>
              <dt>Khoa</dt>
              <dd>{data.faculty}</dd>
              <dt>Tổng số sinh viên</dt>
              <dd>01</dd>
              <dt>Nam</dt>
              <dd data-testid="certificate-male-count">{maleCount}</dd>
              <dt>Số buổi đã công nhận</dt>
              <dd>{`${formatSessions(data.certificate.totalSessions)} buổi`}</dd>
              <dt>Mốc áp dụng tại thời điểm cấp</dt>
              <dd>
                {`${data.certificate.requiredSessions} buổi${data.isReduced ? " (áp dụng mức giảm lao động)" : ""}`}
              </dd>
            </dl>

            <p className="certificate-statement">
              Xác nhận sinh viên có tên trên đã hoàn thành nghĩa vụ lao động theo mức áp dụng tại thời điểm cấp.
              Sinh viên nhận giấy và tự nộp về khoa quản lý.
            </p>

            <footer className="certificate-footer">
              <p className="certificate-date">{formatIssuedDateLine(data.certificate.issuedAt)}</p>
              <div className="certificate-signatures">
                <div className="certificate-sign-box">
                  <p className="certificate-sign-title"><strong>Đại diện ký tên</strong></p>
                  <p className="certificate-sign-hint">(Ký, ghi rõ họ tên)</p>
                  <div className="certificate-sign-space" aria-hidden="true" />
                </div>
                <div className="certificate-sign-box">
                  <p className="certificate-sign-title"><strong>Người xác nhận</strong></p>
                  <p className="certificate-sign-hint">(Ký, ghi rõ họ tên)</p>
                  <div className="certificate-sign-space" aria-hidden="true" />
                </div>
              </div>
            </footer>

            <p className="certificate-demo-note"><strong>DEMO – không có giá trị pháp lý.</strong></p>
          </article>
          <div className="form-footer no-print">
            <Button onClick={() => window.print()}>
              <Printer size={15} aria-hidden="true" />
              In giấy
            </Button>
          </div>
        </>
      )}
    </>
  );
}
