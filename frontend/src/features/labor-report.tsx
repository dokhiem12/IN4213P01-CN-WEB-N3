"use client";

import Link from "next/link";
import { useState } from "react";
import { exportExcel, exportPdf } from "./labor-report-export";
import {
  Users,
  CheckCircle2,
  AlertCircle,
  FileText,
  ClipboardList,
} from "lucide-react";

import { Button } from "@/components/ui/button";
import { PageHeading } from "@/components/ui/page-heading";
import { EmptyState } from "@/components/ui/empty-state";
import { useData } from "@/lib/use-data";
import {
  api,
  formatSessions,
  type Page,
  type Session,
} from "@/lib/api";

type Summary = {
  totalStudents: number;
  completedStudents: number;
  incompleteStudents: number;
  noPolicyStudents: number;
};

type ReportGroup = {
  name: string | null;
  summary: Summary;
};

type Shortfall = {
  studentId: string;
  studentCode: string;
  fullName: string;
  faculty: string;
  className: string;
  cohort: string | null;
  totalSessions: number;
  requiredSessions: number;
  missingSessions: number;
};

export type Report = {
  year: number;
  summary: Summary;
  byFaculty: ReportGroup[];
  byClass: ReportGroup[];
  byCohort: ReportGroup[];
  monthly: {
    month: number;
    participatedCount: number;
  }[];
  outcomes: {
    completed: number;
    absent: number;
    cancelled: number;
    pending: number;
    finalized: number;
    completionRate: number | null;
    absenceRate: number | null;
    cancellationRate: number | null;
  };
  students: Page<Shortfall>;
  options: {
    faculties: string[];
    classes: string[];
    cohorts: string[];
  };
};

const number = (value: number) =>
  value.toLocaleString("vi-VN");

const dimensions = {
  byFaculty: "Khoa",
  byClass: "Lớp",
  byCohort: "Khóa học",
} as const;

function currentYear() {
  return new Date(Date.now() + 7 * 3600000)
    .getUTCFullYear();
}

