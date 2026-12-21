import type { Report } from "./labor-report";

type ExportFilters = {
  faculty: string;
  className: string;
  cohort: string;
  year: number;
};

type Cell = string | number;

type Section = {
  name: string;
  headers: string[];
  rows: Cell[][];
};

function getSections(
  report: Report,
  filter: ExportFilters
): Section[] {
  const groupHeaders = [
    "Tên đơn vị",
    "Tổng sinh viên",
    "Đủ buổi",
    "Thiếu buổi",
    "Chưa có chính sách",
  ];

  function groupRows(groups: Report["byFaculty"]): Cell[][] {
    return groups.map((group) => [
      group.name ?? "Chưa cập nhật",
      group.summary.totalStudents,
      group.summary.completedStudents,
      group.summary.incompleteStudents,
      group.summary.noPolicyStudents,
    ]);
  }

  return [
    {
      name: "Tổng quan",
      headers: ["Nội dung", "Giá trị"],
      rows: [
        ["Năm thống kê", report.year],
        ["Khoa", filter.faculty || "Tất cả"],
        ["Lớp", filter.className || "Tất cả"],
        ["Khóa học", filter.cohort || "Tất cả"],
        ["Tổng sinh viên", report.summary.totalStudents],
        ["Đã đủ buổi", report.summary.completedStudents],
        ["Chưa đủ buổi", report.summary.incompleteStudents],
        ["Chưa có chính sách", report.summary.noPolicyStudents],
      ],
    },
    {
      name: "Lượt tham gia",
      headers: ["Tháng", "Lượt tham gia"],
      rows: report.monthly.map((item) => [
        item.month,
        item.participatedCount,
      ]),
    },
    {
      name: "Kết quả đăng ký",
      headers: ["Trạng thái", "Số lượt", "Tỷ lệ (%)"],
      rows: [
        [
          "Hoàn thành / đã xét kết quả",
          report.outcomes.completed,
          report.outcomes.completionRate ?? "Chưa có dữ liệu",
        ],
        [
          "Vắng mặt",
          report.outcomes.absent,
          report.outcomes.absenceRate ?? "Chưa có dữ liệu",
        ],
        [
          "Hủy đăng ký",
          report.outcomes.cancelled,
          report.outcomes.cancellationRate ?? "Chưa có dữ liệu",
        ],
        [
          "Chưa có kết quả",
          report.outcomes.pending,
          "Không tính tỷ lệ",
        ],
      ],
    },
    {
      name: "Theo khoa",
      headers: groupHeaders,
      rows: groupRows(report.byFaculty),
    },
    {
      name: "Theo lớp",
      headers: groupHeaders,
      rows: groupRows(report.byClass),
    },
    {
      name: "Theo khóa học",
      headers: groupHeaders,
      rows: groupRows(report.byCohort),
    },
    {
      name: "Sinh viên thiếu buổi",
      headers: [
        "Mã sinh viên",
        "Họ và tên",
        "Khoa",
        "Lớp",
        "Khóa học",
        "Đã đạt",
        "Yêu cầu",
        "Còn thiếu",
      ],
      rows: report.students.items.map((student) => [
        student.studentCode,
        student.fullName,
        student.faculty,
        student.className,
        student.cohort ?? "",
        student.totalSessions,
        student.requiredSessions,
        student.missingSessions,
      ]),
    },
  ];
}

