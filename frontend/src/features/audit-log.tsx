"use client";

import { useState } from "react";
import { History } from "lucide-react";
import { Button } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeading } from "@/components/ui/page-heading";
import { time, type Page, type Session } from "@/lib/api";
import { useData } from "@/lib/use-data";

const categories = ["Đợt lao động", "Đăng ký", "Kết quả", "Sinh viên", "Giấy xác nhận", "Danh mục", "Thông báo chung"];
const deletedTargetLabels: Record<string, string> = {
  activity: "Đợt đã xóa",
  faculty: "Khoa đã xóa",
  class: "Lớp đã xóa",
  student: "Sinh viên đã xóa",
};
type Row = {
  id: string; at: string; actor: string; category: string; action: string;
  targetType: string; targetId: string | null; target: string | null; reason: string | null;
};

export function AuditLog({ session }: { session: Session }) {
  const [filter, setFilter] = useState({ actorId: "", category: "", from: "", to: "", page: 1 });
  const query = new URLSearchParams(
    Object.entries(filter).filter(([, value]) => value !== "").map(([key, value]) => [key, String(value)]));
  const { data, error } = useData<Page<Row>>("admin/audit-logs?" + query, session);
  const actors = useData<{ id: string; username: string }[]>("admin/audit-logs/actors", session).data;
  const change = (key: string, value: string) => setFilter((current) => ({ ...current, [key]: value, page: 1 }));

  return (
    <>
      <PageHeading title="Nhật ký thao tác" icon={History} description="Ai đã làm gì, lúc nào và với đối tượng nào." />
      <div className="filter-card audit-filters">
        <label>Người thực hiện{" "}
          <select value={filter.actorId} onChange={(e) => change("actorId", e.target.value)}>
            <option value="">Tất cả</option>
            {actors?.map((actor) => <option key={actor.id} value={actor.id}>{actor.username}</option>)}
          </select>
        </label>
        <label>Loại{" "}
          <select value={filter.category} onChange={(e) => change("category", e.target.value)}>
            <option value="">Tất cả</option>
            {categories.map((category) => <option key={category}>{category}</option>)}
          </select>
        </label>
        <label>Từ ngày <input type="date" max={filter.to || undefined} value={filter.from} onChange={(e) => change("from", e.target.value)} /></label>
        <label>Đến ngày <input type="date" min={filter.from || undefined} value={filter.to} onChange={(e) => change("to", e.target.value)} /></label>
      </div>
      {error ? <p className="error" role="alert">{error}</p> : !data ? <p role="status">Đang tải nhật ký…</p> :
        data.items.length === 0 ? <EmptyState icon={History}>Chưa có thao tác nào.</EmptyState> :
        <div className="card scroll record-list">
          <table aria-label="Nhật ký thao tác">
            <thead><tr><th>Thời điểm</th><th>Người làm</th><th>Thao tác</th><th>Đối tượng</th><th>Lý do</th></tr></thead>
            <tbody>{data.items.map((row) => (
              <tr key={row.id}>
                <td className="record-title">{time(row.at)}</td>
                <td data-label="Người làm">{row.actor}</td>
                <td data-label="Thao tác">{row.action}<div className="cell-sub">{row.category}</div></td>
                <td data-label="Đối tượng">
                  {row.target ??
                    `${deletedTargetLabels[row.targetType] ?? row.targetType}${row.targetId ? ` ${row.targetId.slice(0, 8)}` : ""}`}
                </td>
                <td data-label="Lý do">{row.reason ?? "—"}</td>
              </tr>
            ))}</tbody>
          </table>
        </div>}
      {(filter.page > 1 || data?.hasMore) && <div className="pagination">
        <Button variant="outline" disabled={filter.page === 1} onClick={() => setFilter({ ...filter, page: filter.page - 1 })}>Trang trước</Button>
        <span>Trang {filter.page}</span>
        <Button variant="outline" disabled={!data?.hasMore} onClick={() => setFilter({ ...filter, page: filter.page + 1 })}>Trang sau</Button>
      </div>}
    </>
  );
}
