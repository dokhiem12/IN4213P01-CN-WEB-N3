"use client";
import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useEffect, useState, type FormEvent } from "react";
import { Button } from "@/components/ui/button";
import { useSession } from "@/features/auth-context";
import { Recommendations } from "@/features/recommendations";
import { AiUsagePanel } from "@/features/ai-usage";
import {
  api,
  ApiError,
  labels,
  time,
  type Session,
  type Page,
  type Activity,
  type Student,
  type History,
  type Chat,
} from "@/lib/api";

export function Portal() {
  const { session, setSession } = useSession();
  const router = useRouter();
  const path = usePathname();
  useEffect(() => {
    const clear = () => {
      setSession(null);
      router.replace("/login");
    };
    window.addEventListener("session-expired", clear);
    return () => window.removeEventListener("session-expired", clear);
  }, [router, setSession]);
  if (!session)
    return (
      <Login
        onLogin={(value) => {
          setSession(value);
          router.replace("/" + value.account.role.toLowerCase() + "/dashboard");
        }}
      />
    );
  const role = session.account.role.toLowerCase();
  const links =
    role === "admin"
      ? [
          ["dashboard", "Tổng quan"],
          ["students", "Sinh viên"],
          ["activities", "Đợt lao động"],
          ["ai-usage", "Thống kê AI"],
        ]
      : [
          ["dashboard", "Tổng quan"],
          ["activities", "Đợt lao động"],
          ["registrations", "Lao động của tôi"],
          ["recommendations", "Gợi ý phù hợp"],
          ["profile", "Hồ sơ"],
          ["chat", "Trợ lý AI"],
        ];
  const valid = path.startsWith("/" + role + "/");
  return (
    <div className="shell">
      <aside>
        <Link className="brand" href={"/" + role + "/dashboard"}>
          Lao động sinh viên
        </Link>
        <nav>
          {links.map(([url, label]) => (
            <Link
              className={path.includes(url) ? "active" : ""}
              key={url}
              href={"/" + role + "/" + url}
            >
              {label}
            </Link>
          ))}
        </nav>
        <p style={{ marginTop: "3rem" }}>
          <small style={{ color: "#bed5cb" }}>
            Không gian {role === "admin" ? "quản trị viên" : "sinh viên"} · DEMO
          </small>
        </p>
      </aside>
      <main>
        <header className="top">
          <span>{session.account.username}</span>
          <Button
            variant="outline"
            onClick={async () => {
              try {
                await api("auth/logout", session, "POST");
              } finally {
                setSession(null);
                router.replace("/login");
              }
            }}
          >
            Đăng xuất
          </Button>
        </header>
        {valid ? (
          <Workspace key={path} path={path} session={session} />
        ) : (
          <p>Chọn một mục trong thanh điều hướng để tiếp tục.</p>
        )}
      </main>
    </div>
  );
}
function Login({ onLogin }: { onLogin: (session: Session) => void }) {
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setBusy(true);
    setError("");
    const data = new FormData(event.currentTarget);
    try {
      onLogin(
        await api<Session>(
          "auth/login",
          null,
          "POST",
          Object.fromEntries(data),
        ),
      );
    } catch (error) {
      setError((error as Error).message);
    } finally {
      setBusy(false);
    }
  }
  return (
    <div className="login">
      <p className="badge">HỆ THỐNG DEMO</p>
      <h1>Lao động sinh viên</h1>
      <p>Đăng nhập để quản lý lịch tham gia và kết quả lao động.</p>
      <form className="card" onSubmit={submit}>
        <h2>Đăng nhập</h2>
        <label>
          Tên đăng nhập
          <input
            name="username"
            required
            autoComplete="username"
            maxLength={100}
          />
        </label>
        <label>
          Mật khẩu
          <input
            name="password"
            type="password"
            required
            autoComplete="current-password"
            maxLength={256}
          />
        </label>
        {error && (
          <p role="alert" className="error">
            {error}
          </p>
        )}
        <Button disabled={busy}>
          {busy ? "Đang đăng nhập…" : "Đăng nhập"}
        </Button>
      </form>
      <small>Tài khoản mẫu được tạo bằng lệnh seed của dự án.</small>
    </div>
  );
}
function Workspace({ path, session }: { path: string; session: Session }) {
  const parts = path.split("/").filter(Boolean);
  const admin = session.account.role === "Admin";
  const section = parts[1];
  const id = parts[2];
  if (section === "ai-usage" && admin) return <AiUsagePanel key={session.account.id} session={session} />;
  if (section === "recommendations" && !admin) return <Recommendations key={session.account.id} session={session} />;
  if (section === "chat") return <ChatPanel session={session} />;
  if (section === "dashboard") return <Dashboard session={session} />;
  if (section === "profile") return <Profile session={session} />;
  if (section === "registrations" || parts[3] === "registrations")
    return <Registrations session={session} activityId={id} />;
  if (section === "students")
    return id ? (
      <Editor session={session} kind="students" id={id} />
    ) : (
      <Students session={session} />
    );
  if (section === "activities" && (id === "new" || parts[3] === "edit"))
    return <Editor session={session} kind="activities" id={id} />;
  if (section === "activities")
    return id ? (
      <ActivityDetail session={session} id={id} />
    ) : (
      <Activities session={session} admin={admin} />
    );
  return <p>Chọn một mục trong thanh điều hướng.</p>;
}
function useData<T>(path: string | null, session: Session) {
  const key = session.account.id + "/" + path;
  const [response, setResponse] = useState<{key: string; data: T | null; error: string} | null>(null);
  const [revision, setRevision] = useState(0);
  useEffect(() => {
    if (!path) return;
    let active = true;
    api<T>(path, session)
      .then((value) => {
        if (active) {
          setResponse({key, data: value, error: ""});
        }
      })
      .catch((error) => {
        if (active) setResponse({key, data: null, error: error.message});
      });
    return () => {
      active = false;
    };
  }, [path, key, session, revision]);
  return {
    data: response?.key === key ? response.data : null,
    error: response?.key === key ? response.error : "",
    reload: () => setRevision((x) => x + 1),
  };
}
function Feedback({ error, loading }: { error: string; loading: boolean }) {
  return error ? (
    <p role="alert" className="error">
      {error}
    </p>
  ) : loading ? (
    <p role="status">Đang tải dữ liệu…</p>
  ) : null;
}
function Pagination({
  page,
  hasMore,
  onChange,
}: {
  page: number;
  hasMore: boolean;
  onChange: (page: number) => void;
}) {
  return (
    <div className="row">
      <Button
        variant="outline"
        disabled={page === 1}
        onClick={() => onChange(page - 1)}
      >
        Trang trước
      </Button>
      <span>Trang {page}</span>
      <Button
        variant="outline"
        disabled={!hasMore}
        onClick={() => onChange(page + 1)}
      >
        Trang sau
      </Button>
    </div>
  );
}
function ActivityCard({
  activity,
  base,
}: {
  activity: Activity;
  base: string;
}) {
  return (
    <article className="card">
      <span className="badge">{labels[activity.status]}</span>
      <h2>
        <Link href={base + "/" + activity.id}>{activity.title}</Link>
      </h2>
      <p>
        {time(activity.startAt)}
        <br />
        {activity.location}
      </p>
      <div className="row">
        <strong>{activity.creditHours} giờ</strong>
        <small>
          {activity.remainingSlots} / {activity.capacity} chỗ còn lại
        </small>
      </div>
      <Link
        className="btn"
        style={{ marginTop: "1rem" }}
        href={base + "/" + activity.id}
      >
        Xem chi tiết
      </Link>
    </article>
  );
}
function Activities({ session, admin }: { session: Session; admin: boolean }) {
  const [search, setSearch] = useState(""),
    [query, setQuery] = useState(""),
    [status, setStatus] = useState(""),
    [page, setPage] = useState(1);
  const base = admin ? "admin/activities" : "activities";
  const { data, error } = useData<Page<Activity>>(
    base +
      "?search=" +
      encodeURIComponent(query) +
      "&page=" +
      page +
      (status ? "&status=" + status : ""),
    session,
  );
  return (
    <>
      <div className="top">
        <div>
          <h1>Đợt lao động</h1>
          <p>Tra cứu lịch, địa điểm và số chỗ hiện tại.</p>
        </div>
        {admin && (
          <Link className="btn primary" href="/admin/activities/new">
            Tạo đợt
          </Link>
        )}
      </div>
      <form
        className="filter"
        onSubmit={(e) => {
          e.preventDefault();
          setQuery(search);
          setPage(1);
        }}
      >
        <input
          aria-label="Tìm tên đợt"
          placeholder="Tìm tên đợt lao động"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
        />
        <select
          style={{ width: "auto" }}
          aria-label="Trạng thái"
          value={status}
          onChange={(e) => {
            setStatus(e.target.value);
            setPage(1);
          }}
        >
          <option value="">Mọi trạng thái</option>
          {(admin
            ? ["Draft", "Open", "Closed", "Completed"]
            : ["Open", "Closed", "Completed"]
          ).map((s) => (
            <option key={s} value={s}>
              {labels[s]}
            </option>
          ))}
        </select>
        <Button>Tìm kiếm</Button>
      </form>
      <Feedback error={error} loading={!data} />
      <div className="grid">
        {data?.items.map((x) => (
          <ActivityCard
            key={x.id}
            activity={x}
            base={admin ? "/admin/activities" : "/student/activities"}
          />
        ))}
      </div>
      {data && !data.items.length && <p>Chưa có đợt phù hợp.</p>}
      {data && (
        <Pagination page={page} hasMore={data.hasMore} onChange={setPage} />
      )}
    </>
  );
}
function ActivityDetail({ session, id }: { session: Session; id: string }) {
  const admin = session.account.role === "Admin";
  const base = admin ? "admin/activities" : "activities";
  const { data, error, reload } = useData<Activity>(base + "/" + id, session);
  const [message, setMessage] = useState(""),
    [failure, setFailure] = useState(""),
    [busy, setBusy] = useState(false);
  async function action(name: string) {
    if (
      !window.confirm(
        name === "registrations"
          ? "Xác nhận đăng ký đợt lao động này?"
          : "Xác nhận thay đổi trạng thái đợt?",
      )
    )
      return;
    setBusy(true);
    setFailure("");
    setMessage("");
    try {
      await api(base + "/" + id + "/" + name, session, "POST");
      setMessage("Đã lưu thành công.");
      reload();
    } catch (error) {
      setFailure((error as Error).message);
    } finally {
      setBusy(false);
    }
  }
  return (
    <>
      <Feedback error={error} loading={!data} />
      {data && (
        <>
          <span className="badge">{labels[data.status]}</span>
          <h1>{data.title}</h1>
          <div className="card">
            <p className="message">{data.description}</p>
            <p>
              <strong>Địa điểm</strong> · {data.location}
            </p>
            <p>
              <strong>Bắt đầu</strong> · {time(data.startAt)}
              <br />
              <strong>Kết thúc</strong> · {time(data.endAt)}
            </p>
            <p>
              {data.creditHours} giờ công nhận · {data.registeredCount} đã đăng
              ký · {data.remainingSlots} chỗ còn lại / {data.capacity}
            </p>
            <div className="row">
              {admin ? (
                <>
                  <Link
                    className="btn"
                    href={"/admin/activities/" + id + "/edit"}
                  >
                    Sửa thông tin
                  </Link>
                  <Link
                    className="btn"
                    href={"/admin/activities/" + id + "/registrations"}
                  >
                    Điểm danh & kết quả
                  </Link>
                  {data.status === "Draft" || data.status === "Closed" ? (
                    <Button disabled={busy} onClick={() => action("open")}>
                      Mở đăng ký
                    </Button>
                  ) : null}
                  {data.status === "Open" && (
                    <Button disabled={busy} onClick={() => action("close")}>
                      Đóng đăng ký
                    </Button>
                  )}
                  {data.status === "Closed" && (
                    <Button disabled={busy} onClick={() => action("complete")}>
                      Hoàn tất đợt
                    </Button>
                  )}
                </>
              ) : (
                <Button
                  disabled={busy || !!data.registrationBlockCode}
                  onClick={() => action("registrations")}
                >
                  {data.registrationBlockCode
                    ? labels[data.registrationBlockCode]
                    : "Đăng ký tham gia"}
                </Button>
              )}
            </div>
            {failure && (
              <p role="alert" className="error">
                {failure}
              </p>
            )}
            {message && (
              <p role="status" className="success">
                {message}
              </p>
            )}
          </div>
        </>
      )}
    </>
  );
}
type DashboardData = {
  totalRecognizedHours: number;
  completedCount: number;
  registrationCount: number;
  upcomingCount: number;
  studentCount: number;
  activityCount: number;
  upcoming: History[];
  recentActivities: Activity[];
};
function Dashboard({ session }: { session: Session }) {
  const admin = session.account.role === "Admin";
  const { data, error } = useData<DashboardData>(
    admin ? "admin/dashboard" : "students/me/dashboard",
    session,
  );
  const metrics = admin
    ? [
        ["Sinh viên", data?.studentCount],
        ["Đợt lao động", data?.activityCount],
        ["Lượt đăng ký", data?.registrationCount],
        ["Lượt hoàn thành", data?.completedCount],
      ]
    : [
        ["Giờ đã công nhận", data?.totalRecognizedHours],
        ["Đợt đã đăng ký", data?.registrationCount],
        ["Đã hoàn thành", data?.completedCount],
        ["Sắp tham gia", data?.upcomingCount],
      ];
  return (
    <>
      <h1>Tổng quan</h1>
      <p>
        {admin
          ? "Quản lý các đợt lao động và theo dõi kết quả."
          : "Theo dõi lịch tham gia và số giờ đã được công nhận."}
      </p>
      <Feedback error={error} loading={!data} />
      {data && (
        <>
          <div className="stats">
            {metrics.map(([label, value]) => (
              <div className="card stat" key={label}>
                <small>{label}</small>
                <strong>{value}</strong>
              </div>
            ))}
          </div>
          <h2>{admin ? "Đợt được tạo gần đây" : "Lịch sắp tới"}</h2>
          {admin ? (
            <div className="grid">
              {data.recentActivities.map((x) => (
                <ActivityCard
                  key={x.id}
                  activity={x}
                  base="/admin/activities"
                />
              ))}
            </div>
          ) : (
            <div className="card">
              {data.upcoming.length ? (
                data.upcoming.map((x) => (
                  <p key={x.id}>
                    <Link href={"/student/activities/" + x.activityId}>
                      {x.title}
                    </Link>
                    <br />
                    <small>
                      {time(x.startAt)} · {x.location}
                    </small>
                  </p>
                ))
              ) : (
                <p>Bạn chưa có lịch sắp tham gia.</p>
              )}
              <Link className="btn" href="/student/activities">
                Tìm đợt lao động
              </Link>
            </div>
          )}
        </>
      )}
    </>
  );
}
function Profile({ session }: { session: Session }) {
  const { data, error } = useData<Student>("students/me", session);
  return (
    <>
      <h1>Hồ sơ sinh viên</h1>
      <Feedback error={error} loading={!data} />
      {data && (
        <div className="card">
          <h2>{data.fullName}</h2>
          <p>{data.studentCode}</p>
          <p>
            Lớp {data.className} · Khoa {data.faculty}
          </p>
          <strong>{data.totalRecognizedHours} giờ đã công nhận</strong>
        </div>
      )}
    </>
  );
}
function Students({ session }: { session: Session }) {
  const [page, setPage] = useState(1);
  const { data, error } = useData<Page<Student>>(
    "admin/students?page=" + page,
    session,
  );
  return (
    <>
      <div className="top">
        <h1>Sinh viên</h1>
        <Link className="btn primary" href="/admin/students/new">
          Thêm sinh viên
        </Link>
      </div>
      <Feedback error={error} loading={!data} />
      <div className="card scroll">
        <table>
          <thead>
            <tr>
              <th>Mã sinh viên</th>
              <th>Họ tên</th>
              <th>Lớp / khoa</th>
              <th>Giờ</th>
              <th />
            </tr>
          </thead>
          <tbody>
            {data?.items.map((x) => (
              <tr key={x.id}>
                <td>{x.studentCode}</td>
                <td>{x.fullName}</td>
                <td>
                  {x.className}
                  <br />
                  {x.faculty}
                </td>
                <td>{x.totalRecognizedHours}</td>
                <td>
                  <Link
                    className="btn"
                    href={"/admin/students/" + x.id + "/edit"}
                  >
                    Sửa
                  </Link>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
        {data && !data.items.length && <p>Chưa có sinh viên.</p>}
      </div>
      {data && (
        <Pagination page={page} hasMore={data.hasMore} onChange={setPage} />
      )}
    </>
  );
}
function Registrations({
  session,
  activityId,
}: {
  session: Session;
  activityId?: string;
}) {
  const [page, setPage] = useState(1),
    [failure, setFailure] = useState(""),
    [busy, setBusy] = useState(false);
  const base = "admin/activities/" + activityId + "/registrations";
  const { data, error, reload } = useData<Page<History>>(
    (activityId ? base : "students/me/registrations") + "?page=" + page,
    session,
  );
  async function update(id: string, action: string, status?: string) {
    if (
      !window.confirm(
        status
          ? "Lưu trạng thái điểm danh này?"
          : "Xác nhận công nhận đúng số giờ đã công bố?",
      )
    )
      return;
    setBusy(true);
    setFailure("");
    try {
      await api(
        base + "/" + id + "/" + action,
        session,
        status ? "PUT" : "POST",
        status ? { status } : undefined,
      );
      reload();
    } catch (error) {
      setFailure((error as Error).message);
    } finally {
      setBusy(false);
    }
  }
  return (
    <>
      <h1>{activityId ? "Điểm danh & kết quả" : "Lao động của tôi"}</h1>
      <Feedback error={error} loading={!data} />
      {failure && <p className="error" role="alert">{failure}</p>}
      <div className="card scroll">
        <table>
          <thead>
            <tr>
              <th>{activityId ? "Sinh viên" : "Đợt lao động"}</th>
              <th>Đăng ký lúc</th>
              <th>Trạng thái</th>
              <th>Điểm danh</th>
              <th>Giờ công nhận</th>
              {activityId && <th>Thao tác</th>}
            </tr>
          </thead>
          <tbody>
            {data?.items.map((x) => (
              <tr key={x.id}>
                <td>
                  {activityId ? (
                    <>
                      {x.studentCode}
                      <br />
                      {x.fullName}
                      <br />
                      {x.className}
                    </>
                  ) : (
                    <>
                      <Link href={"/student/activities/" + x.activityId}>
                        {x.title}
                      </Link>
                      <br />
                      <small>
                        {time(x.startAt)}
                        <br />
                        {x.location}
                      </small>
                    </>
                  )}
                </td>
                <td>{time(x.registeredAt)}</td>
                <td>{labels[x.status]}</td>
                <td>
                  {x.attendance ? labels[x.attendance] : "Chưa điểm danh"}
                </td>
                <td>{x.recognizedHours ?? "Chưa công nhận"}</td>
                {activityId && (
                  <td>
                    <div className="row">
                      <Button
                        variant="outline"
                        disabled={busy || x.status === "Completed"}
                        onClick={() => update(x.id, "attendance", "Present")}
                      >
                        Có mặt
                      </Button>
                      <Button
                        variant="outline"
                        disabled={busy || x.status === "Completed"}
                        onClick={() => update(x.id, "attendance", "Absent")}
                      >
                        Vắng
                      </Button>
                      <Button
                        disabled={
                          busy ||
                          x.attendance !== "Present" ||
                          x.status === "Completed"
                        }
                        onClick={() => update(x.id, "confirm")}
                      >
                        Công nhận giờ
                      </Button>
                    </div>
                  </td>
                )}
              </tr>
            ))}
          </tbody>
        </table>
        {data && !data.items.length && <p>Chưa có đăng ký.</p>}
      </div>
      {data && (
        <Pagination page={page} hasMore={data.hasMore} onChange={setPage} />
      )}
    </>
  );
}
function Editor({
  session,
  kind,
  id,
}: {
  session: Session;
  kind: "activities" | "students";
  id: string;
}) {
  const creating = id === "new";
  const endpoint = "admin/" + kind + (creating ? "" : "/" + id);
  const { data, error } = useData<Record<string, string | number>>(
    creating ? "auth/me" : endpoint,
    session,
  );
  const [failure, setFailure] = useState(""),
    [busy, setBusy] = useState(false);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({});
  const maximumLengths: Record<string, number> = {
    studentCode: 40, username: 100, initialPassword: 256, fullName: 150,
    className: 100, faculty: 120, title: 200, description: 4000, location: 300,
  };
  const router = useRouter();
  const fields =
    kind === "students"
      ? [
          ...(creating
            ? [
                ["studentCode", "Mã sinh viên"],
                ["username", "Tên đăng nhập"],
                ["initialPassword", "Mật khẩu ban đầu"],
              ]
            : []),
          ["fullName", "Họ tên"],
          ["className", "Lớp"],
          ["faculty", "Khoa"],
        ]
      : [
          ["title", "Tên công việc"],
          ["description", "Mô tả công việc"],
          ["location", "Địa điểm"],
          ["startAt", "Bắt đầu"],
          ["endAt", "Kết thúc"],
          ["capacity", "Sức chứa"],
          ["creditHours", "Giờ công nhận"],
        ];
  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setBusy(true);
    setFailure("");
    setFieldErrors({});
    const values: Record<string, string | number> = Object.fromEntries(
      new FormData(event.currentTarget),
    ) as Record<string, string>;
    try {
      if (kind === "activities") {
        values.capacity = Number(values.capacity);
        values.creditHours = Number(values.creditHours);
        const start = new Date(String(values.startAt) + "+07:00");
        const end = new Date(String(values.endAt) + "+07:00");
        if (!Number.isFinite(start.getTime()) || !Number.isFinite(end.getTime()))
          throw new Error("Vui lòng nhập ngày và giờ hợp lệ.");
        values.startAt = start.toISOString();
        values.endAt = end.toISOString();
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
      <h1>
        {creating ? "Thêm mới" : "Cập nhật"}{" "}
        {kind === "students" ? "sinh viên" : "đợt lao động"}
      </h1>
      <Feedback error={error} loading={!data} />
      {data && (
        <form className="card" onSubmit={submit}>
          {fields.map(([name, label]) => {
            const date = name.endsWith("At");
            const numeric = name === "capacity" || name === "creditHours";
            let value = creating ? "" : String(data[name] ?? "");
            if (date && value)
              value = new Date(new Date(value).getTime() + 7 * 3600000)
                .toISOString()
                .slice(0, 16);
            return (
              <label key={name}>
                {label}
                {date && " (giờ Việt Nam)"}
                {name === "description" ? (
                  <textarea
                    id={name}
                    name={name}
                    required
                    maxLength={4000}
                    defaultValue={value}
                    aria-invalid={Boolean(fieldErrors[name]?.length)}
                    aria-describedby={fieldErrors[name]?.length ? name + "-error" : undefined}
                  />
                ) : (
                  <input
                    id={name}
                    name={name}
                    required
                    defaultValue={value}
                    type={
                      date
                        ? "datetime-local"
                        : numeric
                          ? "number"
                          : name === "initialPassword"
                            ? "password"
                            : "text"
                    }
                    min={name === "capacity" ? 1 : numeric ? 0.01 : undefined}
                    max={date ? "2099-12-31T23:59" : undefined}
                    step={
                      name === "creditHours"
                        ? "0.01"
                        : numeric
                          ? "1"
                          : undefined
                    }
                    minLength={name === "initialPassword" ? 12 : 1}
                    maxLength={maximumLengths[name]}
                    aria-invalid={Boolean(fieldErrors[name]?.length)}
                    aria-describedby={fieldErrors[name]?.length ? name + "-error" : undefined}
                  />
                )}
                {fieldErrors[name]?.length > 0 && (
                  <span id={name + "-error"} className="error">
                    {fieldErrors[name].join(" ")}
                  </span>
                )}
              </label>
            );
          })}
          {failure && (
            <p className="error" role="alert">
              {failure}
            </p>
          )}
          <Button disabled={busy}>
            {busy ? "Đang lưu…" : "Lưu thông tin"}
          </Button>
        </form>
      )}
    </>
  );
}
function ChatPanel({ session }: { session: Session }) {
  const [conversationPage, setConversationPage] = useState(1);
  const [historyPage, setHistoryPage] = useState(1);
  const { data: status, error: statusError } = useData<{ configured: boolean }>(
    "ai/status",
    session,
  );
  const {
    data: conversations,
    error,
    reload,
  } = useData<Page<{ id: string; createdAt: string }>>(
    "ai/conversations?page=" + conversationPage,
    session,
  );
  const [selected, setSelected] = useState(""),
    [failure, setFailure] = useState(""),
    [busy, setBusy] = useState(false),
    [message, setMessage] = useState("");
  const { data: history, error: historyError, reload: refresh } = useData<Page<Chat>>(
    selected
      ? "ai/conversations/" + selected + "/messages?page=" + historyPage
      : null,
    session,
  );
  async function create() {
    try {
      const item = await api<{ id: string }>(
        "ai/conversations",
        session,
        "POST",
      );
      setSelected(item.id);
      setConversationPage(1);
      setHistoryPage(1);
      reload();
    } catch (error) {
      setFailure((error as Error).message);
    }
  }
  async function send(event: FormEvent) {
    event.preventDefault();
    if (!selected) return;
    setBusy(true);
    setFailure("");
    try {
      await api("ai/conversations/" + selected + "/messages", session, "POST", {
        message,
      });
      setMessage("");
      setHistoryPage(1);
      refresh();
    } catch (error) {
      setFailure((error as Error).message);
      refresh();
    } finally {
      setBusy(false);
    }
  }
  async function action(id: string, name: string) {
    setBusy(true);
    setFailure("");
    try {
      await api("ai/actions/" + id + "/" + name, session, "POST");
      refresh();
    } catch (error) {
      setFailure((error as Error).message);
    } finally {
      setBusy(false);
    }
  }
  return (
    <>
      <h1>Trợ lý AI</h1>
      <p>Tra cứu đợt lao động, lịch cá nhân và quy trình DEMO.</p>
      <Feedback error={error || statusError} loading={!status} />
      {status && !status.configured && (
        <p className="error">
          Trợ lý AI chưa được cấu hình. Bạn vẫn có thể đăng ký ở trang Đợt lao
          động.
        </p>
      )}
      <div className="row">
        <select
          aria-label="Hội thoại"
          style={{ width: "auto" }}
          value={selected}
          disabled={busy}
          onChange={(e) => { setSelected(e.target.value); setHistoryPage(1); }}
        >
          <option value="">Chọn hội thoại</option>
          {conversations?.items.map((x) => (
            <option key={x.id} value={x.id}>
              {time(x.createdAt)}
            </option>
          ))}
        </select>
        <Button variant="outline" disabled={busy} onClick={create}>
          Hội thoại mới
        </Button>
      </div>
      {conversations && (conversations.hasMore || conversationPage > 1) && (
        <section aria-label="Phân trang hội thoại">
          <p>Danh sách hội thoại</p>
          <Pagination page={conversationPage} hasMore={conversations.hasMore} onChange={(page) => {
            setConversationPage(page); setSelected(""); setHistoryPage(1);
          }}/>
        </section>
      )}
      {failure && (
        <p role="alert" className="error">
          {failure}
        </p>
      )}
      {selected && <Feedback error={historyError} loading={!history}/>}
      {selected &&
        history?.items
          .slice()
          .reverse()
          .map((turn) => (
            <article className="card" key={turn.messageId}>
              <p>
                <strong>Bạn</strong>
              </p>
              <p className="message">{turn.question}</p>
              <hr />
              <p className="message">
                {turn.answer ??
                  (turn.errorCode
                    ? "Tin nhắn gặp lỗi. Vui lòng thử lại."
                    : "Đang xử lý…")}
              </p>
              {turn.cardsJson && <VerifiedCards json={turn.cardsJson} />}
              {turn.citations?.map((source) => (
                <p key={source.chunkId}>
                  <small>
                    {source.isDemo ? "DEMO · " : ""}
                    {source.title} · {source.section} · v{source.version}
                  </small>
                </p>
              ))}
              {turn.pendingAction && (
                <div className="card">
                  <h2>{turn.pendingAction.activity.title}</h2>
                  <p>
                    {time(turn.pendingAction.activity.startAt)} –{" "}
                    {time(turn.pendingAction.activity.endAt)}
                    <br />
                    {turn.pendingAction.activity.location} ·{" "}
                    {turn.pendingAction.activity.creditHours} giờ
                  </p>
                  <small>
                    {labels[turn.pendingAction.state]} · hạn{" "}
                    {time(turn.pendingAction.expiresAt)}
                  </small>
                  {turn.pendingAction.state === "Pending" && (
                    <div className="row">
                      <Button
                        disabled={busy}
                        onClick={() =>
                          action(turn.pendingAction!.id, "confirm")
                        }
                      >
                        Xác nhận đăng ký
                      </Button>
                      <Button
                        disabled={busy}
                        variant="outline"
                        onClick={() =>
                          action(turn.pendingAction!.id, "decline")
                        }
                      >
                        Từ chối
                      </Button>
                    </div>
                  )}
                </div>
              )}
            </article>
          ))}
      {selected && history && (history.hasMore || historyPage > 1) && (
        <section aria-label="Phân trang tin nhắn">
          <p>Lịch sử tin nhắn</p>
          <Pagination page={historyPage} hasMore={history.hasMore} onChange={setHistoryPage}/>
        </section>
      )}
      {selected && (
        <form className="filter" onSubmit={send}>
          <input
            aria-label="Câu hỏi"
            value={message}
            onChange={(e) => setMessage(e.target.value)}
            required
            maxLength={4000}
            placeholder="Nhập câu hỏi…"
          />
          <Button disabled={busy || !status?.configured}>
            {busy ? "Đang trả lời…" : "Gửi"}
          </Button>
        </form>
      )}
    </>
  );
}
function VerifiedCards({ json }: { json: string }) {
  let cards: { kind: string; data: Record<string, unknown> }[];
  try {
    cards = JSON.parse(json);
  } catch {
    return <p>Không đọc được thẻ dữ liệu.</p>;
  }
  return (
    <>
      {cards.map((card, index) =>
        card.kind === "hours" ? (
          <p key={index}>
            <strong>{String(card.data.totalRecognizedHours)} giờ</strong> ·{" "}
            {String(card.data.completedCount)} đợt hoàn thành
          </p>
        ) : (
          <div key={index}>
            {(
              (card.data.items as Record<string, unknown>[] | undefined) ?? [
                card.data,
              ]
            ).map((item, i) => (
              <p key={i}>
                <Link
                  href={
                    "/student/activities/" + String(item.id ?? item.activityId)
                  }
                >
                  {String(item.title ?? "Đợt lao động")}
                </Link>
                {item.startAt ? (
                  <>
                    <br />
                    <small>{time(String(item.startAt))}</small>
                  </>
                ) : null}
                {item.remainingSlots !== undefined && (
                  <>
                    <br />
                    {String(item.remainingSlots)} chỗ còn lại
                  </>
                )}
                {item.status ? (
                  <>
                    <br />
                    {labels[String(item.status)] ?? String(item.status)}
                  </>
                ) : null}
              </p>
            ))}
          </div>
        ),
      )}
    </>
  );
}
