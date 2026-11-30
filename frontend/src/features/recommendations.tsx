"use client";

import Link from "next/link";
import { useState, type FormEvent } from "react";
import { CalendarDays, MapPin, Sparkles } from "lucide-react";
import { Button } from "@/components/ui/button";
import { PageHeading } from "@/components/ui/page-heading";
import { api, ApiError, laborCreditLabel, time, type Activity, type Session } from "@/lib/api";

type RecommendationResult = {
  mode: "Ai" | "Basic" | "Empty";
  fallbackCode: string | null;
  message: string;
  observedAt: string;
  recommendations: { activity: Activity; reason: string }[];
};

const fallbackLabels: Record<string, string> = {
  AI_NOT_CONFIGURED: "AI chưa được cấu hình.",
  AI_TIMEOUT: "AI phản hồi quá lâu.",
  AI_RATE_LIMITED: "Dịch vụ AI đang giới hạn lượt gọi.",
  AI_QUOTA_EXHAUSTED: "Dịch vụ AI đã hết hạn mức.",
  AI_INVALID_RESPONSE: "Kết quả AI không đáp ứng kiểm tra dữ liệu.",
  AI_CONTENT_BLOCKED: "Kết quả AI không vượt qua kiểm duyệt.",
  AI_CONTEXT_LIMIT: "Dữ liệu vượt giới hạn ngữ cảnh AI.",
};

export function Recommendations({ session }: { session: Session }) {
  const [result, setResult] = useState<RecommendationResult | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({});

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    setBusy(true);
    setResult(null);
    setError("");
    setFieldErrors({});
    try {
      const from = new Date(String(form.get("availableFrom")) + "+07:00");
      const to = new Date(String(form.get("availableTo")) + "+07:00");
      if (!Number.isFinite(from.getTime()) || !Number.isFinite(to.getTime()))
        throw new Error("Vui lòng chọn ngày giờ hợp lệ.");
      setResult(await api<RecommendationResult>("ai/recommendations", session, "POST", {
        availableFrom: from.toISOString(), availableTo: to.toISOString(),
        preference: String(form.get("preference") ?? ""),
      }));
    } catch (failure) {
      setError((failure as Error).message);
      if (failure instanceof ApiError) setFieldErrors(failure.fieldErrors);
    } finally {
      setBusy(false);
    }
  }

  return <>
    <PageHeading title="Gợi ý phù hợp" icon={Sparkles}
      description="Tìm tối đa 3 đợt lao động phù hợp với lịch rảnh và sở thích của bạn." />
    <form className="card recommendation-form" onSubmit={submit} aria-busy={busy}>
      <div className="form-section-head">
        <h2>Thời gian có thể tham gia</h2>
        <p>Giờ Việt Nam (UTC+07). Mỗi lần tìm tối đa 90 ngày.</p>
      </div>
      <div className="field-row">
        {([["availableFrom", "Rảnh từ"], ["availableTo", "Rảnh đến"]] as const).map(([name, label]) => (
          <div className="field" key={name}>
            <label htmlFor={name}>{label}</label>
            <input id={name} name={name} type="datetime-local" required disabled={busy}
              aria-invalid={!!fieldErrors[name]} aria-describedby={fieldErrors[name] ? name + "-error" : undefined} />
            {fieldErrors[name] && <span id={name + "-error"} className="error">{fieldErrors[name].join(" ")}</span>}
          </div>
        ))}
      </div>
      <div className="field">
        <label htmlFor="preference">Sở thích (không bắt buộc)</label>
        <textarea id="preference" name="preference" maxLength={500} disabled={busy}
          placeholder="Ví dụ: chăm sóc cây xanh, hỗ trợ thư viện…"
          aria-invalid={!!fieldErrors.preference} aria-describedby={fieldErrors.preference ? "preference-error" : undefined} />
        {fieldErrors.preference && <span id="preference-error" className="error">{fieldErrors.preference.join(" ")}</span>}
      </div>
      <p><small>Chỉ nhập sở thích công việc; tránh thông tin cá nhân hoặc bí mật. Việc nhận gợi ý chưa tạo đăng ký.</small></p>
      {error && <p role="alert" className="error">{error}</p>}
      <Button disabled={busy}><Sparkles size={16} aria-hidden="true" />{busy ? "Đang tìm gợi ý…" : "Tìm gợi ý"}</Button>
    </form>
    {busy && <p role="status" className="status-line">Đang kiểm tra lịch và tìm đợt phù hợp…</p>}
    {result && <section aria-label="Kết quả gợi ý">
      <div className="recommendation-summary">
        <div className="row between">
          <h2>Kết quả gợi ý</h2>
          <span className="badge status-completed">{result.mode === "Ai" ? "AI xếp hạng" : result.mode === "Basic" ? "Danh sách lọc cơ bản" : "Không có đợt phù hợp"}</span>
        </div>
        <p role="status">{result.message}</p>
        <small>Cập nhật lúc {time(result.observedAt)}. Hãy xem chi tiết và xác nhận để đăng ký.</small>
      </div>
      {result.fallbackCode && <p className="note-box">{fallbackLabels[result.fallbackCode] ?? "Dịch vụ AI tạm thời chưa khả dụng."}</p>}
      <div className="grid">
        {result.recommendations.map(({ activity, reason }) => <article className="card activity-card" key={activity.id}>
          <div className="activity-head">
            <span className={"badge status-" + activity.status.toLowerCase()}>Còn {activity.remainingSlots} chỗ</span>
            <span className="hours-chip">Dự kiến {laborCreditLabel(activity.creditSessions, activity.creditHours)}</span>
          </div>
          <h2>{activity.title}</h2>
          <ul className="meta">
            <li>
              <CalendarDays size={14} strokeWidth={1.75} aria-hidden="true" />
              <span>{time(activity.startAt)} – {time(activity.endAt)}</span>
            </li>
            <li>
              <MapPin size={14} strokeWidth={1.75} aria-hidden="true" />
              <span>{activity.location}</span>
            </li>
          </ul>
          <p className="note-box" style={{ marginBottom: "12px" }}>{reason}</p>
          <div className="activity-foot">
            <Link className="btn primary" href={"/student/activities/" + activity.id}>Xem chi tiết và đăng ký</Link>
          </div>
        </article>)}
      </div>
    </section>}
  </>;
}
