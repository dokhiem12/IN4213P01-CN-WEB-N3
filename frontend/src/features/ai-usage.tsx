"use client";

import { useEffect, useState, type FormEvent } from "react";
import { Button } from "@/components/ui/button";
import { api, ApiError, time, type Session } from "@/lib/api";

type Metrics = {
  requestCount: number;
  successfulRequests: number;
  failedRequests: number;
  inputTokens: number | null;
  outputTokens: number | null;
  inputReportedRequests: number;
  outputReportedRequests: number;
};
type UsageReport = {
  from: string;
  to: string;
  observedAt: string;
  totals: Metrics;
  groups: { operation: string; model: string; metrics: Metrics }[];
};
type ReportResponse = { key: string; data: UsageReport | null; error: string; fieldErrors: Record<string, string[]> };
const operations: Record<string, string> = { chat: "Chat", embedding: "Embedding (RAG)", moderation: "Kiểm duyệt" };
const number = (value: number) => value.toLocaleString("vi-VN");

function defaultRange() {
  const to = new Date(Date.now() + 7 * 3600000).toISOString().slice(0, 10);
  const from = new Date(new Date(to + "T00:00:00Z").getTime() - 6 * 86400000).toISOString().slice(0, 10);
  return { from, to };
}

function Tokens({ value, reported, requests }: { value: number | null; reported: number; requests: number }) {
  return <>
    <span>{value === null ? "Chưa có số liệu" : number(value)}</span>
    <small style={{ display: "block" }}>Có số liệu: {number(reported)}/{number(requests)} lượt</small>
  </>;
}

export function AiUsagePanel({ session }: { session: Session }) {
  const [range, setRange] = useState(defaultRange);
  const [query, setQuery] = useState(range);
  const [revision, setRevision] = useState(0);
  const [response, setResponse] = useState<ReportResponse | null>(null);
  const key = [session.account.id, session.accessToken, query.from, query.to, revision].join("/");
  const current = response?.key === key ? response : null;
  const loading = current === null;
  const data = current?.data;
  const fieldErrors = current?.fieldErrors ?? {};

  useEffect(() => {
    let active = true;
    api<UsageReport>("admin/ai/usage?from=" + encodeURIComponent(query.from) + "&to=" + encodeURIComponent(query.to), session)
      .then(data => { if (active) setResponse({ key, data, error: "", fieldErrors: {} }); })
      .catch((error: Error) => {
        if (active) setResponse({ key, data: null, error: error.message,
          fieldErrors: error instanceof ApiError ? error.fieldErrors : {} });
      });
    return () => { active = false; };
  }, [key, query.from, query.to, session]);

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setQuery({ ...range });
    setRevision(value => value + 1);
  }

  return <>
    <h1>Thống kê AI</h1>
    <p>Theo dõi các lượt gọi provider đã ghi nhận và token được provider trả về.</p>
    <form className="filter" onSubmit={submit} aria-busy={loading}>
      {([ ["from", "Từ ngày"], ["to", "Đến ngày"] ] as const).map(([name, label]) =>
        <div key={name}>
          <label htmlFor={"usage-" + name}>{label}</label>
          <input id={"usage-" + name} type="date" required disabled={loading} value={range[name]}
            onChange={event => setRange(value => ({ ...value, [name]: event.target.value }))}
            aria-invalid={!!fieldErrors[name]} aria-describedby={fieldErrors[name] ? "usage-" + name + "-error" : undefined} />
          {fieldErrors[name] && <span className="error" id={"usage-" + name + "-error"}>{fieldErrors[name].join(" ")}</span>}
        </div>)}
      <Button disabled={loading}>{loading ? "Đang tải thống kê…" : "Xem thống kê"}</Button>
    </form>
    <p><small>Ngày theo giờ Việt Nam, bao gồm cả ngày kết thúc; mỗi lần xem tối đa 366 ngày. Mặc định 7 ngày gần nhất.</small></p>
    {loading && <p role="status">Đang tải thống kê AI…</p>}
    {current?.error && <p role="alert" className="error">{current.error}</p>}
    {data && <>
      <p role="status">Dữ liệu từ {data.from} đến {data.to}. Cập nhật lúc {time(data.observedAt)}.</p>
      <div className="stats">
        {([ ["Lượt gọi đã ghi nhận", data.totals.requestCount], ["Thành công", data.totals.successfulRequests],
          ["Lỗi / hủy", data.totals.failedRequests] ] as const).map(([label, value]) =>
          <article className="card stat" key={label}><span>{label}</span><strong>{number(value)}</strong></article>)}
        <article className="card stat"><span>Token đầu vào đã biết</span>
          <Tokens value={data.totals.inputTokens} reported={data.totals.inputReportedRequests} requests={data.totals.requestCount} />
        </article>
        <article className="card stat"><span>Token đầu ra đã biết</span>
          <Tokens value={data.totals.outputTokens} reported={data.totals.outputReportedRequests} requests={data.totals.requestCount} />
        </article>
      </div>
      <p>Một yêu cầu của sinh viên có thể tạo nhiều lượt gọi chat, embedding và kiểm duyệt. Thành công là trạng thái gọi provider, không phải kết quả đăng ký hay kết luận kiểm duyệt.</p>
      <p>Token là tổng phần đã được dịch vụ AI cung cấp; lượt thiếu số liệu không được tính là 0. Token đầu vào bao gồm cả embedding phục vụ RAG.</p>
      {data.groups.length === 0 ? <p>Chưa có lượt gọi AI được ghi nhận trong khoảng ngày này.</p> :
        <div className="scroll" role="region" aria-label="Bảng thống kê AI" tabIndex={0}>
          <table>
            <caption>Thống kê theo chức năng và model</caption>
            <thead><tr><th scope="col">Chức năng</th><th scope="col">Model</th><th scope="col">Lượt gọi</th>
              <th scope="col">Thành công</th><th scope="col">Lỗi / hủy</th><th scope="col">Token đầu vào đã biết</th><th scope="col">Token đầu ra đã biết</th></tr></thead>
            <tbody>{data.groups.map(group => <tr key={group.operation + "/" + group.model}>
              <td>{operations[group.operation] ?? group.operation}</td>
              <td style={{ overflowWrap: "anywhere", maxWidth: "16rem" }}>{group.model}</td>
              <td>{number(group.metrics.requestCount)}</td><td>{number(group.metrics.successfulRequests)}</td><td>{number(group.metrics.failedRequests)}</td>
              <td><Tokens value={group.metrics.inputTokens} reported={group.metrics.inputReportedRequests} requests={group.metrics.requestCount} /></td>
              <td><Tokens value={group.metrics.outputTokens} reported={group.metrics.outputReportedRequests} requests={group.metrics.requestCount} /></td>
            </tr>)}</tbody>
          </table>
        </div>}
    </>}
  </>;
}