export async function exportExcel(
  report: Report,
  filter: ExportFilters
) {
  const ExcelJS = await import("exceljs");
  const workbook = new ExcelJS.Workbook();

  workbook.creator = "Student Labor Management";
  workbook.created = new Date();

  for (const section of getSections(report, filter)) {
    const sheet = workbook.addWorksheet(section.name);

    sheet.addRow(section.headers);
    sheet.addRows(section.rows);

    sheet.getRow(1).font = {
      bold: true,
      color: { argb: "FFFFFFFF" },
    };

    sheet.getRow(1).fill = {
      type: "pattern",
      pattern: "solid",
      fgColor: { argb: "FF077659" },
    };

    sheet.getRow(1).height = 25;

    sheet.columns.forEach((column, index) => {
      const width = section.rows.reduce(
        (max, row) =>
          Math.max(max, String(row[index] ?? "").length),
        section.headers[index].length
      );

      column.width = Math.min(45, Math.max(16, width + 4));
    });

    sheet.views = [{ state: "frozen", ySplit: 1 }];
  }

  const buffer = await workbook.xlsx.writeBuffer();
  const bytes = new Uint8Array(buffer);

  const blob = new Blob([bytes.buffer], {
    type: "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
  });

  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");

  link.href = url;
  link.download = `bao-cao-lao-dong-${report.year}.xlsx`;

  document.body.appendChild(link);
  link.click();
  link.remove();

  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

export function exportPdf(
  report: Report,
  filter: ExportFilters,
  printWindow: Window
) {
  const doc = printWindow.document;

  doc.title = `bao-cao-lao-dong-${report.year}`;
  doc.documentElement.lang = "vi";
  doc.body.replaceChildren();

  const style = doc.createElement("style");

  style.textContent = `
    @page {
      size: A4 landscape;
      margin: 12mm;
    }

    body {
      font-family: Arial, sans-serif;
      color: #142e2a;
      padding: 20px;
      font-size: 12px;
    }

    h1 {
      color: #077659;
      text-align: center;
      margin-bottom: 8px;
    }

    h2 {
      color: #077659;
      margin-top: 24px;
      break-after: avoid;
    }

    p.subtitle {
      text-align: center;
    }

    table {
      width: 100%;
      border-collapse: collapse;
      margin-bottom: 18px;
    }

    th, td {
      border: 1px solid #cbd5d1;
      padding: 8px;
      text-align: left;
      overflow-wrap: anywhere;
    }

    th {
      background: #e1f5ec;
      font-weight: bold;
    }

    thead {
      display: table-header-group;
    }

    tr {
      break-inside: avoid;
    }

    .chart-row {
      display: flex;
      align-items: center;
      gap: 8px;
      margin: 5px 0;
    }

    .chart-label {
      width: 40px;
    }

    .chart-bar {
      height: 14px;
      border-radius: 3px;
      background: #077659;
      print-color-adjust: exact;
      -webkit-print-color-adjust: exact;
    }

    @media print {
      body {
        padding: 0;
      }
    }
  `;

  doc.head.appendChild(style);

  const title = doc.createElement("h1");
  title.textContent = "BÁO CÁO & THỐNG KÊ LAO ĐỘNG";
  doc.body.appendChild(title);

  const subtitle = doc.createElement("p");
  subtitle.className = "subtitle";
  subtitle.textContent = `Năm thống kê: ${report.year}`;
  doc.body.appendChild(subtitle);

  const note = doc.createElement("p");
  note.textContent =
    "Tổng số buổi tính tích lũy. Tỷ lệ kết quả không tính lượt đang chờ xử lý.";
  doc.body.appendChild(note);

  for (const section of getSections(report, filter)) {
    const heading = doc.createElement("h2");
    heading.textContent = section.name;
    doc.body.appendChild(heading);

    if (section.name === "Lượt tham gia") {
      const chart = doc.createElement("div");
      chart.style.marginBottom = "20px";
      chart.style.breakInside = "avoid";

      const max = Math.max(
        1,
        ...report.monthly.map((item) => item.participatedCount)
      );

      for (const item of report.monthly) {
        const row = doc.createElement("div");
        row.className = "chart-row";

        const label = doc.createElement("span");
        label.className = "chart-label";
        label.textContent = `T${item.month}`;

        const bar = doc.createElement("div");
        bar.className = "chart-bar";
        bar.style.width = `${item.participatedCount / max * 75}%`;

        const count = doc.createElement("span");
        count.textContent = String(item.participatedCount);

        row.append(label, bar, count);
        chart.appendChild(row);
      }

      doc.body.appendChild(chart);
    }

    const table = doc.createElement("table");
    const thead = table.createTHead();
    const headerRow = thead.insertRow();

    for (const label of section.headers) {
      const th = doc.createElement("th");
      th.textContent = label;
      headerRow.appendChild(th);
    }

    const tbody = table.createTBody();

    for (const values of section.rows) {
      const row = tbody.insertRow();

      for (const value of values) {
        const cell = row.insertCell();
        cell.textContent = String(value);
      }
    }

    if (section.rows.length === 0) {
      const cell = tbody.insertRow().insertCell();
      cell.colSpan = section.headers.length;
      cell.textContent = "Không có dữ liệu.";
    }

    doc.body.appendChild(table);
  }

  printWindow.focus();
  printWindow.setTimeout(() => printWindow.print(), 300);
}