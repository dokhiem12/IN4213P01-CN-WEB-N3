"use client";

import { studentName, facultyName } from "@/lib/display-labels";
import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { useEffect, useState } from "react";
import { Building2, FileSpreadsheet, Search, Trash2, UserPlus, Users, KeyRound, RotateCcw } from "lucide-react";
import { Button } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeading } from "@/components/ui/page-heading";
import { StudentImportModal } from "@/features/student-import";
import { AcademicCatalogModal } from "@/features/academic-catalog";
import { useData } from "@/lib/use-data";
import {
  ApiError,
  deleteStudent,
  laborCreditLabel,
  type AcademicClass,
  type AcademicFaculty,
  type Page,
  type Session,
  type Student,
} from "@/lib/api";
import { Feedback, Pagination } from "@/features/portal-shared";

export function studentListQuery(search: string, page: number, faculty = "", className = "") {
  const params = new URLSearchParams();
  if (search) params.set("search", search);
  if (faculty) params.set("faculty", faculty);
  if (className) params.set("className", className);
  if (Number.isInteger(page) && page > 1 && page <= 5000) params.set("page", String(page));
  return params.size ? "?" + params : "";
}

export function Students({ session }: { session: Session }) {
  const params = useSearchParams();
  const query = params.get("search") ?? "";
  const faculty = params.get("faculty") ?? "";
  const className = params.get("className") ?? "";
  const [search, setSearch] = useState(query);
  const page = Number(params.get("page")) || 1;
  const listQuery = studentListQuery(query, page, faculty, className);
  const [catalogOpen, setCatalogOpen] = useState(false);
  const [importOpen, setImportOpen] = useState(false);
  const [deletingId, setDeletingId] = useState<string | null>(null);
  const [actionError, setActionError] = useState("");
  const [actionMessage, setActionMessage] = useState("");

  const facultiesRes = useData<AcademicFaculty[]>("admin/catalog/faculties?includeInactive=true", session);
  const classesRes = useData<AcademicClass[]>("admin/catalog/classes?includeInactive=true", session);
  const faculties = Array.isArray(facultiesRes.data) ? facultiesRes.data : [];
  const allClasses = Array.isArray(classesRes.data) ? classesRes.data : [];

  const selectedFacultyObj = faculty
    ? faculties.find((f) => f.name.toLowerCase() === faculty.toLowerCase()) ?? null
    : null;

  const visibleClasses = !faculty
    ? allClasses
    : selectedFacultyObj
      ? allClasses.filter((c) => c.facultyId === selectedFacultyObj.id)
      : allClasses.filter((c) => c.facultyName.toLowerCase() === faculty.toLowerCase());

  const hasLegacyFaculty = Boolean(
    faculty && !faculties.some((f) => f.name.toLowerCase() === faculty.toLowerCase()),
  );
  const hasLegacyClass = Boolean(
    className && !visibleClasses.some((c) => c.name.toLowerCase() === className.toLowerCase()),
  );
  const hasActiveFilter = Boolean(search.trim() || query.trim() || faculty || className);

  function showList(term: string, nextPage: number, nextFaculty = faculty, nextClass = className) {
    window.history.replaceState(
      null,
      "",
      "/admin/students" + studentListQuery(term, nextPage, nextFaculty, nextClass),
    );
  }

  useEffect(() => {
    if (search === query) return;
    const timer = window.setTimeout(() => showList(search, 1, faculty, className), 300);
    return () => window.clearTimeout(timer);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [search, query, faculty, className]);

  const apiParams = new URLSearchParams();
  apiParams.set("page", String(page));
  if (query.trim()) apiParams.set("search", query.trim());
  if (faculty.trim()) apiParams.set("faculty", faculty.trim());
  if (className.trim()) apiParams.set("className", className.trim());

  const { data, error, reload } = useData<Page<Student>>(
    "admin/students?" + apiParams.toString(),
    session,
  );

  function handleFacultyChange(nextFaculty: string) {
    let nextClass = className;
    if (nextFaculty && nextClass) {
      const targetFac = faculties.find((f) => f.name.toLowerCase() === nextFaculty.toLowerCase());
      const validInNext = allClasses.some(
        (c) =>
          (targetFac
            ? c.facultyId === targetFac.id
            : c.facultyName.toLowerCase() === nextFaculty.toLowerCase()) &&
          c.name.toLowerCase() === nextClass.toLowerCase(),
      );
      if (!validInNext) nextClass = "";
    }
    showList(search, 1, nextFaculty, nextClass);
  }

  function handleClassChange(nextClass: string) {
    showList(search, 1, faculty, nextClass);
  }

  function handleClearFilters() {
    setSearch("");
    showList("", 1, "", "");
  }

  async function handleDeleteStudent(student: Student) {
    if (deletingId) return;
    const confirmed = window.confirm(
      `Xóa vĩnh viễn hồ sơ sinh viên "${student.studentCode} — ${student.fullName}" và tài khoản đăng nhập? Thao tác này không thể hoàn tác.`,
    );
    if (!confirmed) return;

    setDeletingId(student.id);
    setActionError("");
    setActionMessage("");
    try {
      await deleteStudent(student.id, session);
      setActionMessage(`Đã xóa hồ sơ sinh viên "${student.studentCode} — ${student.fullName}".`);
      reload();
    } catch (failure) {
      setActionError(
        failure instanceof ApiError
          ? failure.message
          : "Không thể xóa sinh viên. Vui lòng thử lại.",
      );
    } finally {
      setDeletingId(null);
    }
  }

  const totalCount = data ? (data.totalCount ?? data.items.length) : null;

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
      {catalogOpen && (
        <AcademicCatalogModal
          session={session}
          onClose={() => {
            setCatalogOpen(false);
            facultiesRes.reload();
            classesRes.reload();
          }}
        />
      )}
      {importOpen && <StudentImportModal session={session} onClose={() => setImportOpen(false)} onImported={reload} />}
      <div className="filter-card">
        <form
          className="filter student-search"
          onSubmit={(e) => {
            e.preventDefault();
            showList(search, 1, faculty, className);
          }}
        >
          <div className="input-icon student-search-input">
            <Search size={17} aria-hidden="true" />
            <input
              type="search"
              aria-label="Tìm sinh viên"
              placeholder="Tìm theo mã sinh viên hoặc họ tên"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
            />
          </div>
          <select
            aria-label="Lọc theo khoa"
            value={faculty}
            onChange={(e) => handleFacultyChange(e.target.value)}
          >
            <option value="">Tất cả khoa</option>
            {hasLegacyFaculty && <option value={faculty}>{faculty}</option>}
            {faculties.map((f) => (
              <option key={f.id} value={f.name}>
                {f.isActive === false ? `${facultyName(f.name)} (Ngừng sử dụng)` : facultyName(f.name)}
              </option>
            ))}
          </select>
          <select
            aria-label="Lọc theo lớp"
            value={className}
            onChange={(e) => handleClassChange(e.target.value)}
          >
            <option value="">Tất cả lớp</option>
            {hasLegacyClass && <option value={className}>{className}</option>}
            {visibleClasses.map((c) => (
              <option key={c.id} value={c.name}>
                {c.isActive === false || c.facultyIsActive === false ? `${c.name} (Ngừng sử dụng)` : c.name}
              </option>
            ))}
          </select>
          <Button type="submit">Tìm kiếm</Button>
          {hasActiveFilter && (
            <Button type="button" variant="outline" onClick={handleClearFilters}>
              <RotateCcw size={15} aria-hidden="true" /> Xóa lọc
            </Button>
          )}
        </form>
        {totalCount !== null && (
          <p className="student-filter-summary" role="status">
            Tìm thấy <strong>{totalCount.toLocaleString("vi-VN")}</strong> sinh viên
            {(page > 1 || data?.hasMore) && ` (trang ${page})`}
          </p>
        )}
      </div>
      {actionError && (
        <p className="error" role="alert" style={{ marginBottom: 12 }}>
          {actionError}
        </p>
      )}
      {actionMessage && (
        <p className="success" role="status" style={{ marginBottom: 12 }}>
          {actionMessage}
        </p>
      )}
      <Feedback error={error} loading={!data} />
      {data && data.items.length === 0 && (
        <EmptyState icon={Users}>
          {query.trim() || faculty || className ? "Không tìm thấy sinh viên phù hợp." : "Chưa có sinh viên."}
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
                    <div className="row" style={{ gap: 6, flexWrap: "nowrap" }}>
                      <Link
                        className="btn sm"
                        href={"/admin/students/" + x.id + "/edit"}
                      >
                        Sửa
                      </Link>
                      <Button
                        type="button"
                        variant="outline"
                        className="sm danger-outline"
                        disabled={deletingId !== null}
                        aria-label={`Xóa sinh viên ${x.studentCode}`}
                        onClick={() => void handleDeleteStudent(x)}
                      >
                        <Trash2 size={14} aria-hidden="true" />
                        {deletingId === x.id ? "Đang xóa…" : "Xóa"}
                      </Button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {data && (page > 1 || data.hasMore) && (
        <Pagination page={page} hasMore={data.hasMore} onChange={next => showList(query, next, faculty, className)} />
      )}
    </>
  );
}
