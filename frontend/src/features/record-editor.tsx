"use client";

import { studentName } from "@/lib/display-labels";
import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { useRef, useState, type FormEvent } from "react";
import { CalendarDays, MapPin, UserRound } from "lucide-react";
import { BackLink } from "@/components/ui/back-link";
import { DateTimeInput } from "@/components/ui/date-time-input";
import { Button } from "@/components/ui/button";
import { PageHeading } from "@/components/ui/page-heading";
import { FacultyClassPicker } from "@/features/academic-catalog";
import { useData } from "@/lib/use-data";
import {
  api,
  ApiError,
  enrollmentModes,
  genderEligibilities,
  laborCreditLabel,
  studentGenders,
  time,
  workCategories,
  workIntensities,
  type Session,
} from "@/lib/api";
import { Feedback } from "@/features/portal-shared";

export function Editor({
  session,
  kind,
  id,
}: {
  session: Session;
  kind: "activities" | "students";
  id: string;
}) {
  const searchParams = useSearchParams();
  const creating = id === "new";
  const cloneId = kind === "activities" && creating ? searchParams.get("clone") : null;
  const cloning = Boolean(cloneId);
  const endpoint = "admin/" + kind + (creating ? "" : "/" + id);
  const { data, error } = useData<Record<string, string | number | null>>(
    cloning ? "admin/activities/" + cloneId : creating ? "auth/me" : endpoint,
    session,
  );
  const formRef = useRef<HTMLFormElement>(null);
  const [gpsBusy, setGpsBusy] = useState(false);
  const [gpsNote, setGpsNote] = useState("");
  const [failure, setFailure] = useState(""),
    [busy, setBusy] = useState(false);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({});
  const needsSessionCredit = kind === "activities" && !creating && data?.creditSessions === null;
  const maximumLengths: Record<string, number> = {
    studentCode: 40, username: 100, initialPassword: 256, fullName: 150,
    major: 150, cohort: 40, schoolEmail: 254, phone: 24,
    className: 100, faculty: 120, title: 200, description: 4000, location: 300,
    eligibleClassName: 100, eligibleFaculty: 120, completionCriteria: 4000,
  };
  const placeholders: Record<string, string> = {
    studentCode: "vd. SV2026001",
    username: "vd. sv.nguyenvana",
    initialPassword: "Tối thiểu 6 ký tự",
    fullName: "vd. Nguyễn Văn An",
    className: "vd. CNTT1",
    faculty: "vd. Công nghệ thông tin",
    major: "vd. Kỹ thuật phần mềm",
    cohort: "vd. K24",
    schoolEmail: "vd. sv2026001@example.edu",
    phone: "Nhập số điện thoại liên hệ",
    title: "vd. Vệ sinh khuôn viên khu A",
    description: "Mô tả ngắn gọn công việc, dụng cụ cần chuẩn bị và yêu cầu tham gia…",
    location: "vd. Sân trường khu A",
    capacity: "vd. 30",
    creditSessions: "vd. 2",
    latitude: "vd. 10.029934",
    longitude: "vd. 105.770615",
    allowedRadiusMeters: "vd. 200",
  };
  const hints: Record<string, string> = {
    initialPassword: "Mật khẩu ban đầu dài 6–256 ký tự.",
    creditSessions: "Nhập số nguyên dương. Sinh viên nhận mức này sau khi được xác nhận hoàn thành.",
    registrationDeadline: "Áp dụng cho sinh viên tự đăng ký. Để trống để nhận đến trước giờ bắt đầu.",
    eligibleFaculty: "Nhập tên khoa như trong hồ sơ sinh viên.",
    eligibleClassName: "Nhập tên lớp như trong hồ sơ sinh viên.",
    genderEligibility: !creating && Number(data?.registeredCount) > 0
      ? "Đợt đã có người đăng ký nên không thể thay đổi điều kiện giới tính."
      : "Mức độ công việc và đối tượng giới tính là hai lựa chọn độc lập.",
    startAt: "Tránh khung giờ dành cho thống kê và cấp giấy (mặc định 13:00–17:00 thứ Bảy).",
    allowedRadiusMeters: "Từ 20 đến 5.000 mét (mặc định 200m nếu có tọa độ). Chỉ cảnh báo, không chặn điểm danh.",
  };
  const router = useRouter();
  const sections: { title: string; note: string; fields: [string, string, boolean?][] }[] =
    kind === "students"
      ? [
        ...(creating
          ? [
            {
              title: "Thông tin tài khoản",
              note: "Tài khoản dùng để đăng nhập vào cổng sinh viên.",
              fields: [
                ["username", "Tên đăng nhập"],
                ["initialPassword", "Mật khẩu ban đầu"],
              ] as [string, string, boolean?][],
            },
          ]
          : []),
        {
          title: "Hồ sơ học vụ",
          note: "Thông tin định danh hiển thị trên danh sách và bảng điểm danh.",
          fields: [
            ...(creating ? ([["studentCode", "Mã sinh viên"]] as [string, string, boolean?][]) : []),
            ["fullName", "Họ tên", !creating],
            ["major", "Ngành học (tùy chọn)"],
            ["cohort", "Khóa học (tùy chọn)"],
            ["gender", "Giới tính (tùy chọn)"],
          ],
        },
        {
          title: "Thông tin liên hệ",
          note: "Chỉ cán bộ và sinh viên sở hữu hồ sơ xem được thông tin liên hệ.",
          fields: [
            ["schoolEmail", "Email trường (tùy chọn)"],
            ["phone", "Số điện thoại (tùy chọn)"],
          ],
        },
      ]
      : [
        {
          title: "Thông tin đợt lao động",
          note: "Tên, địa điểm và mô tả hiển thị công khai khi đợt được mở đăng ký.",
          fields: [
            ["title", "Tên công việc", true],
            ["workCategory", "Loại công việc"],
            ["workIntensity", "Mức độ công việc"],
            ["description", "Mô tả công việc", true],
            ["completionCriteria", "Tiêu chí hoàn thành (tùy chọn)", true],
            ["location", "Địa điểm", true],
          ],
        },
        {
          title: "Thời gian & chỉ tiêu",
          note: "Giờ Việt Nam (UTC+7), định dạng 24 giờ.",
          fields: [
            ["startAt", "Bắt đầu"],
            ["endAt", "Kết thúc"],
            ["registrationDeadline", "Hạn đăng ký (tùy chọn)", true],
            ["capacity", "Sức chứa"],
            ...(needsSessionCredit ? [] : [["creditSessions", "Số buổi công nhận"]] as [string, string][]),
          ],
        },
        {
          title: "Đối tượng và cách ghi danh",
          note: "Để trống khoa và lớp để nhận sinh viên từ mọi khoa, lớp.",
          fields: [
            ["enrollmentMode", "Cách nhận danh sách", true],
            ["genderEligibility", "Đối tượng giới tính", true],
          ],
        },
        {
          title: "Vị trí GPS điểm danh (tùy chọn)",
          note: "Bỏ trống nếu không kiểm tra vị trí khi quét QR. Khi có tọa độ, sinh viên quét ngoài bán kính chỉ bị gắn cảnh báo (không chặn).",
          fields: [
            ["latitude", "Vĩ độ (Latitude)"],
            ["longitude", "Kinh độ (Longitude)"],
            ["allowedRadiusMeters", "Bán kính cho phép (mét)"],
          ],
        },
      ];
  function setGpsInputs(lat: string, lng: string, radius?: string) {
    const form = formRef.current;
    if (!form) return;
    const latInput = form.elements.namedItem("latitude") as HTMLInputElement | null;
    const lngInput = form.elements.namedItem("longitude") as HTMLInputElement | null;
    const radiusInput = form.elements.namedItem("allowedRadiusMeters") as HTMLInputElement | null;
    if (latInput) latInput.value = lat;
    if (lngInput) lngInput.value = lng;
    if (radiusInput && radius !== undefined) radiusInput.value = radius;
  }
  function captureCurrentGps() {
    if (typeof window === "undefined" || !navigator.geolocation) {
      setGpsNote("Trình duyệt không hỗ trợ lấy vị trí GPS.");
      return;
    }
    setGpsBusy(true);
    setGpsNote("Đang lấy tọa độ hiện tại…");
    navigator.geolocation.getCurrentPosition(
      (position) => {
        const form = formRef.current;
        const radiusInput = form?.elements.namedItem("allowedRadiusMeters") as HTMLInputElement | null;
        const nextRadius = radiusInput && radiusInput.value.trim() ? undefined : "200";
        setGpsInputs(
          position.coords.latitude.toFixed(6),
          position.coords.longitude.toFixed(6),
          nextRadius,
        );
        const accuracy = Number.isFinite(position.coords.accuracy)
          ? ` (sai số ±${Math.round(position.coords.accuracy)}m)`
          : "";
        setGpsNote(`Đã điền tọa độ hiện tại${accuracy}.`);
        setGpsBusy(false);
      },
      (geoError) => {
        setGpsNote(
          geoError.code === geoError.PERMISSION_DENIED
            ? "Bạn đã từ chối quyền vị trí. Hãy cấp quyền hoặc nhập tọa độ thủ công."
            : "Không lấy được tọa độ hiện tại. Hãy thử lại hoặc nhập thủ công.",
        );
        setGpsBusy(false);
      },
      { enableHighAccuracy: true, timeout: 8_000, maximumAge: 10_000 },
    );
  }
  function clearGpsCoordinates() {
    setGpsInputs("", "", "");
    setGpsNote("Đã xóa tọa độ GPS.");
  }
  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setBusy(true);
    setFailure("");
    setFieldErrors({});
    const values: Record<string, string | number | boolean | null> = Object.fromEntries(
      new FormData(event.currentTarget),
    ) as Record<string, string>;
    try {
      if (kind === "students" && values.gender === "") {
        values.gender = null;
        if (!creating) values.clearGender = true;
      }
      if (kind === "activities") {
        values.capacity = Number(values.capacity);
        if ("creditSessions" in values) values.creditSessions = Number(values.creditSessions);
        const start = new Date(String(values.startAt) + "+07:00");
        const end = new Date(String(values.endAt) + "+07:00");
        if (!Number.isFinite(start.getTime()) || !Number.isFinite(end.getTime()))
          throw new Error("Vui lòng nhập ngày và giờ hợp lệ.");
        values.startAt = start.toISOString();
        values.endAt = end.toISOString();
        const deadline = values.registrationDeadline
          ? new Date(String(values.registrationDeadline) + "+07:00")
          : null;
        if (deadline && !Number.isFinite(deadline.getTime()))
          throw new Error("Vui lòng nhập hạn đăng ký hợp lệ.");
        values.registrationDeadline = deadline?.toISOString() ?? null;
        const parseOptionalNumber = (raw: unknown) => {
          const text = String(raw ?? "").trim();
          if (!text) return null;
          const parsed = Number(text);
          return Number.isFinite(parsed) ? parsed : Number.NaN;
        };
        values.latitude = parseOptionalNumber(values.latitude);
        values.longitude = parseOptionalNumber(values.longitude);
        values.allowedRadiusMeters = parseOptionalNumber(values.allowedRadiusMeters);
        if (
          Number.isNaN(values.latitude) ||
          Number.isNaN(values.longitude) ||
          Number.isNaN(values.allowedRadiusMeters)
        )
          throw new Error("Vui lòng nhập tọa độ và bán kính GPS hợp lệ.");
      }
      await api(endpoint, session, creating ? "POST" : "PUT", values);
      router.push("/admin/" + kind);
    } catch (error) {
      setFailure((error as Error).message);
      if (error instanceof ApiError) setFieldErrors(error.fieldErrors);
    } finally {
      setBusy(false);
    }
  }
  return (
    <>
      <BackLink href={"/admin/" + kind}>
        {kind === "students" ? "Về danh sách sinh viên" : "Về danh sách đợt lao động"}
      </BackLink>
      <PageHeading
        title={
          cloning
            ? "Nhân bản đợt lao động"
            : (creating ? "Thêm mới " : "Cập nhật ") + (kind === "students" ? "sinh viên" : "đợt lao động")
        }
        icon={kind === "students" ? UserRound : CalendarDays}
        description={kind === "students"
          ? creating
            ? "Khởi tạo tài khoản đăng nhập và hồ sơ học vụ cho sinh viên mới."
            : "Xem tài khoản do trường cấp, cập nhật hồ sơ học vụ và thông tin liên hệ."
          : cloning
            ? "Tạo đợt mới từ thông tin đợt cũ. Chọn lịch mới và bấm Lưu để tạo."
            : creating
              ? "Thiết lập lịch, địa điểm, sức chứa và số buổi công nhận cho đợt mới."
              : "Điều chỉnh thông tin đợt lao động."}
      />
      <Feedback error={error} loading={!data} />
      {kind === "students" && !creating && data && (
        <section className="card student-summary" aria-label="Thông tin tài khoản sinh viên">
          <div className="profile">
            <span className="avatar large" aria-hidden="true">{String(data.fullName).slice(0, 1).toUpperCase()}</span>
            <div>
              <h2>{studentName(String(data.fullName))}</h2>
              <span className="code-chip">{data.studentCode}</span>
            </div>
          </div>
          <dl className="profile-details">
            <div><dt>Tên đăng nhập</dt><dd>{data.username ?? "Chưa cập nhật"}</dd></div>
            <div><dt>Ngày cấp tài khoản</dt><dd>{data.createdAt ? time(String(data.createdAt)) : "Chưa cập nhật"}</dd></div>
            <div><dt>Cập nhật hồ sơ</dt><dd>{data.updatedAt ? time(String(data.updatedAt)) : "Chưa cập nhật"}</dd></div>
            <div><dt>Đợt đã hoàn thành</dt><dd>{data.completedCount ?? "—"}</dd></div>
            <div><dt>Số buổi công nhận</dt><dd>{data.totalRecognizedSessions == null ? "—" : laborCreditLabel(Number(data.totalRecognizedSessions))}</dd></div>
          </dl>
        </section>
      )}
      {needsSessionCredit && (
        <p className="note-box">Đợt chưa có mức công nhận. Cài số buổi tại{" "}
          <Link href={"/" + endpoint}>trang chi tiết đợt</Link>.
        </p>
      )}
      {data && (
        <form key={cloneId ?? id} ref={formRef} className="card form-card" onSubmit={submit}>
          {sections.map((section) => (
            <div className="form-section" key={section.title}>
              <div className="form-section-head">
                <h2>{section.title}</h2>
                <p>{section.note}</p>
              </div>
              {kind === "activities" && section.title.startsWith("Vị trí GPS") && (
                <div className="gps-editor-toolbar">
                  <Button type="button" variant="outline" className="sm" disabled={busy || gpsBusy}
                    onClick={captureCurrentGps}>
                    <MapPin size={15} aria-hidden="true" />
                    {gpsBusy ? "Đang lấy tọa độ…" : "Lấy tọa độ hiện tại"}
                  </Button>
                  <Button type="button" variant="outline" className="sm" disabled={busy || gpsBusy}
                    onClick={clearGpsCoordinates}>
                    Xóa tọa độ
                  </Button>
                  {gpsNote && <span className="gps-editor-note" role="status">{gpsNote}</span>}
                </div>
              )}
              <div className="form-grid">
                {kind === "students" && section.title === "Hồ sơ học vụ" && (
                  <FacultyClassPicker
                    session={session}
                    facultyField="faculty"
                    classField="className"
                    facultyLabel="Khoa"
                    classLabel="Lớp"
                    defaultFaculty={creating ? "" : String(data.faculty ?? "")}
                    defaultClass={creating ? "" : String(data.className ?? "")}
                    required
                    disabled={busy}
                    facultyError={fieldErrors.faculty}
                    classError={fieldErrors.className}
                  />
                )}
                {kind === "activities" && section.title === "Đối tượng và cách ghi danh" && (
                  <FacultyClassPicker
                    session={session}
                    facultyField="eligibleFaculty"
                    classField="eligibleClassName"
                    facultyLabel="Khoa được tham gia (tùy chọn)"
                    classLabel="Lớp được tham gia (tùy chọn)"
                    defaultFaculty={creating ? "" : String(data.eligibleFaculty ?? "")}
                    defaultClass={creating ? "" : String(data.eligibleClassName ?? "")}
                    disabled={busy}
                    facultyError={fieldErrors.eligibleFaculty}
                    classError={fieldErrors.eligibleClassName}
                    facultyHint="Chọn khoa từ danh mục hoặc để trống để mở cho mọi khoa."
                    classHint="Chỉ hiển thị các lớp thuộc khoa đã chọn."
                  />
                )}
                {section.fields.map(([name, label, full]) => {
                  const date = name.endsWith("At") || name === "registrationDeadline";
                  const numeric = name === "capacity" || name === "creditSessions" || name === "allowedRadiusMeters";
                  const coordinate = name === "latitude" || name === "longitude";
                  let value = creating && !cloning ? "" : date && cloning ? "" : String(data[name] ?? "");
                  if (date && value)
                    value = new Date(new Date(value).getTime() + 7 * 3600000)
                      .toISOString()
                      .slice(0, 16);
                  return (
                    <div
                      key={name}
                      className={"field" + (full ? " field-full" : "")}
                    >
                      <label htmlFor={name}>{label}</label>
                      {date ? (
                        <DateTimeInput id={name} name={name} label={label} defaultValue={value}
                          optional={name === "registrationDeadline"} invalid={!!fieldErrors[name]?.length} />
                      ) : name === "enrollmentMode" || name === "workCategory" || name === "workIntensity" || name === "genderEligibility" || name === "gender" ? (
                        (() => {
                          const options = name === "workCategory"
                            ? workCategories
                            : name === "workIntensity"
                              ? workIntensities
                              : name === "genderEligibility"
                                ? genderEligibilities
                                : name === "gender"
                                  ? studentGenders
                                  : enrollmentModes;
                          const fallback = name === "workCategory"
                            ? "CampusCleaning"
                            : name === "workIntensity"
                              ? "Mixed"
                              : name === "genderEligibility"
                                ? "All"
                                : name === "gender"
                                  ? ""
                                  : "SelfRegistration";
                          const lockedGender = name === "genderEligibility" && !creating && Number(data.registeredCount) > 0;
                          return (
                            <select id={name} name={name}
                              defaultValue={value || fallback}
                              disabled={lockedGender}
                              aria-invalid={Boolean(fieldErrors[name]?.length)}
                              aria-describedby={fieldErrors[name]?.length ? name + "-error" : undefined}>
                              {name === "gender" && <option value="">Chưa cập nhật</option>}
                              {Object.entries(options).map(([mode, label]) => (
                                <option key={mode} value={mode}>{label}</option>
                              ))}
                            </select>
                          );
                        })()
                      ) : name === "description" || name === "completionCriteria" ? (
                        <textarea
                          id={name}
                          name={name}
                          required={name === "description"}
                          placeholder={placeholders[name]}
                          maxLength={4000}
                          defaultValue={value}
                          aria-invalid={Boolean(fieldErrors[name]?.length)}
                          aria-describedby={fieldErrors[name]?.length ? name + "-error" : undefined}
                        />
                      ) : (
                        <input
                          id={name}
                          name={name}
                          required={!["registrationDeadline", "eligibleFaculty", "eligibleClassName", "major", "cohort", "schoolEmail", "phone", "latitude", "longitude", "allowedRadiusMeters"].includes(name)}
                          placeholder={placeholders[name]}
                          defaultValue={value}
                          type={numeric || coordinate ? "number" : name === "initialPassword" ? "password"
                            : name === "schoolEmail" ? "email" : name === "phone" ? "tel" : "text"}
                          min={name === "latitude" ? -90 : name === "longitude" ? -180 : name === "allowedRadiusMeters" ? 20 : numeric ? 1 : undefined}
                          max={name === "latitude" ? 90 : name === "longitude" ? 180 : name === "allowedRadiusMeters" ? 5000 : numeric ? 2147483647 : undefined}
                          step={coordinate ? "any" : numeric ? "1" : undefined}
                          minLength={name === "initialPassword" ? 6 : coordinate || numeric ? undefined : 1}
                          maxLength={maximumLengths[name]}
                          aria-invalid={Boolean(fieldErrors[name]?.length)}
                          aria-describedby={fieldErrors[name]?.length ? name + "-error" : undefined}
                        />
                      )}
                      {hints[name] && !fieldErrors[name]?.length && (
                        <small>{hints[name]}</small>
                      )}
                      {fieldErrors[name]?.length > 0 && (
                        <span id={name + "-error"} className="error">
                          {fieldErrors[name].join(" ")}
                        </span>
                      )}
                    </div>
                  );
                })}
              </div>
            </div>
          ))}
          {failure && (
            <div className="form-alert">
              <p className="error" role="alert">
                {failure}
              </p>
            </div>
          )}
          <div className="form-footer">
            <Link className="btn" href={"/admin/" + kind}>
              Hủy
            </Link>
            <Button disabled={busy}>
              {busy ? "Đang lưu…" : "Lưu thông tin"}
            </Button>
          </div>
        </form>
      )}
    </>
  );
}
