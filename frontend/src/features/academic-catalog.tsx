"use client";

import { useEffect, useMemo, useRef, useState, type FormEvent } from "react";
import { Building2, Plus, PowerOff, RotateCcw, RotateCw, Search, Trash2, X } from "lucide-react";
import { Button } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import {
  ApiError,
  createCatalogClass,
  createCatalogFaculty,
  deleteCatalogClass,
  deleteCatalogFaculty,
  setCatalogClassStatus,
  setCatalogFacultyStatus,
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
  const { data: allFaculties, error: facErr } = useData<AcademicFaculty[]>(
    "admin/catalog/faculties?includeInactive=true",
    session,
  );
  const { data: allClasses, error: clsErr } = useData<AcademicClass[]>(
    "admin/catalog/classes?includeInactive=true",
    session,
  );

  const [userFaculty, setUserFaculty] = useState<string | null>(null);
  const [userClass, setUserClass] = useState<string | null>(null);
  const [facultyQuery, setFacultyQuery] = useState("");
  const [classQuery, setClassQuery] = useState("");

  const matchedDefaultFaculty = useMemo(() => {
    if (!defaultFaculty.trim() || !allFaculties) return null;
    return (
      allFaculties.find((f) => f.name.toLowerCase() === defaultFaculty.trim().toLowerCase()) ?? null
    );
  }, [defaultFaculty, allFaculties]);

  const canonicalDefaultFaculty = matchedDefaultFaculty?.name ?? "";
  const selectedFaculty = userFaculty ?? canonicalDefaultFaculty;

  const selectedFacultyObj = useMemo(
    () => allFaculties?.find((f) => f.name === selectedFaculty) ?? null,
    [allFaculties, selectedFaculty],
  );

  const matchedDefaultClass = useMemo(() => {
    if (!defaultClass.trim() || !allClasses || !matchedDefaultFaculty) return null;
    return (
      allClasses.find(
        (c) =>
          c.facultyId === matchedDefaultFaculty.id &&
          c.name.toLowerCase() === defaultClass.trim().toLowerCase(),
      ) ?? null
    );
  }, [allClasses, defaultClass, matchedDefaultFaculty]);

  const selectableFaculties = useMemo(() => {
    const list = allFaculties ?? [];
    return list.filter(
      (f) => f.isActive !== false || (matchedDefaultFaculty !== null && f.id === matchedDefaultFaculty.id),
    );
  }, [allFaculties, matchedDefaultFaculty]);

  const classesForFaculty = useMemo(() => {
    if (!allClasses || !selectedFacultyObj) return [];
    const facultyActive = selectedFacultyObj.isActive !== false;
    return allClasses.filter((c) => {
      if (c.facultyId !== selectedFacultyObj.id) return false;
      const effectiveActive = c.isActive !== false && c.facultyIsActive !== false && facultyActive;
      if (effectiveActive) return true;
      return matchedDefaultClass !== null && c.id === matchedDefaultClass.id;
    });
  }, [allClasses, selectedFacultyObj, matchedDefaultClass]);

  const canonicalDefaultClass = useMemo(() => {
    if (!matchedDefaultClass || !selectedFacultyObj) return "";
    if (matchedDefaultClass.facultyId !== selectedFacultyObj.id) return "";
    return matchedDefaultClass.name;
  }, [matchedDefaultClass, selectedFacultyObj]);

  const selectedClass = userClass ?? canonicalDefaultClass;

  const filteredFaculties = useMemo(() => {
    const q = facultyQuery.trim().toLowerCase();
    if (!q) return selectableFaculties;
    return selectableFaculties.filter(
      (f) => f.name.toLowerCase().includes(q) || f.name === selectedFaculty,
    );
  }, [selectableFaculties, facultyQuery, selectedFaculty]);

  const filteredClasses = useMemo(() => {
    const q = classQuery.trim().toLowerCase();
    if (!q) return classesForFaculty;
    return classesForFaculty.filter(
      (c) => c.name.toLowerCase().includes(q) || c.name === selectedClass,
    );
  }, [classesForFaculty, classQuery, selectedClass]);

  const legacyFacultyMismatch =
    Boolean(allFaculties) && Boolean(defaultFaculty.trim()) && !matchedDefaultFaculty && userFaculty === null;
  const legacyClassMismatch =
    Boolean(allClasses) &&
    Boolean(defaultClass.trim()) &&
    (!matchedDefaultFaculty || !matchedDefaultClass) &&
    userClass === null;

  const keepingInactivePair =
    !legacyFacultyMismatch &&
    !legacyClassMismatch &&
    ((matchedDefaultFaculty !== null &&
      matchedDefaultFaculty.isActive === false &&
      selectedFaculty === matchedDefaultFaculty.name) ||
      (matchedDefaultClass !== null &&
        matchedDefaultClass.isActive === false &&
        selectedClass === matchedDefaultClass.name));

  return (
    <>
      {(facErr || clsErr) && (
        <div className="field field-full">
          <p className="error" role="alert">
            {`Không tải được danh mục Khoa/Lớp: ${facErr || clsErr}`}
          </p>
        </div>
      )}
      {(legacyFacultyMismatch || legacyClassMismatch) && (
        <div className="field field-full">
          <div className="note-box" role="status">
            <strong>Giá trị cũ chưa khớp danh mục:</strong>{" "}
            {`${defaultFaculty ? `Khoa "${defaultFaculty}"` : ""}${defaultFaculty && defaultClass ? " · " : ""}${defaultClass ? `Lớp "${defaultClass}"` : ""}. Hệ thống không tự gộp — hãy chọn lại đúng Khoa và Lớp từ danh mục bên dưới trước khi lưu.`}
          </div>
        </div>
      )}
      {keepingInactivePair && (
        <div className="field field-full">
          <div className="note-box" role="status">
            <strong>Đang giữ Khoa/Lớp đã ngừng sử dụng:</strong>{" "}
            Bạn vẫn có thể giữ nguyên khi cập nhật các thông tin khác, hoặc chuyển sang Khoa/Lớp đang hoạt động.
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
            disabled={disabled || !allFaculties}
            onChange={(event) => setFacultyQuery(event.target.value)}
          />
        </div>
        <select
          id={facultyField}
          name={facultyField}
          required={required}
          disabled={disabled || !allFaculties}
          value={selectedFaculty}
          aria-invalid={Boolean(facultyError?.length)}
          aria-describedby={facultyError?.length ? `${facultyField}-error` : undefined}
          onChange={(event) => {
            const nextFaculty = event.target.value;
            setUserFaculty(nextFaculty);
            const nextFacObj = allFaculties?.find((f) => f.name === nextFaculty);
            const nextFacultyActive = nextFacObj?.isActive !== false;
            const stillValid =
              Boolean(nextFacObj) &&
              Boolean(
                allClasses?.some(
                  (c) =>
                    c.facultyId === nextFacObj!.id &&
                    c.name === selectedClass &&
                    ((c.isActive !== false && nextFacultyActive) ||
                      (matchedDefaultClass !== null && c.id === matchedDefaultClass.id)),
                ),
              );
            if (!stillValid) setUserClass("");
            setClassQuery("");
          }}
        >
          <option value="">
            {!allFaculties
              ? "Đang tải danh mục khoa…"
              : required
                ? "-- Chọn khoa --"
                : "-- Tất cả các khoa --"}
          </option>
          {filteredFaculties.map((f) => (
            <option key={f.id} value={f.name}>
              {f.isActive === false ? `${f.name} (Đã ngừng sử dụng — giữ nguyên)` : f.name}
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
          {filteredClasses.map((c) => {
            const isArchived = c.isActive === false || c.facultyIsActive === false || selectedFacultyObj?.isActive === false;
            return (
              <option key={c.id} value={c.name}>
                {isArchived ? `${c.name} (Đã ngừng sử dụng — giữ nguyên)` : c.name}
              </option>
            );
          })}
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
  const [includeInactive, setIncludeInactive] = useState(false);
  const [selectedFacultyId, setSelectedFacultyId] = useState<string | null>(null);
  const [facultySearch, setFacultySearch] = useState("");
  const [classSearch, setClassSearch] = useState("");
  const [facultyName, setFacultyName] = useState("");
  const [className, setClassName] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [message, setMessage] = useState("");

  const facultiesPath = includeInactive
    ? "admin/catalog/faculties?includeInactive=true"
    : "admin/catalog/faculties";
  const classesPath = includeInactive
    ? "admin/catalog/classes?includeInactive=true"
    : "admin/catalog/classes";

  const facultiesRes = useData<AcademicFaculty[]>(facultiesPath, session);
  const classesRes = useData<AcademicClass[]>(classesPath, session);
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

  function reloadCatalog() {
    facultiesRes.reload();
    classesRes.reload();
  }

  const faculties = useMemo(() => facultiesRes.data ?? [], [facultiesRes.data]);

  const groupedClasses = useMemo(() => {
    const map = new Map<string, AcademicClass[]>();
    for (const item of classesRes.data ?? []) {
      const list = map.get(item.facultyId) ?? [];
      list.push(item);
      map.set(item.facultyId, list);
    }
    return map;
  }, [classesRes.data]);

  const selectedFaculty = useMemo(() => {
    if (faculties.length === 0) return null;
    if (selectedFacultyId) {
      const match = faculties.find((f) => f.id === selectedFacultyId);
      if (match) return match;
    }
    return faculties[0];
  }, [faculties, selectedFacultyId]);

  const filteredFaculties = useMemo(() => {
    const q = facultySearch.trim().toLowerCase();
    if (!q) return faculties;
    return faculties.filter((f) => f.name.toLowerCase().includes(q));
  }, [faculties, facultySearch]);

  const classesForSelected = useMemo(
    () => (selectedFaculty ? groupedClasses.get(selectedFaculty.id) ?? [] : []),
    [groupedClasses, selectedFaculty],
  );

  const filteredClasses = useMemo(() => {
    const q = classSearch.trim().toLowerCase();
    if (!q) return classesForSelected;
    return classesForSelected.filter((c) => c.name.toLowerCase().includes(q));
  }, [classesForSelected, classSearch]);

  function selectFaculty(id: string) {
    if (selectedFaculty?.id === id) return;
    setSelectedFacultyId(id);
    setClassSearch("");
    setError("");
  }

  async function addFaculty(event: FormEvent) {
    event.preventDefault();
    if (busy || !facultyName.trim()) return;
    setBusy(true);
    setError("");
    setMessage("");
    try {
      const created = await createCatalogFaculty(facultyName.trim(), session);
      setFacultyName("");
      setSelectedFacultyId(created.id);
      setClassSearch("");
      setFacultySearch("");
      setMessage(`Đã thêm khoa "${created.name}".`);
      reloadCatalog();
    } catch (failure) {
      setError(failure instanceof ApiError ? failure.message : "Không thêm được khoa.");
    } finally {
      setBusy(false);
    }
  }

  async function addClass(event: FormEvent) {
    event.preventDefault();
    if (busy || !selectedFaculty || selectedFaculty.isActive === false || !className.trim()) return;
    setBusy(true);
    setError("");
    setMessage("");
    try {
      const created = await createCatalogClass(selectedFaculty.id, className.trim(), session);
      setClassName("");
      setMessage(`Đã thêm lớp "${created.name}" vào khoa "${created.facultyName}".`);
      reloadCatalog();
    } catch (failure) {
      setError(failure instanceof ApiError ? failure.message : "Không thêm được lớp.");
    } finally {
      setBusy(false);
    }
  }

  async function toggleFacultyStatus(faculty: AcademicFaculty) {
    if (busy) return;
    const nextActive = !faculty.isActive;
    if (
      !nextActive &&
      !window.confirm(
        `Ngừng sử dụng khoa "${faculty.name}"? Khoa và các lớp trực thuộc sẽ ẩn khỏi lựa chọn tạo mới, nhưng toàn bộ dữ liệu lịch sử vẫn được giữ nguyên.`,
      )
    ) {
      return;
    }
    setBusy(true);
    setError("");
    setMessage("");
    try {
      const updated = await setCatalogFacultyStatus(faculty.id, nextActive, session);
      if (!nextActive && !includeInactive && selectedFaculty?.id === faculty.id) {
        setSelectedFacultyId(null);
        setClassSearch("");
      }
      setMessage(
        updated.isActive
          ? `Đã kích hoạt lại khoa "${updated.name}".`
          : `Đã ngừng sử dụng khoa "${updated.name}".`,
      );
      reloadCatalog();
    } catch (failure) {
      setError(failure instanceof ApiError ? failure.message : "Không cập nhật được trạng thái khoa.");
    } finally {
      setBusy(false);
    }
  }

  async function removeFaculty(faculty: AcademicFaculty) {
    if (busy) return;
    if (
      !window.confirm(
        `Xóa vĩnh viễn khoa "${faculty.name}"? Thao tác này không thể hoàn tác.`,
      )
    ) {
      return;
    }
    setBusy(true);
    setError("");
    setMessage("");
    try {
      await deleteCatalogFaculty(faculty.id, session);
      if (selectedFaculty?.id === faculty.id) {
        setSelectedFacultyId(null);
        setClassSearch("");
      }
      setMessage(`Đã xóa khoa "${faculty.name}".`);
      reloadCatalog();
    } catch (failure) {
      setError(failure instanceof ApiError ? failure.message : "Không xóa được khoa.");
    } finally {
      setBusy(false);
    }
  }

  async function toggleClassStatus(item: AcademicClass) {
    if (busy) return;
    const nextActive = !item.isActive;
    if (
      !nextActive &&
      !window.confirm(
        `Ngừng sử dụng lớp "${item.name}" (${item.facultyName})? Lớp sẽ ẩn khỏi lựa chọn tạo mới nhưng dữ liệu lịch sử vẫn được bảo toàn.`,
      )
    ) {
      return;
    }
    setBusy(true);
    setError("");
    setMessage("");
    try {
      const updated = await setCatalogClassStatus(item.id, nextActive, session);
      setMessage(
        updated.isActive
          ? `Đã kích hoạt lại lớp "${updated.name}" (${updated.facultyName}).`
          : `Đã ngừng sử dụng lớp "${updated.name}" (${updated.facultyName}).`,
      );
      reloadCatalog();
    } catch (failure) {
      setError(failure instanceof ApiError ? failure.message : "Không cập nhật được trạng thái lớp.");
    } finally {
      setBusy(false);
    }
  }

  async function removeClass(item: AcademicClass) {
    if (busy) return;
    if (
      !window.confirm(
        `Xóa vĩnh viễn lớp "${item.name}" thuộc khoa "${item.facultyName}"? Thao tác này không thể hoàn tác.`,
      )
    ) {
      return;
    }
    setBusy(true);
    setError("");
    setMessage("");
    try {
      await deleteCatalogClass(item.id, session);
      setMessage(`Đã xóa lớp "${item.name}" (${item.facultyName}).`);
      reloadCatalog();
    } catch (failure) {
      setError(failure instanceof ApiError ? failure.message : "Không xóa được lớp.");
    } finally {
      setBusy(false);
    }
  }

  const selectedFacultyActive = selectedFaculty ? selectedFaculty.isActive !== false : false;
  const selectedClassCount = selectedFaculty
    ? (selectedFaculty.classCount ?? classesForSelected.length)
    : 0;

  return (
    <dialog
      ref={dialogRef}
      className="qr-dialog catalog-dialog"
      aria-labelledby="catalog-modal-title"
      onCancel={(event) => {
        event.preventDefault();
        onClose();
      }}
    >
      <div className="qr-dialog-head catalog-dialog-head">
        <div>
          <h2 id="catalog-modal-title">
            <Building2 size={20} aria-hidden="true" />
            Danh mục Khoa &amp; Lớp
          </h2>
          <p className="qr-dialog-sub">
            Quản lý danh mục chuẩn, ngừng sử dụng để giữ dữ liệu lịch sử hoặc xóa khi chưa có tham chiếu.
          </p>
        </div>
        <Button type="button" variant="outline" className="sm" onClick={onClose} aria-label="Đóng">
          <X size={16} aria-hidden="true" />
        </Button>
      </div>

      <div className="catalog-tabs-row">
        <div className="badge-group" role="tablist" aria-label="Chế độ xem danh mục">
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
        {tab === "catalog" && (
          <label className="catalog-toggle">
            <input
              type="checkbox"
              checked={includeInactive}
              onChange={(event) => {
                setIncludeInactive(event.target.checked);
                setError("");
              }}
            />
            <span>Hiện mục đã ngừng sử dụng</span>
          </label>
        )}
      </div>

      {(error || message) && (
        <div className="catalog-feedback">
          {error && (
            <p className="error" role="alert">
              {error}
            </p>
          )}
          {message && (
            <p className="success" role="status">
              {message}
            </p>
          )}
        </div>
      )}

      {tab === "catalog" && (
        <div className="catalog-split">
          <section className="catalog-pane catalog-pane-master" aria-label="Danh sách khoa">
            <div className="catalog-pane-head">
              <h3>{`Khoa (${faculties.length})`}</h3>
            </div>

            <form onSubmit={addFaculty} className="catalog-inline-form">
              <input
                id="new-catalog-faculty"
                aria-label="Tên khoa mới"
                placeholder="Tên khoa mới…"
                maxLength={120}
                value={facultyName}
                disabled={busy}
                onChange={(event) => setFacultyName(event.target.value)}
                required
              />
              <Button type="submit" className="sm" disabled={busy || !facultyName.trim()}>
                <Plus size={14} aria-hidden="true" /> Thêm
              </Button>
            </form>

            <div className="input-icon catalog-pane-search">
              <Search size={14} aria-hidden="true" />
              <input
                type="search"
                aria-label="Tìm khoa"
                placeholder="Tìm khoa…"
                value={facultySearch}
                onChange={(event) => setFacultySearch(event.target.value)}
              />
            </div>

            <div className="catalog-pane-scroll" role="region" aria-label="Danh sách các khoa">
              {facultiesRes.error && <p className="error">{facultiesRes.error}</p>}
              {!facultiesRes.data && !facultiesRes.error && (
                <p className="catalog-empty-inline" role="status">Đang tải danh sách khoa…</p>
              )}
              {facultiesRes.data && faculties.length === 0 && (
                <p className="catalog-empty-inline">Chưa có khoa nào. Nhập tên khoa ở trên để thêm mới.</p>
              )}
              {facultiesRes.data && faculties.length > 0 && filteredFaculties.length === 0 && (
                <p className="catalog-empty-inline">Không tìm thấy khoa phù hợp.</p>
              )}
              {filteredFaculties.map((faculty) => {
                const isSelected = selectedFaculty?.id === faculty.id;
                const facultyActive = faculty.isActive !== false;
                const count = faculty.classCount ?? (groupedClasses.get(faculty.id)?.length ?? 0);
                return (
                  <div
                    key={faculty.id}
                    role="button"
                    tabIndex={0}
                    aria-current={isSelected ? "true" : undefined}
                    className={`catalog-faculty-row${isSelected ? " is-selected" : ""}${!facultyActive ? " is-inactive" : ""}`}
                    onClick={() => selectFaculty(faculty.id)}
                    onKeyDown={(event) => {
                      if (event.key === "Enter" || event.key === " ") {
                        event.preventDefault();
                        selectFaculty(faculty.id);
                      }
                    }}
                  >
                    <div className="catalog-faculty-row-main">
                      <span className="catalog-faculty-row-name">{faculty.name}</span>
                      <div className="catalog-faculty-row-meta">
                        <span className="catalog-count-pill">{`${count} lớp`}</span>
                        {!facultyActive && (
                          <span className="catalog-status-pill is-inactive">Ngừng sử dụng</span>
                        )}
                      </div>
                    </div>
                    <div className="catalog-row-actions">
                      {faculty.canDelete === true && (
                        <button
                          type="button"
                          className="catalog-row-btn danger"
                          disabled={busy}
                          title={`Xóa khoa "${faculty.name}"`}
                          aria-label={`Xóa khoa ${faculty.name}`}
                          onClick={(event) => {
                            event.stopPropagation();
                            removeFaculty(faculty);
                          }}
                        >
                          <Trash2 size={14} aria-hidden="true" />
                        </button>
                      )}
                      {facultyActive ? (
                        <button
                          type="button"
                          className="catalog-row-btn"
                          disabled={busy}
                          title={`Ngừng sử dụng khoa "${faculty.name}"`}
                          aria-label={`Ngừng sử dụng khoa ${faculty.name}`}
                          onClick={(event) => {
                            event.stopPropagation();
                            toggleFacultyStatus(faculty);
                          }}
                        >
                          <PowerOff size={14} aria-hidden="true" />
                        </button>
                      ) : (
                        <button
                          type="button"
                          className="catalog-row-btn"
                          disabled={busy}
                          title={`Kích hoạt lại khoa "${faculty.name}"`}
                          aria-label={`Kích hoạt lại khoa ${faculty.name}`}
                          onClick={(event) => {
                            event.stopPropagation();
                            toggleFacultyStatus(faculty);
                          }}
                        >
                          <RotateCcw size={14} aria-hidden="true" />
                        </button>
                      )}
                    </div>
                  </div>
                );
              })}
            </div>
          </section>

          <section className="catalog-pane catalog-pane-detail" aria-label="Danh sách lớp thuộc khoa đang chọn">
            <div className="catalog-pane-head">
              <div className="catalog-detail-heading">
                <h3>{selectedFaculty ? selectedFaculty.name : "Danh sách lớp"}</h3>
                {selectedFaculty && (
                  <span className="catalog-count-pill">{`${selectedClassCount} lớp`}</span>
                )}
              </div>
              {selectedFaculty && !selectedFacultyActive && (
                <p className="catalog-inactive-note" role="status">
                  Khoa đang ngừng sử dụng — cần kích hoạt lại khoa trước khi thêm hoặc mở lại lớp
                </p>
              )}
            </div>

            <form
              onSubmit={addClass}
              className="catalog-inline-form"
              title={
                !selectedFaculty
                  ? "Chọn một khoa trước khi thêm lớp"
                  : !selectedFacultyActive
                    ? "Cần kích hoạt lại khoa trước khi thêm lớp"
                    : undefined
              }
            >
              <input
                id="new-catalog-class"
                aria-label="Tên lớp mới"
                placeholder="Tên lớp mới (vd. DHCNTT25A)…"
                maxLength={100}
                value={className}
                disabled={busy || !selectedFaculty || !selectedFacultyActive}
                onChange={(event) => setClassName(event.target.value)}
                required
              />
              <Button
                type="submit"
                className="sm"
                disabled={busy || !selectedFaculty || !selectedFacultyActive || !className.trim()}
              >
                <Plus size={14} aria-hidden="true" /> Thêm lớp
              </Button>
            </form>

            <div className="input-icon catalog-pane-search">
              <Search size={14} aria-hidden="true" />
              <input
                type="search"
                aria-label="Tìm nhanh lớp"
                placeholder="Tìm nhanh lớp (vd. 24, CS, IT)…"
                value={classSearch}
                disabled={!selectedFaculty || classesForSelected.length === 0}
                onChange={(event) => setClassSearch(event.target.value)}
              />
            </div>

            <div className="catalog-pane-scroll" role="region" aria-label="Các lớp trực thuộc">
              {!selectedFaculty ? (
                <EmptyState icon={Building2}>
                  Chọn một khoa ở cột bên trái để xem và quản lý danh sách lớp.
                </EmptyState>
              ) : classesRes.error ? (
                <p className="error">{classesRes.error}</p>
              ) : !classesRes.data ? (
                <p className="catalog-empty-inline" role="status">Đang tải danh sách lớp…</p>
              ) : classesForSelected.length === 0 ? (
                <EmptyState icon={Building2}>
                  Khoa này chưa có lớp nào. Nhập tên lớp ở trên để thêm mới.
                </EmptyState>
              ) : filteredClasses.length === 0 ? (
                <p className="catalog-empty-inline">Không tìm thấy lớp phù hợp.</p>
              ) : (
                <ul className="catalog-class-list">
                  {filteredClasses.map((item) => {
                    const classActive = item.isActive !== false;
                    const parentActive = item.facultyIsActive !== false && selectedFacultyActive;
                    const effectiveActive = classActive && parentActive;
                    const itemUsage = item.usageCount ?? 0;
                    const usageHint =
                      itemUsage > 0 ? ` (đang có ${itemUsage} dữ liệu tham chiếu)` : "";
                    return (
                      <li
                        key={item.id}
                        className={`catalog-class-row${!effectiveActive ? " is-inactive" : ""}`}
                      >
                        <div className="catalog-class-row-main">
                          <span className="catalog-class-row-name">{item.name}</span>
                          <div className="catalog-class-row-pills">
                            {!classActive ? (
                              <span className="catalog-status-pill is-inactive">Ngừng sử dụng</span>
                            ) : !parentActive ? (
                              <span className="catalog-status-pill is-inactive">Khoa tắt</span>
                            ) : null}
                            <span className="catalog-usage-pill">
                              {itemUsage > 0 ? `${itemUsage} liên kết` : "Chưa dùng"}
                            </span>
                          </div>
                        </div>
                        <div className="catalog-row-actions">
                          {item.canDelete === true && (
                            <button
                              type="button"
                              className="catalog-row-btn danger"
                              disabled={busy}
                              title={`Xóa lớp "${item.name}" (chưa có dữ liệu tham chiếu)`}
                              aria-label={`Xóa lớp ${item.name}`}
                              onClick={() => removeClass(item)}
                            >
                              <Trash2 size={14} aria-hidden="true" />
                              <span className="catalog-btn-label">Xóa</span>
                            </button>
                          )}
                          {classActive ? (
                            <button
                              type="button"
                              className="catalog-row-btn"
                              disabled={busy}
                              title={`Ngừng sử dụng lớp "${item.name}"${usageHint}`}
                              aria-label={`Ngừng sử dụng lớp ${item.name}`}
                              onClick={() => toggleClassStatus(item)}
                            >
                              <PowerOff size={14} aria-hidden="true" />
                              <span className="catalog-btn-label">Ngừng sử dụng</span>
                            </button>
                          ) : (
                            <button
                              type="button"
                              className="catalog-row-btn"
                              disabled={busy || !parentActive}
                              title={
                                parentActive
                                  ? `Kích hoạt lại lớp "${item.name}"`
                                  : "Cần kích hoạt lại khoa trước khi kích hoạt lại lớp"
                              }
                              aria-label={`Kích hoạt lại lớp ${item.name}`}
                              onClick={() => toggleClassStatus(item)}
                            >
                              <RotateCcw size={14} aria-hidden="true" />
                              <span className="catalog-btn-label">Kích hoạt lại</span>
                            </button>
                          )}
                        </div>
                      </li>
                    );
                  })}
                </ul>
              )}
            </div>
          </section>
        </div>
      )}

      {tab === "mismatches" && (
        <div className="catalog-mismatches-body">
          <div className="row between" style={{ marginBottom: 10, gap: 8, flexWrap: "wrap" }}>
            <small className="cell-sub">
              Chỉ liệt kê đối chiếu; dữ liệu cũ và các mục đã ngừng sử dụng vẫn giữ nguyên, không tự gộp các tên gần giống.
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
            <div className="card scroll record-list catalog-mismatches-scroll">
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

      <div className="qr-dialog-actions catalog-dialog-foot">
        <Button type="button" className="sm" onClick={onClose}>
          Đóng
        </Button>
      </div>
    </dialog>
  );
}