export function LaborReportPanel({
  session,
}: {
  session: Session;
}) {
  const [filter, setFilter] = useState({
    faculty: "",
    className: "",
    cohort: "",
    year: currentYear(),
    page: 1,
  });

  const [dimension, setDimension] =
    useState<keyof typeof dimensions>("byFaculty");
    const [exporting, setExporting] =
  useState<"excel" | "pdf" | null>(null);

const [exportError, setExportError] = useState("");

  const params = new URLSearchParams({
    year: String(filter.year),
    page: String(filter.page),
  });

  if (filter.faculty)
    params.set("faculty", filter.faculty);

  if (filter.className)
    params.set("className", filter.className);

  if (filter.cohort)
    params.set("cohort", filter.cohort);

  const { data, error, reload } = useData<Report>(
    "admin/reports/labor?" + params.toString(),
    session
  );

  const loading = !data && !error;
  async function downloadReport(type: "excel" | "pdf") {
  setExportError("");

  let printWindow: Window | null = null;

  if (type === "pdf") {
    printWindow = window.open("", "_blank");

    if (!printWindow) {
      setExportError(
        "Vui lòng cho phép cửa sổ bật lên để xuất PDF."
      );
      return;
    }

    printWindow.opener = null;
    printWindow.document.body.textContent =
      "Đang chuẩn bị báo cáo...";
  }

  setExporting(type);

  try {
    const exportParams = new URLSearchParams(params);
    exportParams.delete("page");

    const report = await api<Report>(
      "admin/reports/labor/export?" +
        exportParams.toString(),
      session
    );

    if (type === "excel") {
      await exportExcel(report, filter);
    } else if (printWindow && !printWindow.closed) {
      exportPdf(report, filter, printWindow);
    }
  } catch (error) {
    printWindow?.close();

    setExportError(
      error instanceof Error
        ? error.message
        : "Không thể xuất báo cáo."
    );
  } finally {
    setExporting(null);
  }
}

  const maxMonthly = Math.max(
    0,
    ...(data?.monthly.map(
      (x) => x.participatedCount
    ) ?? [])
  );

  const filterFields = [
    {
      key: "faculty",
      label: "Khoa",
      options: data?.options.faculties ?? [],
    },
    {
      key: "className",
      label: "Lớp",
      options: data?.options.classes ?? [],
    },
    {
      key: "cohort",
      label: "Khóa học",
      options: data?.options.cohorts ?? [],
    },
  ] as const;

  return (
    <>
      <PageHeading
  title="Báo cáo & thống kê lao động"
  icon={FileText}
  description="Theo dõi tiến độ lao động và kết quả tham gia của sinh viên."
  actions={
    <>
      <Button
        disabled={!data || exporting !== null}
        onClick={() => downloadReport("excel")}
      >
        {exporting === "excel"
          ? "Đang xuất Excel..."
          : "Xuất Excel"}
      </Button>

      <Button
        variant="outline"
        disabled={!data || exporting !== null}
        onClick={() => downloadReport("pdf")}
      >
        {exporting === "pdf"
          ? "Đang xuất PDF..."
          : "Xuất PDF"}
      </Button>
    </>
  }
/>

{exportError && (
  <p role="alert" className="error">
    {exportError}
  </p>
)}

      <div className="filter-card">
        <div className="filter report-filters">

          {filterFields.map((field) => {
            const selected = filter[field.key];

            const options = Array.from(
              new Set([
                ...field.options,
                ...(selected ? [selected] : []),
              ])
            );

            return (
              <div key={field.key}>
                <label htmlFor={field.key}>
                  {field.label}
                </label>

                <select
                  id={field.key}
                  value={selected}
                  disabled={loading}
                  onChange={(event) =>
                    setFilter((old) => ({
                      ...old,
                      [field.key]: event.target.value,
                      page: 1,
                    }))
                  }
                >
                  <option value="">Tất cả</option>

                  {options.map((option) => (
                    <option key={option} value={option}>
                      {option}
                    </option>
                  ))}
                </select>
              </div>
            );
          })}

          <div>
            <label htmlFor="report-year">Năm thống kê</label>

            <select
              id="report-year"
              value={filter.year}
              onChange={(event) =>
                setFilter((old) => ({
                  ...old,
                  year: Number(event.target.value),
                  page: 1,
                }))
              }
            >
              {(() => {
                const maxYear = currentYear();
                const minYear = Math.min(2024, filter.year);
                return Array.from(
                  { length: maxYear - minYear + 1 },
                  (_, i) => maxYear - i
                ).map((year) => (
                  <option key={year} value={year}>
                    {year}
                  </option>
                ));
              })()}
            </select>
          </div>

          <Button
            variant="outline"
            onClick={() =>
              setFilter({
                faculty: "",
                className: "",
                cohort: "",
                year: currentYear(),
                page: 1,
              })
            }
          >
            Đặt lại bộ lọc
          </Button>

          <Button onClick={reload}>Tải lại</Button>
        </div>

        <p>
          <small>
            Tổng số buổi tính tích lũy, không theo năm đang chọn.
            Năm thống kê chỉ áp dụng cho biểu đồ lượt tham gia
            và tỷ lệ kết quả đăng ký.
          </small>
        </p>
      </div>

      {loading && (
        <p role="status" className="status-line">
          Đang tải báo cáo...
        </p>
      )}

      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}

      {data && (
        <>
          {/* Thong ke tong quan */}
          <div className="stats report-stats">
            {([
              ["Tổng sinh viên", data.summary.totalStudents, Users],
              ["Đã đủ buổi", data.summary.completedStudents, CheckCircle2],
              ["Chưa đủ buổi", data.summary.incompleteStudents, AlertCircle],
              ["Chưa có chính sách", data.summary.noPolicyStudents, ClipboardList],
            ] as const).map(([label, value, Icon]) => (
              <article className="card stat" key={label}>
                <div className="stat-head">
                  <span>{label}</span>
                  <span className="stat-icon">
                    <Icon size={18} aria-hidden="true" />
                  </span>
                </div>

                <strong>{number(value)}</strong>
              </article>
            ))}
          </div>

          {/* Bieu do theo thang */}
          <section className="card">
            <h2>
              Lượt tham gia theo tháng – {data.year}
            </h2>

            <p className="mb-4 text-sm text-gray-600">
              Thống kê các lượt được điểm danh có mặt.
            </p>

            {maxMonthly === 0 ? (
              <p className="muted">{`Chưa ghi nhận lượt tham gia nào trong năm ${data.year} với bộ lọc này.`}</p>
            ) : (
              <div className="monthly-chart">
                {data.monthly.map(({ month, participatedCount }) => (
                  <div key={month}>
                    <span>T{month}</span>
                    <div className="monthly-track" aria-hidden="true">
                      <div style={{ width: (participatedCount / maxMonthly) * 100 + "%" }} />
                    </div>
                    <strong>{number(participatedCount)}</strong>
                  </div>
                ))}
              </div>
            )}
          </section>

          {/* Ty le ket qua */}
          <section className="card">
            <h2>
              Tỷ lệ kết quả đăng ký – {data.year}
            </h2>

            <p className="mb-4 text-sm text-gray-600">
              {`Tính trên ${number(data.outcomes.finalized)} lượt đã có trạng thái cuối cùng. Còn ${number(data.outcomes.pending)} lượt chưa có kết quả.`}
            </p>

            {([
              ["Hoàn thành / đã xét kết quả", data.outcomes.completed, data.outcomes.completionRate, "var(--success)"],
              ["Vắng mặt", data.outcomes.absent, data.outcomes.absenceRate, "var(--danger)"],
              ["Hủy đăng ký", data.outcomes.cancelled, data.outcomes.cancellationRate, "var(--warning)"],
            ] as const).map(([label, count, rate, color]) => (
              <div key={label} className="mb-5">
                <div className="mb-2 flex flex-wrap justify-between gap-2">
                  <span>{label}</span>

                  <strong>
                    {`${number(count)} lượt · ${rate === null ? "Chưa có dữ liệu" : formatSessions(rate) + "%"}`}
                  </strong>
                </div>

                <div className="h-3 overflow-hidden rounded-full bg-gray-100">
                  <div
                    className="h-full rounded-full"
                    style={{
                      width: `${rate ?? 0}%`,
                      backgroundColor: color,
                    }}
                  />
                </div>
              </div>
            ))}
          </section>

          {/* Thong ke theo nhom */}
          <section className="card">
            <h2>Thống kê theo đơn vị</h2>

            <div className="my-4 flex flex-wrap gap-2">
              {Object.entries(dimensions).map(([key, label]) => (
                <Button
                  key={key}
                  variant={dimension === key
                    ? "default"
                    : "outline"}
                  onClick={() =>
                    setDimension(key as keyof typeof dimensions)
                  }
                >
                  {label}
                </Button>
              ))}
            </div>

            <div className="scroll record-list report-list">
              <table role="table">
                <thead>
                  <tr>
                    <th>{dimensions[dimension]}</th>
                    <th>Tổng SV</th>
                    <th>Đủ buổi</th>
                    <th>Thiếu buổi</th>
                    <th>Chưa có chính sách</th>
                  </tr>
                </thead>

                <tbody role="rowgroup">
                  {data[dimension].map((group) => (
                    <tr role="row" key={group.name ?? "unknown"}>
                      <td role="cell" data-label={dimensions[dimension]} className="record-title">{group.name ?? "Chưa cập nhật"}</td>
                      <td role="cell" data-label="Tổng SV">{number(group.summary.totalStudents)}</td>
                      <td role="cell" data-label="Đủ buổi">{number(group.summary.completedStudents)}</td>
                      <td role="cell" data-label="Thiếu buổi">{number(group.summary.incompleteStudents)}</td>
                      <td role="cell" data-label="Chưa có chính sách">{number(group.summary.noPolicyStudents)}</td>
                    </tr>
                  ))}

                  {data[dimension].length === 0 && (
                    <tr>
                      <td className="record-title" colSpan={5}>
                        Không có dữ liệu phù hợp.
                      </td>
                    </tr>
                  )}
                </tbody>
              </table>
            </div>
          </section>

          {/* Danh sach sinh vien thieu buoi */}
          <section className="card">
            <h2>
              Danh sách sinh viên còn thiếu buổi
            </h2>

            <p className="mb-4">
              Tổng cộng:{" "}
              {number(data.summary.incompleteStudents)}
              {" "}sinh viên.
            </p>

            {data.students.items.length === 0 ? (
              <EmptyState icon={ClipboardList}>
                Không có sinh viên thiếu buổi trong trang này.
              </EmptyState>
            ) : (
              <div className="scroll record-list report-list">
                <table role="table">
                  <thead>
                    <tr>
                      <th>Mã SV</th>
                      <th>Họ và tên</th>
                      <th>Khoa</th>
                      <th>Lớp</th>
                      <th>Khóa</th>
                      <th>Đã đạt</th>
                      <th>Yêu cầu</th>
                      <th>Còn thiếu</th>
                    </tr>
                  </thead>

                  <tbody role="rowgroup">
                    {data.students.items.map((student) => (
                      <tr role="row" key={student.studentId}>
                        <td role="cell" data-label="Mã SV"><Link className="cell-title" href={"/admin/students/" + student.studentId}>{student.studentCode}</Link></td>
                        <td role="cell" data-label="Họ và tên"><Link className="cell-title" href={"/admin/students/" + student.studentId}>{student.fullName}</Link></td>
                        <td role="cell" data-label="Khoa">{student.faculty}</td>
                        <td role="cell" data-label="Lớp">{student.className}</td>
                        <td role="cell" data-label="Khóa">{student.cohort ?? "—"}</td>
                        <td role="cell" data-label="Đã đạt">
                          {formatSessions(student.totalSessions)}
                        </td>
                        <td role="cell" data-label="Yêu cầu">{student.requiredSessions}</td>
                        <td role="cell" data-label="Còn thiếu" className="font-semibold text-red-700">
                          {formatSessions(student.missingSessions)}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}

            <div className="pagination">
              <Button
                variant="outline"
                disabled={filter.page <= 1}
                onClick={() =>
                  setFilter((old) => ({
                    ...old,
                    page: old.page - 1,
                  }))
                }
              >
                Trang trước
              </Button>

              <span>Trang {data.students.pageNumber}</span>

              <Button
                variant="outline"
                disabled={!data.students.hasMore}
                onClick={() =>
                  setFilter((old) => ({
                    ...old,
                    page: old.page + 1,
                  }))
                }
              >
                Trang sau
              </Button>
            </div>
          </section>
        </>
      )}
    </>
  );
}