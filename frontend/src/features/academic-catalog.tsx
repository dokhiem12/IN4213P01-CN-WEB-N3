"use client";

import { useEffect, useMemo, useRef, useState, type FormEvent } from "react";
import { Building2, Plus, RotateCw, Search, X } from "lucide-react";
import { Button } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import {
  ApiError,
  createCatalogClass,
  createCatalogFaculty,
  type AcademicClass,
  type AcademicFaculty,
  type CatalogMismatch,
  type Session,
} from "@/lib/api";
import { useData } from "@/lib/use-data";

const SOURCE_LABELS: Record<string, string> = {
  Student: "Hồ sơ sinh viên",
  ActivityEligible: "Đối tượng đợt lao động",
  ActivityPriority: "Lớp ưu tiên đợt lao động",
};

export function FacultyClassPicker({
  session,
  facultyField,
  classField,
  facultyLabel,
  classLabel,
  defaultFaculty,
  defaultClass,
  required = false,
  disabled = false,
  facultyError,
  classError,
  facultyHint,
  classHint,
}: {
  session: Session;
  facultyField: "faculty" | "eligibleFaculty";
  classField: "className" | "eligibleClassName";
  facultyLabel: string;
  classLabel: string;
  defaultFaculty: string;
  defaultClass: string;
  required?: boolean;
  disabled?: boolean;
  facultyError?: string[];
  classError?: string[];
  facultyHint?: string;
  classHint?: string;
}) {
  const { data: faculties, error: facErr } = useData<AcademicFaculty[]>("admin/catalog/faculties", session);
  const { data: classes, error: clsErr } = useData<AcademicClass[]>("admin/catalog/classes", session);

  const [userFaculty, setUserFaculty] = useState<string | null>(null);
  const [userClass, setUserClass] = useState<string | null>(null);
  const [facultyQuery, setFacultyQuery] = useState("");
  const [classQuery, setClassQuery] = useState("");

  const canonicalDefaultFaculty = useMemo(() => {
    if (!defaultFaculty.trim() || !faculties) return "";
    return (
      faculties.find((f) => f.name.toLowerCase() === defaultFaculty.trim().toLowerCase())?.name ?? ""
    );
  }, [defaultFaculty, faculties]);

  const selectedFaculty = userFaculty ?? canonicalDefaultFaculty;

  const selectedFacultyObj = useMemo(
    () => faculties?.find((f) => f.name === selectedFaculty) ?? null,
    [faculties, selectedFaculty],
  );

  const classesForFaculty = useMemo(() => {
    if (!classes || !selectedFacultyObj) return [];
    return classes.filter((c) => c.facultyId === selectedFacultyObj.id);
  }, [classes, selectedFacultyObj]);

  const canonicalDefaultClass = useMemo(() => {
    if (!defaultClass.trim() || !classesForFaculty.length) return "";
    return (
      classesForFaculty.find((c) => c.name.toLowerCase() === defaultClass.trim().toLowerCase())?.name ?? ""
    );
  }, [classesForFaculty, defaultClass]);

  const selectedClass = userClass ?? canonicalDefaultClass;

  const filteredFaculties = useMemo(() => {
    const list = faculties ?? [];
    const q = facultyQuery.trim().toLowerCase();
    if (!q) return list;
    return list.filter((f) => f.name.toLowerCase().includes(q) || f.name === selectedFaculty);
  }, [faculties, facultyQuery, selectedFaculty]);

  const filteredClasses = useMemo(() => {
    const q = classQuery.trim().toLowerCase();
    if (!q) return classesForFaculty;
    return classesForFaculty.filter((c) => c.name.toLowerCase().includes(q) || c.name === selectedClass);
  }, [classesForFaculty, classQuery, selectedClass]);

  const legacyFacultyMismatch =
    Boolean(faculties) && Boolean(defaultFaculty.trim()) && !canonicalDefaultFaculty && userFaculty === null;
  const legacyClassMismatch =
    Boolean(classes) &&
    Boolean(defaultClass.trim()) &&
    (!canonicalDefaultFaculty || !canonicalDefaultClass) &&
    userClass === null;

  return (
    <>
      {(facErr || clsErr) && (
        <div className="field field-full">
          <p className="error" role="alert">
            Không tải được danh mục Khoa/Lớp: {facErr || clsErr}
          </p>
        </div>
      )}
      {(legacyFacultyMismatch || legacyClassMismatch) && (
        <div className="field field-full">
          <div className="note-box" role="status">
            <strong>Giá trị cũ chưa khớp danh mục:</strong>{" "}
            {defaultFaculty ? `Khoa "${defaultFaculty}"` : ""}
            {defaultFaculty && defaultClass ? " · " : ""}
            {defaultClass ? `Lớp "${defaultClass}"` : ""}. Hệ thống không tự gộp — hãy chọn lại đúng Khoa và Lớp từ danh
            mục bên dưới trước khi lưu.
          </div>
        </div>
      )}
      <div className="field">
        <label htmlFor={facultyField}>{facultyLabel}</label>
        <div className="input-icon" style={{ marginBottom: 6 }}>
          <Search size={15} aria-hidden="true" />
          <input
            type="search"
            aria-label={`Tìm ${facultyLabel.toLowerCase()}`}
            placeholder="Tìm nhanh khoa…"
            value={facultyQuery}
            disabled={disabled || !faculties}
            onChange={(event) => setFacultyQuery(event.target.value)}
          />
        </div>
        <select
          id={facultyField}
          name={facultyField}
          required={required}
          disabled={disabled || !faculties}
          value={selectedFaculty}
          aria-invalid={Boolean(facultyError?.length)}
          aria-describedby={facultyError?.length ? `${facultyField}-error` : undefined}
          onChange={(event) => {
            const nextFaculty = event.target.value;
            setUserFaculty(nextFaculty);
            const nextFacObj = faculties?.find((f) => f.name === nextFaculty);
            const stillValid =
              Boolean(nextFacObj) &&
              Boolean(
                classes?.some((c) => c.facultyId === nextFacObj!.id && c.name === selectedClass),
              );
            if (!stillValid) setUserClass("");
            setClassQuery("");
          }}
        >
          <option value="">
            {!faculties
              ? "Đang tải danh mục khoa…"
              : required
                ? "-- Chọn khoa --"
                : "-- Tất cả các khoa --"}
          </option>
          {filteredFaculties.map((f) => (
            <option key={f.id} value={f.name}>
              {f.name}
            </option>
          ))}
        </select>
        {facultyHint && !facultyError?.length && <small>{facultyHint}</small>}
        {facultyError && facultyError.length > 0 && (
          <span id={`${facultyField}-error`} className="error">
            {facultyError.join(" ")}
          </span>
        )}
      </div>

      <div className="field">
        <label htmlFor={classField}>{classLabel}</label>
        <div className="input-icon" style={{ marginBottom: 6 }}>
          <Search size={15} aria-hidden="true" />
          <input
            type="search"
            aria-label={`Tìm ${classLabel.toLowerCase()}`}
            placeholder={selectedFaculty ? "Tìm nhanh lớp…" : "Chọn khoa trước để tìm lớp"}
            value={classQuery}
            disabled={disabled || !selectedFaculty}
            onChange={(event) => setClassQuery(event.target.value)}
          />
        </div>
        <select
          id={classField}
          name={classField}
          required={required}
          disabled={disabled || !selectedFaculty}
          value={selectedClass}
          aria-invalid={Boolean(classError?.length)}
          aria-describedby={classError?.length ? `${classField}-error` : undefined}
          onChange={(event) => setUserClass(event.target.value)}
        >
          <option value="">
            {!selectedFaculty
              ? "-- Chọn khoa trước --"
              : required
                ? "-- Chọn lớp --"
                : "-- Tất cả lớp thuộc khoa --"}
          </option>
          {filteredClasses.map((c) => (
            <option key={c.id} value={c.name}>
              {c.name}
            </option>
          ))}
        </select>
        {classHint && !classError?.length && <small>{classHint}</small>}
        {classError && classError.length > 0 && (
          <span id={`${classField}-error`} className="error">
            {classError.join(" ")}
          </span>
        )}
      </div>
    </>
  );
}

