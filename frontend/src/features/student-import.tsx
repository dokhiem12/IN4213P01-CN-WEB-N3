"use client";

import { ChangeEvent, useEffect, useRef, useState } from "react";
import {
  AlertTriangle,
  CheckCircle2,
  Download,
  FileSpreadsheet,
  ShieldAlert,
  Upload,
  X,
} from "lucide-react";
import { Button } from "../components/ui/button";
import {
  ApiError,
  Session,
  StudentImportConfirm,
  StudentImportCredential,
  StudentImportPreview,
  confirmStudentImport,
  downloadStudentImportTemplate,
  previewStudentImport,
} from "../lib/api";

const MAX_FILE_BYTES = 5 * 1024 * 1024;
const PREVIEW_DISPLAY_LIMIT = 50;

function escapeCsvCell(value: string): string {
  const safe = /^[=+\-@\t\r]/.test(value) ? `'${value}` : value;
  if (/[",\r\n]/.test(safe)) {
    return `"${safe.replace(/"/g, '""')}"`;
  }
  return safe;
}

function buildCredentialsCsv(credentials: StudentImportCredential[]): string {
  const header = ["MaSinhVien", "HoTen", "TenDangNhap", "MatKhauBanDau", "Khoa", "Lop"];
  const lines = [
    header.map(escapeCsvCell).join(","),
    ...credentials.map((c) =>
      [c.studentCode, c.fullName, c.username, c.initialPassword, c.faculty, c.className]
        .map(escapeCsvCell)
        .join(","),
    ),
  ];
  return "\uFEFF" + lines.join("\r\n");
}

function triggerDownload(blob: Blob, fileName: string) {
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = fileName;
  document.body.appendChild(link);
  link.click();
  link.remove();
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
}

export function StudentImportModal({
  session,
  onClose,
  onImported,
}: {
  session: Session;
  onClose: () => void;
  onImported: () => void;
}) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const fileInputRef = useRef<HTMLInputElement>(null);
  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const [preview, setPreview] = useState<StudentImportPreview | null>(null);
  const [confirmResult, setConfirmResult] = useState<StudentImportConfirm | null>(null);
  const [busy, setBusy] = useState<"template" | "preview" | "confirm" | null>(null);
  const [error, setError] = useState("");
  const [csvDownloaded, setCsvDownloaded] = useState(false);

  useEffect(() => {
    const dialog = dialogRef.current;
    if (!dialog) return;
    if (!dialog.open) dialog.showModal();
    return () => {
      if (dialog.open) dialog.close();
    };
  }, []);

  async function handleDownloadTemplate() {
    if (busy) return;
    setBusy("template");
    setError("");
    try {
      const blob = await downloadStudentImportTemplate(session);
      triggerDownload(blob, "mau-nhap-sinh-vien.xlsx");
    } catch (failure) {
      setError(
        failure instanceof ApiError ? failure.message : "Không tải được tệp mẫu Excel.",
      );
    } finally {
      setBusy(null);
    }
  }

  async function runPreview(file: File) {
    setBusy("preview");
    setError("");
    setPreview(null);
    setConfirmResult(null);
    setCsvDownloaded(false);
    try {
      const result = await previewStudentImport(file, session);
      setPreview(result);
    } catch (failure) {
      setError(
        failure instanceof ApiError
          ? failure.message
          : "Không kiểm tra được tệp Excel. Vui lòng thử lại.",
      );
    } finally {
      setBusy(null);
    }
  }

  function handleFileChange(event: ChangeEvent<HTMLInputElement>) {
    const file = event.target.files?.[0] ?? null;
    setError("");
    setPreview(null);
    setConfirmResult(null);
    setCsvDownloaded(false);
    if (!file) {
      setSelectedFile(null);
      return;
    }
    if (!file.name.toLowerCase().endsWith(".xlsx")) {
      setSelectedFile(null);
      setError("Chỉ chấp nhận tệp Excel định dạng .xlsx.");
      return;
    }
    if (file.size === 0) {
      setSelectedFile(null);
      setError("Tệp Excel rỗng.");
      return;
    }
    if (file.size > MAX_FILE_BYTES) {
      setSelectedFile(null);
      setError("Tệp Excel vượt quá giới hạn 5 MB.");
      return;
    }
    setSelectedFile(file);
    void runPreview(file);
  }

  async function handleConfirm() {
    if (!selectedFile || !preview?.canConfirm || busy) return;
    setBusy("confirm");
    setError("");
    try {
      const result = await confirmStudentImport(selectedFile, session);
      setConfirmResult(result);
      onImported();
    } catch (failure) {
      setError(
        failure instanceof ApiError
          ? failure.message
          : "Nhập danh sách sinh viên thất bại. Không có bản ghi nào được thêm.",
      );
      if (selectedFile) {
        // Re-run preview so the admin sees the exact newly conflicting rows.
        try {
          const refreshed = await previewStudentImport(selectedFile, session);
          setPreview(refreshed);
        } catch {
          // Keep original error message.
        }
      }
    } finally {
      setBusy(null);
    }
  }

  function handleDownloadCsv() {
    if (!confirmResult) return;
    const csv = buildCredentialsCsv(confirmResult.credentials);
    const blob = new Blob([csv], { type: "text/csv;charset=utf-8;" });
    const stamp = new Date().toISOString().slice(0, 10);
    triggerDownload(blob, `ban-giao-tai-khoan-sinh-vien-${stamp}.csv`);
    setCsvDownloaded(true);
  }

  function handleReset() {
    setSelectedFile(null);
    setPreview(null);
    setConfirmResult(null);
    setError("");
    setCsvDownloaded(false);
    if (fileInputRef.current) fileInputRef.current.value = "";
  }

  const displayedPreviewRows = preview ? preview.rows.slice(0, PREVIEW_DISPLAY_LIMIT) : [];

  return (
    <dialog
      ref={dialogRef}
      className="qr-dialog"
      style={{ width: "min(860px, calc(100% - 28px))", maxHeight: "90vh", overflowY: "auto" }}
      aria-labelledby="student-import-modal-title"
      onCancel={(event) => {
        // The file input also fires a bubbling cancel event when its picker is dismissed; only Esc should close this.
        if (event.target !== event.currentTarget) return;
        event.preventDefault();
        onClose();
      }}
    >
      <div className="qr-dialog-head">
        <div>
          <h2 id="student-import-modal-title">
            <FileSpreadsheet size={20} aria-hidden="true" />
            Nhập sinh viên từ Excel (.xlsx)
          </h2>
          <p className="qr-dialog-sub">
            Kiểm tra toàn bộ tệp trước khi ghi dữ liệu. Nếu có bất kỳ dòng lỗi nào, hệ thống không nhập từng phần.
          </p>
        </div>
        <Button type="button" variant="outline" className="sm" onClick={onClose} aria-label="Đóng">
          <X size={16} aria-hidden="true" />
        </Button>
      </div>

      {!confirmResult && (
        <section style={{ marginTop: 14 }}>
          <div className="note-box" style={{ marginBottom: 14 }}>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", gap: 12, flexWrap: "wrap" }}>
              <div>
                <strong>Bước 1: Tải tệp mẫu và chuẩn bị dữ liệu</strong>
                <div style={{ marginTop: 4, fontSize: "0.9rem" }}>
                  Cột bắt buộc: <code>MaSinhVien</code>, <code>HoTen</code>, <code>Khoa</code>, <code>Lop</code>.
                  Cột tùy chọn: <code>NganhHoc</code>, <code>KhoaHoc</code>, <code>GioiTinh</code> (Nam/Nữ),{" "}
                  <code>EmailTruong</code>, <code>SoDienThoai</code>.
                </div>
                <div style={{ marginTop: 4, fontSize: "0.86rem", color: "var(--muted)" }}>
                  Tối đa 500 dòng và 5 MB mỗi tệp. Cặp Khoa/Lớp phải thuộc danh mục chuẩn;{" "}
                  <strong>Email trường nhập từ Excel ở trạng thái chưa xác minh</strong>.
                </div>
              </div>
              <Button
                type="button"
                variant="outline"
                disabled={busy !== null}
                onClick={handleDownloadTemplate}
              >
                <Download size={15} aria-hidden="true" />
                {busy === "template" ? "Đang tải mẫu…" : "Tải tệp mẫu (.xlsx)"}
              </Button>
            </div>
          </div>

          <div className="field" style={{ marginBottom: 14 }}>
            <label htmlFor="student-import-file">
              <strong>Bước 2: Chọn tệp Excel (.xlsx) để kiểm tra</strong>
            </label>
            <div style={{ display: "flex", gap: 10, alignItems: "center", flexWrap: "wrap" }}>
              <input
                ref={fileInputRef}
                id="student-import-file"
                type="file"
                accept=".xlsx,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
                disabled={busy !== null}
                onChange={handleFileChange}
              />
              {selectedFile && (
                <Button
                  type="button"
                  variant="outline"
                  className="sm"
                  disabled={busy !== null}
                  onClick={() => runPreview(selectedFile)}
                >
                  <Upload size={14} aria-hidden="true" />
                  {busy === "preview" ? "Đang kiểm tra…" : "Kiểm tra lại"}
                </Button>
              )}
            </div>
          </div>

          {error && (
            <div className="error-box" role="alert" style={{ marginBottom: 14 }}>
              <AlertTriangle size={16} aria-hidden="true" /> {error}
            </div>
          )}

          {busy === "preview" && <p className="muted">Đang đọc và kiểm tra tệp Excel…</p>}

          {preview && (
            <div style={{ display: "grid", gap: 14 }}>
              <div className="badge-group" aria-label="Tóm tắt kiểm tra tệp">
                <span className="badge">Tổng số dòng: {preview.totalRows}</span>
                <span className="badge status-open">Hợp lệ: {preview.validRows}</span>
                <span className={preview.errorRows > 0 ? "badge status-cancelled" : "badge"}>
                  Dòng lỗi: {preview.errorRows}
                </span>
              </div>

              {preview.errors.length > 0 && (
                <div>
                  <h3 style={{ marginBottom: 8, fontSize: "1rem", color: "var(--danger, #b91c1c)" }}>
                    Danh sách lỗi cần sửa ({preview.errors.length})
                  </h3>
                  <div className="card scroll" style={{ maxHeight: 240, overflowY: "auto" }}>
                    <table aria-label="Danh sách lỗi nhập Excel">
                      <thead>
                        <tr>
                          <th>Dòng</th>
                          <th>Trường</th>
                          <th>Nguyên nhân</th>
                        </tr>
                      </thead>
                      <tbody>
                        {preview.errors.map((err, idx) => (
                          <tr key={`${err.rowNumber}-${err.field}-${idx}`}>
                            <td>{err.rowNumber}</td>
                            <td>
                              <code>{err.field}</code>
                            </td>
                            <td>{err.reason}</td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                </div>
              )}

              {displayedPreviewRows.length > 0 && (
                <div>
                  <h3 style={{ marginBottom: 8, fontSize: "1rem" }}>
                    Xem trước dữ liệu ({displayedPreviewRows.length}/{preview.totalRows} dòng)
                  </h3>
                  <div className="card scroll" style={{ maxHeight: 240, overflowY: "auto" }}>
                    <table aria-label="Xem trước danh sách sinh viên">
                      <thead>
                        <tr>
                          <th>Dòng</th>
                          <th>Mã SV</th>
                          <th>Họ tên</th>
                          <th>Khoa / Lớp</th>
                          <th>Trạng thái</th>
                        </tr>
                      </thead>
                      <tbody>
                        {displayedPreviewRows.map((row) => (
                          <tr key={row.rowNumber}>
                            <td>{row.rowNumber}</td>
                            <td>
                              <span className="code-chip">{row.studentCode || "—"}</span>
                            </td>
                            <td>{row.fullName || "—"}</td>
                            <td>
                              {row.faculty || "—"} / {row.className || "—"}
                            </td>
                            <td>
                              <span className={row.isValid ? "badge status-open" : "badge status-cancelled"}>
                                {row.isValid ? "Hợp lệ" : "Có lỗi"}
                              </span>
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                </div>
              )}

              <div className="row" style={{ justifyContent: "flex-end", gap: 8 }}>
                <Button type="button" variant="outline" onClick={onClose} disabled={busy === "confirm"}>
                  Đóng
                </Button>
                <Button
                  type="button"
                  disabled={!preview.canConfirm || busy !== null}
                  onClick={handleConfirm}
                >
                  {busy === "confirm"
                    ? "Đang nhập dữ liệu…"
                    : `Xác nhận nhập ${preview.validRows} sinh viên`}
                </Button>
              </div>
            </div>
          )}
        </section>
      )}

      {confirmResult && (
        <section style={{ marginTop: 14, display: "grid", gap: 14 }}>
          <div className="note-box" role="status" style={{ borderColor: "var(--success, #15803d)" }}>
            <div style={{ display: "flex", alignItems: "center", gap: 8, fontWeight: 600 }}>
              <CheckCircle2 size={18} aria-hidden="true" />
              Đã nhập thành công {confirmResult.createdCount} sinh viên.
            </div>
            <div style={{ display: "flex", alignItems: "flex-start", gap: 8, marginTop: 8, fontSize: "0.9rem" }}>
              <ShieldAlert size={16} aria-hidden="true" style={{ flexShrink: 0, marginTop: 2 }} />
              <span>
                <strong>Lưu ý bảo mật:</strong> Mật khẩu ban đầu ngẫu nhiên của từng sinh viên chỉ hiển thị{" "}
                <strong>một lần duy nhất</strong> tại đây và không lưu dạng rõ trong hệ thống. Vui lòng tải tệp CSV
                để bàn giao an toàn trước khi đóng cửa sổ này.
              </span>
            </div>
          </div>

          <div className="row" style={{ justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 8 }}>
            <Button type="button" onClick={handleDownloadCsv}>
              <Download size={15} aria-hidden="true" />
              Tải danh sách bàn giao (.csv)
            </Button>
            {csvDownloaded && (
              <span className="muted" style={{ fontSize: "0.88rem" }}>
                Đã tải tệp bàn giao (.csv).
              </span>
            )}
          </div>

          <div className="card scroll" style={{ maxHeight: 320, overflowY: "auto" }}>
            <table aria-label="Danh sách tài khoản bàn giao một lần">
              <thead>
                <tr>
                  <th>Mã SV</th>
                  <th>Họ tên</th>
                  <th>Tên đăng nhập</th>
                  <th>Mật khẩu ban đầu</th>
                  <th>Khoa / Lớp</th>
                </tr>
              </thead>
              <tbody>
                {confirmResult.credentials.map((cred) => (
                  <tr key={cred.studentCode}>
                    <td>
                      <span className="code-chip">{cred.studentCode}</span>
                    </td>
                    <td>{cred.fullName}</td>
                    <td>
                      <code>{cred.username}</code>
                    </td>
                    <td>
                      <code>{cred.initialPassword}</code>
                    </td>
                    <td>
                      {cred.faculty} / {cred.className}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <div className="row" style={{ justifyContent: "flex-end", gap: 8 }}>
            <Button type="button" variant="outline" onClick={handleReset}>
              Nhập tệp khác
            </Button>
            <Button type="button" onClick={onClose}>
              Hoàn tất
            </Button>
          </div>
        </section>
      )}
    </dialog>
  );
}
