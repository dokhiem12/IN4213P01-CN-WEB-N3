"use client";

import { studentName, facultyName } from "@/lib/display-labels";
import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { useEffect, useState } from "react";
import { Building2, FileSpreadsheet, Search, UserPlus, Users, KeyRound } from "lucide-react";
import { Button } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeading } from "@/components/ui/page-heading";
import { StudentImportModal } from "@/features/student-import";
import { AcademicCatalogModal } from "@/features/academic-catalog";
import { useData } from "@/lib/use-data";
import { laborCreditLabel, type Session, type Page, type Student } from "@/lib/api";
import { Feedback, Pagination } from "@/features/portal-shared";

export function studentListQuery(search: string, page: number) {
  const params = new URLSearchParams();
  if (search) params.set("search", search);
  if (Number.isInteger(page) && page > 1 && page <= 5000) params.set("page", String(page));
  return params.size ? "?" + params : "";
}

export function Students({ session }: { session: Session }) {
  const params = useSearchParams();
  const query = params.get("search") ?? "";
  const [search, setSearch] = useState(query);
  const page = Number(params.get("page")) || 1;
  const listQuery = studentListQuery(query, page);
  const [catalogOpen, setCatalogOpen] = useState(false);
  const [importOpen, setImportOpen] = useState(false);
  function showList(term: string, nextPage: number) {
    window.history.replaceState(null, "", "/admin/students" + studentListQuery(term, nextPage));
  }
  useEffect(() => {
    if (search === query) return;
    const timer = window.setTimeout(() => showList(search, 1), 300);
    return () => window.clearTimeout(timer);
  }, [search, query]);
  const { data, error, reload } = useData<Page<Student>>(
    "admin/students?page=" + page + (query.trim() ? "&search=" + encodeURIComponent(query.trim()) : ""),
    session,
  );
  return (
    <>
      <PageHeading title="Sinh viên" icon={Users}
        description="Danh sách hồ sơ sinh viên và số buổi lao động đã công nhận."
        actions={
          <>
          <Button variant="outline" onClick={() => setCatalogOpen(true)}>
            <Building2 size={16} aria-hidden="true" /> Danh mục Khoa / Lớp
          </Button>
          <Button variant="outline" onClick={() => setImportOpen(true)}>
            <FileSpreadsheet size={16} aria-hidden="true" /> Nhập từ Excel
          </Button>
          <Link className="btn" href="/admin/students/password-resets"><KeyRound size={16} /> Khôi phục mật khẩu</Link>
          <Link className="btn primary" href="/admin/students/new">
            <UserPlus size={15} strokeWidth={1.75} aria-hidden="true" />
            Thêm sinh viên
          </Link>
          </>
        }
      />
      {catalogOpen && <AcademicCatalogModal session={session} onClose={() => setCatalogOpen(false)} />}
      {importOpen && <StudentImportModal session={session} onClose={() => setImportOpen(false)} onImported={reload} />}
      <div className="filter-card">
        <form
          className="filter student-search"
          onSubmit={(e) => {
            e.preventDefault();
            showList(search, 1);
          }}
        >
          <div className="input-icon">
            <Search size={17} aria-hidden="true" />
            <input
              type="search"
              aria-label="Tìm sinh viên"
              placeholder="Tìm theo mã sinh viên, họ tên hoặc lớp"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
            />
          </div>
          <Button>Tìm kiếm</Button>
        </form>
      </div>
      <Feedback error={error} loading={!data} />
      {data && data.items.length === 0 && (
        <EmptyState icon={Users}>
          {query.trim() ? "Không tìm thấy sinh viên phù hợp." : "Chưa có sinh viên."}
        </EmptyState>
      )}
      {data && data.items.length > 0 && (
        <div className="card scroll record-list">
          <table aria-label="Danh sách sinh viên" role="table">
            <thead>
              <tr>
                <th>Mã sinh viên</th>
                <th>Họ tên</th>
                <th>Lớp / khoa</th>
                <th>Ngành / khóa</th>
                <th>Số buổi</th>
                <th>Thao tác</th>
              </tr>
            </thead>
            <tbody role="rowgroup">
              {data.items.map((x) => (
                <tr key={x.id} role="row">
                  <td role="cell" data-label="Mã sinh viên">
                    <Link className="code-chip" href={"/admin/students/" + x.id + listQuery}>{x.studentCode}</Link>
                  </td>
                  <td role="cell" className="record-title">
                    <span className="cell-user">
                      <span className="avatar sm" aria-hidden="true">
                        {x.fullName.slice(0, 1).toUpperCase()}
                      </span>
                      <Link className="cell-title" href={"/admin/students/" + x.id + listQuery}>{studentName(x.fullName)}</Link>
                      {x.lockedAt && <span className="badge status-closed">Đã khóa</span>}
                    </span>
                  </td>
                  <td role="cell" data-label="Lớp / khoa">
                    <span className="cell-title">{x.className}</span>
                    <div className="cell-sub">{facultyName(x.faculty)}</div>
                  </td>
                  <td role="cell" data-label="Ngành / khóa">
                    <span>{x.major || "Chưa cập nhật"}</span>
                    {x.cohort && <div className="cell-sub">{x.cohort}</div>}
                  </td>
                  <td role="cell" data-label="Số buổi công nhận">
                    <span className="hours-chip accent">
                      {laborCreditLabel(x.totalRecognizedSessions)}
                    </span>
                  </td>
                  <td role="cell" className="record-actions">
                    <Link
                      className="btn sm"
                      href={"/admin/students/" + x.id + "/edit"}
                    >
                      Sửa
                    </Link>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {data && (page > 1 || data.hasMore) && (
        <Pagination page={page} hasMore={data.hasMore} onChange={next => showList(query, next)} />
      )}
    </>
  );
}