export function AcademicCatalogModal({ session, onClose }: { session: Session; onClose: () => void }) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const [tab, setTab] = useState<"catalog" | "mismatches">("catalog");
  const [facultyName, setFacultyName] = useState("");
  const [classFacultyId, setClassFacultyId] = useState("");
  const [className, setClassName] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [message, setMessage] = useState("");

  const facultiesRes = useData<AcademicFaculty[]>("admin/catalog/faculties", session);
  const classesRes = useData<AcademicClass[]>("admin/catalog/classes", session);
  const mismatchesRes = useData<CatalogMismatch[]>(
    tab === "mismatches" ? "admin/catalog/mismatches" : null,
    session,
  );

  useEffect(() => {
    const dialog = dialogRef.current;
    if (!dialog) return;
    if (!dialog.open) dialog.showModal();
    return () => {
      if (dialog.open) dialog.close();
    };
  }, []);

  async function addFaculty(event: FormEvent) {
    event.preventDefault();
    if (busy || !facultyName.trim()) return;
    setBusy(true);
    setError("");
    setMessage("");
    try {
      const created = await createCatalogFaculty(facultyName.trim(), session);
      setFacultyName("");
      setMessage(`Đã thêm khoa "${created.name}".`);
      facultiesRes.reload();
    } catch (failure) {
      setError(failure instanceof ApiError ? failure.message : "Không thêm được khoa.");
    } finally {
      setBusy(false);
    }
  }

  async function addClass(event: FormEvent) {
    event.preventDefault();
    if (busy || !classFacultyId || !className.trim()) return;
    setBusy(true);
    setError("");
    setMessage("");
    try {
      const created = await createCatalogClass(classFacultyId, className.trim(), session);
      setClassName("");
      setMessage(`Đã thêm lớp "${created.name}" vào khoa "${created.facultyName}".`);
      classesRes.reload();
    } catch (failure) {
      setError(failure instanceof ApiError ? failure.message : "Không thêm được lớp.");
    } finally {
      setBusy(false);
    }
  }

  const groupedClasses = useMemo(() => {
    const map = new Map<string, AcademicClass[]>();
    for (const item of classesRes.data ?? []) {
      const list = map.get(item.facultyId) ?? [];
      list.push(item);
      map.set(item.facultyId, list);
    }
    return map;
  }, [classesRes.data]);

  return (
    <dialog
      ref={dialogRef}
      className="qr-dialog"
      style={{ width: "min(720px, calc(100% - 28px))" }}
      aria-labelledby="catalog-modal-title"
      onCancel={(event) => {
        event.preventDefault();
        onClose();
      }}
    >
      <div className="qr-dialog-head">
        <div>
          <h2 id="catalog-modal-title">
            <Building2 size={20} aria-hidden="true" />
            Danh mục Khoa &amp; Lớp
          </h2>
          <p className="qr-dialog-sub">
            Quản lý danh mục chuẩn và đối chiếu các tên Khoa/Lớp cũ chưa khớp (không tự gộp dữ liệu).
          </p>
        </div>
        <Button type="button" variant="outline" className="sm" onClick={onClose} aria-label="Đóng">
          <X size={16} aria-hidden="true" />
        </Button>
      </div>

      <div className="badge-group" role="tablist" aria-label="Chế độ xem danh mục" style={{ marginTop: 14 }}>
        <Button
          type="button"
          role="tab"
          aria-selected={tab === "catalog"}
          variant={tab === "catalog" ? "default" : "outline"}
          className="sm"
          onClick={() => {
            setTab("catalog");
            setError("");
          }}
        >
          Danh mục Khoa / Lớp
        </Button>
        <Button
          type="button"
          role="tab"
          aria-selected={tab === "mismatches"}
          variant={tab === "mismatches" ? "default" : "outline"}
          className="sm"
          onClick={() => {
            setTab("mismatches");
            setError("");
          }}
        >
          Đối chiếu dữ liệu cũ
        </Button>
      </div>

      {error && (
        <p className="error" role="alert" style={{ marginTop: 12 }}>
          {error}
        </p>
      )}
      {message && (
        <p className="success" role="status" style={{ marginTop: 12 }}>
          {message}
        </p>
      )}

      {tab === "catalog" && (
        <div style={{ marginTop: 14, display: "grid", gap: 16 }}>
          <form onSubmit={addFaculty} className="row" style={{ gap: 8, alignItems: "flex-end", flexWrap: "wrap" }}>
            <div className="field" style={{ flex: "1 1 240px", margin: 0 }}>
              <label htmlFor="new-catalog-faculty">Thêm khoa mới</label>
              <input
                id="new-catalog-faculty"
                placeholder="vd. Công nghệ thông tin"
                maxLength={120}
                value={facultyName}
                disabled={busy}
                onChange={(event) => setFacultyName(event.target.value)}
                required
              />
            </div>
            <Button type="submit" className="sm" disabled={busy || !facultyName.trim()}>
              <Plus size={15} aria-hidden="true" /> Thêm khoa
            </Button>
          </form>

          <form onSubmit={addClass} className="row" style={{ gap: 8, alignItems: "flex-end", flexWrap: "wrap" }}>
            <div className="field" style={{ flex: "1 1 200px", margin: 0 }}>
              <label htmlFor="new-catalog-class-faculty">Thuộc khoa</label>
              <select
                id="new-catalog-class-faculty"
                value={classFacultyId}
                disabled={busy || !facultiesRes.data?.length}
                onChange={(event) => setClassFacultyId(event.target.value)}
                required
              >
                <option value="">-- Chọn khoa --</option>
                {(facultiesRes.data ?? []).map((f) => (
                  <option key={f.id} value={f.id}>
                    {f.name}
                  </option>
                ))}
              </select>
            </div>
            <div className="field" style={{ flex: "1 1 180px", margin: 0 }}>
              <label htmlFor="new-catalog-class">Tên lớp mới</label>
              <input
                id="new-catalog-class"
                placeholder="vd. DHCNTT23A"
                maxLength={100}
                value={className}
                disabled={busy}
                onChange={(event) => setClassName(event.target.value)}
                required
              />
            </div>
            <Button type="submit" className="sm" disabled={busy || !classFacultyId || !className.trim()}>
              <Plus size={15} aria-hidden="true" /> Thêm lớp
            </Button>
          </form>

          {facultiesRes.error && <p className="error">{facultiesRes.error}</p>}
          {!facultiesRes.data && !facultiesRes.error && <p role="status">Đang tải danh mục…</p>}
          {facultiesRes.data && facultiesRes.data.length === 0 && (
            <EmptyState icon={Building2}>Chưa có khoa nào trong danh mục.</EmptyState>
          )}
          {facultiesRes.data && facultiesRes.data.length > 0 && (
            <div className="card scroll record-list" style={{ maxHeight: 280 }}>
              <table aria-label="Danh mục khoa và lớp">
                <thead>
                  <tr>
                    <th>Khoa</th>
                    <th>Các lớp thuộc khoa</th>
                  </tr>
                </thead>
                <tbody>
                  {facultiesRes.data.map((f) => {
                    const clsList = groupedClasses.get(f.id) ?? [];
                    return (
                      <tr key={f.id}>
                        <td><strong>{f.name}</strong></td>
                        <td>
                          {clsList.length > 0 ? (
                            clsList.map((c) => c.name).join(", ")
                          ) : (
                            <span className="muted-cell">Chưa có lớp</span>
                          )}
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          )}
        </div>
      )}

      {tab === "mismatches" && (
        <div style={{ marginTop: 14 }}>
          <div className="row between" style={{ marginBottom: 10 }}>
            <small className="cell-sub">
              Chỉ liệt kê đối chiếu; dữ liệu cũ vẫn giữ nguyên, không tự gộp các tên gần giống.
            </small>
            <Button type="button" variant="outline" className="sm" onClick={mismatchesRes.reload}>
              <RotateCw size={14} aria-hidden="true" /> Tải lại
            </Button>
          </div>
          {mismatchesRes.error && <p className="error" role="alert">{mismatchesRes.error}</p>}
          {!mismatchesRes.data && !mismatchesRes.error && <p role="status">Đang kiểm tra dữ liệu cũ…</p>}
          {mismatchesRes.data && mismatchesRes.data.length === 0 && (
            <EmptyState icon={Building2}>Toàn bộ hồ sơ và đợt lao động đều khớp danh mục.</EmptyState>
          )}
          {mismatchesRes.data && mismatchesRes.data.length > 0 && (
            <div className="card scroll record-list" style={{ maxHeight: 320 }}>
              <table aria-label="Danh sách khoa và lớp cũ chưa khớp danh mục">
                <thead>
                  <tr>
                    <th>Nguồn</th>
                    <th>Khoa</th>
                    <th>Lớp</th>
                    <th>Số bản ghi</th>
                    <th>Lý do</th>
                  </tr>
                </thead>
                <tbody>
                  {mismatchesRes.data.map((item, idx) => (
                    <tr key={`${item.sourceType}-${item.faculty}-${item.className}-${idx}`}>
                      <td>{SOURCE_LABELS[item.sourceType] ?? item.sourceType}</td>
                      <td>{item.faculty ?? "—"}</td>
                      <td>{item.className ?? "—"}</td>
                      <td>{item.affectedCount}</td>
                      <td>{item.reason}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>
      )}

      <div className="qr-dialog-actions">
        <Button type="button" className="sm" onClick={onClose}>
          Đóng
        </Button>
      </div>
    </dialog>
  );
}
