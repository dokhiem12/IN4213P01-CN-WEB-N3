import { fillDateTime } from "./date-time";
import { expect, test, type Page } from "@playwright/test";
import { openSection } from "./open-section";

// Real HTTP API, real PostgreSQL and real JWT. Only business time and AI provider
// are controlled by the test-only backend harness. No API routes are mocked here.
const apiUrl = process.env.WORKFLOW_API_URL!;
const demoPassword = process.env.WORKFLOW_DEMO_PASSWORD!;
const suffix = Date.now().toString(36);
const student = { studentCode: "E2E" + suffix.toUpperCase(), username: "e2e." + suffix,
  initialPassword: "Generated-E2E-password-" + suffix, fullName: "Sinh viên E2E DEMO", faculty: "Khoa DEMO", className: "TEST" };

async function login(page: Page, username: string, password = demoPassword) {
  await page.goto("/login");
  await page.getByLabel("Tên đăng nhập").fill(username);
  await page.getByLabel("Mật khẩu", { exact: true }).fill(password);
  const pending = page.waitForResponse(response => response.url().endsWith("/api/auth/login") && response.request().method() === "POST");
  await page.getByRole("button", { name: "Đăng nhập", exact: true }).click();
  const response = await pending;
  expect(response.status()).toBe(200);
  const session = await response.json();
  await expect(page.getByRole("heading", { name: "Tổng quan", exact: true })).toBeVisible();
  return session.accessToken as string;
}
async function navigate(page: Page, name: string) {
  await openSection(page, name);
}
async function fill(page: Page, values: Record<string, string>) {
  for (const [name, value] of Object.entries(values)) {
    if (["startAt", "endAt", "registrationDeadline"].includes(name)) await fillDateTime(page, name, value);
    // Faculty comes before class: the class list depends on the chosen faculty.
    else if (["faculty", "className", "eligibleFaculty", "eligibleClassName"].includes(name))
      await page.locator("#" + name).selectOption(value);
    else await page.locator("#" + name).fill(value);
  }
}
function bearer(token: string) { return { Authorization: "Bearer " + token }; }

test("Admin reviews a participant, student reads it on mobile and sends a separate suggestion", async ({ page }) => {
  const admin = await page.context().newPage();
  admin.on("dialog", dialog => dialog.accept());
  await login(admin, "admin");
  await navigate(admin, "Đợt lao động");
  await admin.getByRole("link", { name: "Vệ sinh khu vực chung", exact: true }).click();
  await admin.getByRole("link", { name: "Điểm danh & kết quả", exact: true }).click();
  const row = admin.getByRole("row").filter({ hasText: "DEMO001" });
  await row.getByRole("button", { name: "Đánh giá", exact: true }).click();
  const dialog = admin.getByRole("dialog", { name: "Đánh giá sinh viên" });
  await expect(dialog).toContainText("DEMO001");
  await dialog.getByRole("button", { name: "Gửi đánh giá" }).click();
  await expect(dialog.getByRole("alert")).toContainText("chọn số sao");
  await dialog.getByRole("radio", { name: "4 sao" }).check();
  await dialog.getByRole("textbox").fill("Chủ động hỗ trợ nhóm DEMO");
  await dialog.getByRole("button", { name: "Gửi đánh giá" }).click();
  await expect(row).toContainText("Chủ động hỗ trợ nhóm DEMO");
  await expect(row.getByRole("button", { name: "Đánh giá", exact: true })).toHaveCount(0);

  await page.setViewportSize({ width: 360, height: 800 });
  await login(page, "sinhvien1");
  await navigate(page, "Lao động của tôi");
  const result = page.getByRole("row").filter({ hasText: "Vệ sinh khu vực chung" });
  await expect(result).toContainText("Chủ động hỗ trợ nhóm DEMO");
  await expect(result).toContainText("4/5");
  await expect(page.getByRole("button", { name: "Đánh giá", exact: true })).toHaveCount(0);
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1)).toBe(true);
  await navigate(page, "Góp ý & phản hồi");
  await page.getByLabel("Nội dung góp ý").fill("Bổ sung hướng dẫn DEMO");
  await page.getByRole("button", { name: "Gửi góp ý" }).click();
  await expect(page.getByText("Bổ sung hướng dẫn DEMO")).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1)).toBe(true);

  await navigate(admin, "Góp ý & phản hồi");
  await admin.getByLabel("Trạng thái phản hồi").selectOption("false");
  const suggestion = admin.getByRole("article").filter({ hasText: "Bổ sung hướng dẫn DEMO" });
  await suggestion.getByRole("button", { name: "Phản hồi" }).click();
  await suggestion.getByLabel("Nội dung phản hồi").fill("Cảm ơn góp ý DEMO");
  await suggestion.getByRole("button", { name: "Gửi phản hồi" }).click();
  await expect(admin.getByText("Đã gửi phản hồi cho sinh viên.")).toBeVisible();
  await expect(suggestion).toHaveCount(0);
  await page.getByLabel("Trạng thái phản hồi").selectOption("true");
  await expect(page.getByText("Cảm ơn góp ý DEMO")).toBeVisible();
  await expect(page.getByText("Chủ động hỗ trợ nhóm DEMO")).toHaveCount(0);
});

test("Admin usage screen aggregates seeded TEST metadata through real HTTP and PostgreSQL", async ({ page }) => {
  await login(page, "admin");
  await navigate(page, "Thống kê AI");
  await expect(page.getByRole("button", { name: "Xem thống kê", exact: true })).toBeEnabled();
  await page.getByLabel("Từ ngày", { exact: true }).fill("2030-01-01");
  await page.getByLabel("Đến ngày", { exact: true }).fill("2030-01-01");
  const pending = page.waitForResponse(response => response.url().includes("/api/admin/ai/usage?") && response.request().method() === "GET");
  await page.getByRole("button", { name: "Xem thống kê", exact: true }).click();
  const response = await pending;
  expect(response.ok()).toBeTruthy();
  const data = await response.json();
  expect(data.totals).toEqual({ requestCount: 3, successfulRequests: 2, failedRequests: 1,
    inputTokens: 120, outputTokens: 25, inputReportedRequests: 1, outputReportedRequests: 1 });
  await expect(page.locator(".stat").filter({ hasText: "Lượt gọi đã ghi nhận" }).locator("strong")).toHaveText("3");
  const chat = page.getByRole("row").filter({ hasText: "TEST REPORT DEMO" });
  await expect(chat).toContainText("120");
  await expect(chat).toContainText("Có số liệu: 1/2 lượt");
  const moderation = page.getByRole("row").filter({ hasText: "TEST MODERATION DEMO" });
  await expect(moderation.getByText("Chưa có số liệu", { exact: true })).toHaveCount(2);
});

test("Real API: assign a roster and notify the registered student when the organizer cancels", async ({ page, request }) => {
  page.on("dialog", dialog => dialog.accept());
  await login(page, "admin");
  await navigate(page, "Đợt lao động");
  await page.getByRole("link", { name: "Tạo đợt lao động", exact: true }).click();
  const title = "Lao động theo lớp DEMO " + suffix;
  await fill(page, {
    title, description: "Đợt theo danh sách DEMO.", location: "Khu A DEMO",
    startAt: "2030-01-09T08:00", endAt: "2030-01-09T10:00",
    capacity: "2", creditSessions: "2", eligibleFaculty: "CNTT (DEMO)", eligibleClassName: "DEMO01",
  });
  await page.getByLabel("Cách nhận danh sách").selectOption("Assigned");
  await page.getByRole("button", { name: "Lưu thông tin", exact: true }).click();
  await page.getByRole("link", { name: title, exact: true }).click();
  await expect(page.getByRole("heading", { name: title, level: 1 })).toBeVisible();
  const activityId = new URL(page.url()).pathname.split("/").at(-1)!;
  await page.getByRole("button", { name: "Mở đăng ký", exact: true }).click();
  await page.getByLabel("Danh sách mã sinh viên").fill("demo002\nMAKHONGTONTAI");
  await page.getByRole("button", { name: "Gán danh sách", exact: true }).click();
  await expect(page.getByText("1 đã gán · 1 cần kiểm tra", { exact: true })).toBeVisible();
  await expect(page.getByText("Không tìm thấy sinh viên theo mã này.")).toBeVisible();
  await expect(page.getByText("1 / 2", { exact: true })).toBeVisible();

  const studentPage = await page.context().newPage();
  const student = await login(studentPage, "demo.student.b");
  const attempt = await request.post(apiUrl + "/api/admin/activities/" + activityId + "/registrations/assign",
    { headers: bearer(student), data: { studentCodes: ["DEMO001"] } });
  expect(attempt.status()).toBe(403);
  await navigate(studentPage, "Lao động của tôi");
  await expect(studentPage.getByRole("row").filter({ hasText: title })).toContainText("Cán bộ gán");
  await studentPage.getByRole("link", { name: title, exact: true }).click();
  await expect(studentPage.getByRole("button", { name: "Nhận theo danh sách", exact: true })).toBeDisabled();

  await page.getByText("Hủy cả đợt lao động", { exact: true }).click();
  const reason = "Địa điểm cần sửa chữa DEMO.";
  await page.getByLabel("Lý do hủy đợt").fill(reason);
  await page.getByRole("button", { name: "Xác nhận hủy đợt", exact: true }).click();
  await expect(page.getByText(reason, { exact: true })).toBeVisible();
  await expect(page.getByText("2 / 2", { exact: true })).toBeVisible();

  await navigate(studentPage, "Tổng quan");
  const notice = studentPage.getByRole("region", { name: "Thông báo hủy đợt" });
  await expect(notice).toContainText(title);
  await expect(notice).toContainText(reason);
  await navigate(studentPage, "Lao động của tôi");
  const registration = studentPage.getByRole("row").filter({ hasText: title });
  await expect(registration).toContainText("Đã hủy");
  await expect(registration).toContainText(reason);
});

test("Real API: manage an activity, cancel and re-register, record visits and recognize a partial result once", async ({ page, request }) => {
  page.on("dialog", dialog => dialog.accept());
  const adminToken = await login(page, "admin");
  await navigate(page, "Sinh viên");
  await page.getByRole("link", { name: "Thêm sinh viên", exact: true }).click();
  await fill(page, student);
  await page.getByRole("button", { name: "Lưu thông tin", exact: true }).click();
  let row = page.getByRole("row").filter({ hasText: student.studentCode });
  await expect(row).toContainText(student.fullName);
  await row.getByRole("link", { name: "Sửa", exact: true }).click();
  await expect(page.locator("#studentCode")).toHaveCount(0);
  await fill(page, { fullName: "Sinh viên cập nhật E2E DEMO", className: "TEST2" });
  await page.getByRole("button", { name: "Lưu thông tin", exact: true }).click();
  row = page.getByRole("row").filter({ hasText: student.studentCode });
  await expect(row).toContainText("Sinh viên cập nhật E2E DEMO");

  await page.getByRole("link", { name: "Thêm sinh viên", exact: true }).click();
  await fill(page, { ...student, studentCode: "ALT" + suffix.toUpperCase() });
  await page.getByRole("button", { name: "Lưu thông tin", exact: true }).click();
  await expect(page.getByRole("alert").filter({ hasText: "Tên đăng nhập" })).toBeVisible();
  await expect(page.locator("#fullName")).toHaveValue(student.fullName);

  const title = "Lao động E2E DEMO " + suffix;
  await navigate(page, "Đợt lao động");
  await page.getByRole("link", { name: "Tạo đợt lao động", exact: true }).click();
  await fill(page, { title, description: "Công việc kiểm thử E2E DEMO", location: "Khu A DEMO",
    startAt: "2030-01-05T08:00", endAt: "2030-01-05T07:00", registrationDeadline: "2030-01-05T07:30",
    creditSessions: "3", capacity: "1" });
  await page.getByRole("button", { name: "Lưu thông tin", exact: true }).click();
  await expect(page.locator("#endAt-error")).toBeVisible();
  await expect(page.locator("#title")).toHaveValue(title);
  await fillDateTime(page, "endAt", "2030-01-05T11:00");
  await page.getByRole("button", { name: "Lưu thông tin", exact: true }).click();
  await page.getByRole("link", { name: title, exact: true }).click();
  await expect(page.getByRole("heading", { name: title, exact: true, level: 1 })).toBeVisible();
  await expect(page.getByText("Bản nháp", { exact: true })).toBeVisible();
  await expect(page.getByText(/^Hạn đăng ký /)).toBeVisible();
  const activityId = new URL(page.url()).pathname.split("/").at(-1)!;
  await page.getByRole("link", { name: "Sửa thông tin", exact: true }).click();
  await page.locator("#location").fill("Khu B cập nhật DEMO");
  await page.getByRole("button", { name: "Lưu thông tin", exact: true }).click();
  await page.getByRole("link", { name: title, exact: true }).click();
  await expect(page.getByText("Khu B cập nhật DEMO", { exact: false })).toBeVisible();

  const studentPage = await page.context().newPage();
  studentPage.on("dialog", dialog => dialog.accept());
  const studentToken = await login(studentPage, student.username, student.initialPassword);
  await navigate(studentPage, "Hồ sơ");
  await expect(studentPage.getByText("Sinh viên cập nhật E2E DEMO", { exact: true })).toBeVisible();
  await expect(studentPage.getByText("0 buổi đã công nhận", { exact: true })).toBeVisible();
  const hiddenDraft = await request.get(apiUrl + "/api/activities/" + activityId, { headers: bearer(studentToken) });
  expect(hiddenDraft.status()).toBe(404);

  await navigate(page, "Đợt lao động");
  await page.getByRole("link", { name: title, exact: true }).click();
  await page.getByRole("button", { name: "Mở đăng ký", exact: true }).click();
  await expect(page.getByText("Đang mở", { exact: true })).toBeVisible();
  await navigate(studentPage, "Đợt lao động");
  await studentPage.getByRole("link", { name: title, exact: true }).click();
  await studentPage.getByRole("button", { name: "Đăng ký tham gia", exact: true }).click();
  await expect(studentPage.getByRole("button", { name: "Bạn đã đăng ký", exact: true })).toBeDisabled();
  await navigate(studentPage, "Lao động của tôi");
  await expect(studentPage.getByRole("columnheader", { name: "Đăng ký lúc", exact: true })).toBeVisible();
  const booking = studentPage.getByRole("row").filter({ hasText: title });
  await expect(booking).toContainText("Chưa công nhận");
  await booking.getByRole("button", { name: "Tự hủy", exact: true }).click();
  await expect(studentPage.getByRole("status").filter({ hasText: "Đã hủy đăng ký và trả suất" })).toBeVisible();
  await expect(booking).toContainText("Đã hủy");
  await booking.getByRole("link", { name: title, exact: true }).click();
  await expect(studentPage.getByText("1 / 1", { exact: true })).toBeVisible();
  await studentPage.getByRole("button", { name: "Đăng ký tham gia", exact: true }).click();
  await expect(studentPage.getByRole("button", { name: "Bạn đã đăng ký", exact: true })).toBeDisabled();

  const secondStudentPage = await page.context().newPage();
  await login(secondStudentPage, "demo.student.b");
  await navigate(secondStudentPage, "Đợt lao động");
  await secondStudentPage.getByRole("link", { name: title, exact: true }).click();
  await expect(secondStudentPage.getByRole("button", { name: "Đã hết chỗ", exact: true })).toBeDisabled();

  await navigate(page, "Đợt lao động");
  await page.getByRole("link", { name: title, exact: true }).click();
  await page.getByRole("button", { name: "Đóng đăng ký", exact: true }).click();
  await expect(page.getByText("Chốt danh sách", { exact: true })).toBeVisible();
  const closed = await request.get(apiUrl + "/api/admin/activities/" + activityId, { headers: bearer(adminToken) });
  expect((await closed.json()).status).toBe("Closed");
  await page.getByRole("link", { name: "Điểm danh & kết quả", exact: true }).click();
  row = page.getByRole("row").filter({ hasText: student.studentCode, hasNotText: "Đã hủy" });
  // Before the start the organizer can only remove a participant; attendance controls appear after it.
  await expect(row.getByText("Loại khỏi đợt", { exact: true })).toBeVisible();
  await expect(row.getByRole("button", { name: "Check-in", exact: true })).toHaveCount(0);
  const roster = await request.get(apiUrl + "/api/admin/activities/" + activityId + "/registrations", { headers: bearer(adminToken) });
  const registrationId = (await roster.json()).items
    .find((x: { studentCode: string; status: string }) => x.studentCode === student.studentCode && x.status !== "Cancelled").id;
  const visitTooEarly = await request.put(apiUrl + "/api/admin/activities/" + activityId + "/registrations/" + registrationId + "/attendance/visit",
    { headers: bearer(adminToken), data: { kind: "CheckIn" } });
  expect((await visitTooEarly.json()).code).toBe("ACTIVITY_NOT_STARTED");
  const advance = await request.post(apiUrl + "/api/__tests/clock", { headers: bearer(adminToken), data: { now: "2030-01-05T01:30:00Z" } });
  expect(advance.ok()).toBeTruthy();
  // Re-open the page so it picks up the new business time.
  await page.getByRole("link", { name: "Về chi tiết đợt lao động" }).click();
  await page.getByRole("link", { name: "Điểm danh & kết quả", exact: true }).click();
  await expect(row.getByRole("button", { name: "Check-out", exact: true })).toBeVisible();
  await expect(row.getByText("Loại khỏi đợt", { exact: true })).toHaveCount(0);
  await row.getByRole("button", { name: "Check-in", exact: true }).click();
  await expect(row.getByText("Có mặt", { exact: true })).toBeVisible();
  await expect(row.getByText(/^Check-in /)).toBeVisible();
  const beforeResult = await request.get(apiUrl + "/api/students/me", { headers: bearer(studentToken) });
  expect((await beforeResult.json()).totalRecognizedSessions).toBe(0);
  await row.getByRole("button", { name: "Công nhận kết quả", exact: true }).click();
  await expect(page.getByRole("alert").filter({ hasText: "chưa kết thúc" })).toBeVisible();
  const finish = await request.post(apiUrl + "/api/__tests/clock", { headers: bearer(adminToken), data: { now: "2030-01-05T04:01:00Z" } });
  expect(finish.ok()).toBeTruthy();
  await row.getByRole("button", { name: "Check-out", exact: true }).click();
  await expect(row.getByText(/^Check-out /)).toBeVisible();
  const saved = await request.get(apiUrl + "/api/admin/activities/" + activityId + "/registrations", { headers: bearer(adminToken) });
  const registration = (await saved.json()).items.find((item: { studentCode: string; status: string }) =>
    item.studentCode === student.studentCode && item.status === "Registered");
  await row.getByText("Công nhận một phần hoặc 0 buổi", { exact: true }).click();
  await row.getByLabel("Số buổi được công nhận").fill("0.5");
  await row.getByLabel("Lý do", { exact: true }).fill("Kiểm tra trực tiếp phần việc DEMO.");
  await row.getByRole("button", { name: "Lưu kết quả", exact: true }).click();
  await expect(row.getByRole("cell", { name: "Hoàn thành", exact: true })).toBeVisible();
  await expect(row.getByText("0,5 buổi", { exact: true })).toBeVisible();
  await expect(row.getByRole("button", { name: "Công nhận kết quả", exact: true })).toBeDisabled();
  const repeated = await request.post(apiUrl + "/api/admin/activities/" + activityId + "/registrations/" + registration.id + "/confirm", { headers: bearer(adminToken) });
  expect(repeated.ok()).toBeTruthy();
  await navigate(page, "Đợt lao động");
  await page.getByRole("link", { name: title, exact: true }).click();
  await page.getByRole("button", { name: "Hoàn tất đợt", exact: true }).click();
  await expect(page.getByText("Hoàn thành", { exact: true })).toBeVisible();

  await navigate(studentPage, "Hồ sơ");
  await expect(studentPage.getByText("0,5 buổi đã công nhận", { exact: true })).toBeVisible();
  await navigate(studentPage, "Tổng quan");
  await expect(studentPage.locator(".stat").filter({ hasText: "Buổi đã công nhận" }).locator("strong")).toHaveText("0,5");
  await navigate(studentPage, "Lao động của tôi");
  await expect(studentPage.getByRole("row").filter({ hasText: title, hasNotText: "Đã hủy" })).toContainText("Hoàn thành");
});

test("Real API with scripted AI provider: pending card requires confirmation and retry stays idempotent", async ({ page, request }) => {
  const token = await login(page, "demo.student.b");
  const activityId = process.env.WORKFLOW_AI_ACTIVITY_ID!;
  const historyUrl = apiUrl + "/api/students/me/registrations";
  await navigate(page, "Trợ lý AI");
  await page.getByRole("button", { name: "Hội thoại mới", exact: true }).click();
  await page.getByLabel("Câu hỏi", { exact: true }).fill("Đăng ký đợt TEST AI DEMO đã chọn.");
  const pending = page.waitForResponse(response => response.url().endsWith("/messages") && response.request().method() === "POST");
  await page.getByRole("button", { name: "Gửi", exact: true }).click();
  const response = await pending;
  const answer = await response.json();
  expect(response.ok(), `Chat API returned ${response.status()} (${answer.code ?? "no error code"})`).toBeTruthy();
  expect(answer.pendingAction?.activity.creditSessions).toBe(2);
  const actionId = answer.pendingAction.id;
  expect(answer.pendingAction.activity.id).toBe(activityId);
  const before = await request.get(historyUrl, { headers: bearer(token) });
  expect((await before.json()).items.filter((item: { activityId: string }) => item.activityId === activityId)).toHaveLength(0);
  const adminSession = await request.post(apiUrl + "/api/auth/login", { data: { username: "admin", password: demoPassword } });
  expect(adminSession.ok()).toBeTruthy();
  const adminToken = (await adminSession.json()).accessToken;
  const closed = await request.post(apiUrl + "/api/admin/activities/" + activityId + "/close", { headers: bearer(adminToken) });
  expect(closed.ok()).toBeTruthy();
  await page.getByRole("button", { name: "Xác nhận đăng ký", exact: true }).click();
  await expect(page.getByRole("alert").filter({ hasText: "không nhận đăng ký" })).toBeVisible();
  const stillEmpty = await request.get(historyUrl, { headers: bearer(token) });
  expect((await stillEmpty.json()).items.filter((item: { activityId: string }) => item.activityId === activityId)).toHaveLength(0);
  const reopened = await request.post(apiUrl + "/api/admin/activities/" + activityId + "/open", { headers: bearer(adminToken) });
  expect(reopened.ok()).toBeTruthy();
  await page.getByRole("button", { name: "Xác nhận đăng ký", exact: true }).click();
  await expect(page.getByRole("button", { name: "Xác nhận đăng ký", exact: true })).toHaveCount(0);
  await expect(page.getByText(/Đã xác nhận/)).toBeVisible();
  const repeated = await request.post(apiUrl + "/api/ai/actions/" + actionId + "/confirm", { headers: bearer(token) });
  expect(repeated.ok()).toBeTruthy();
  const after = await request.get(historyUrl, { headers: bearer(token) });
  expect((await after.json()).items.filter((item: { activityId: string }) => item.activityId === activityId)).toHaveLength(1);
  const profile = await request.get(apiUrl + "/api/students/me", { headers: bearer(token) });
  expect((await profile.json()).totalRecognizedSessions).toBe(0);

  const history = await request.get(apiUrl + "/api/ai/conversations/" + answer.conversationId + "/messages", { headers: bearer(token) });
  expect(history.ok()).toBeTruthy();
  expect((await history.json()).items).toContainEqual(expect.objectContaining({
    messageId: answer.messageId,
    question: "Đăng ký đợt TEST AI DEMO đã chọn.",
    answer: answer.answer,
  }));
});

test("Real API recommendation fallback leads to details and requires confirmation to register", async ({ page, request }) => {
  const adminLogin = await request.post(apiUrl + "/api/auth/login", { data: { username: "admin", password: demoPassword } });
  expect(adminLogin.ok()).toBeTruthy();
  const admin = (await adminLogin.json()).accessToken;
  const created = await request.post(apiUrl + "/api/admin/activities", { headers: bearer(admin), data: {
    title: "Gợi ý E2E DEMO " + suffix, description: "Chăm sóc cây xanh DEMO", location: "Khu B DEMO",
    startAt: "2030-01-20T01:00:00Z", endAt: "2030-01-20T03:00:00Z", creditSessions: 2, capacity: 1,
  } });
  expect(created.ok()).toBeTruthy();
  const activity = await created.json();
  const opened = await request.post(apiUrl + "/api/admin/activities/" + activity.id + "/open", { headers: bearer(admin) });
  expect(opened.ok()).toBeTruthy();
  const token = await login(page, "sinhvien1");
  await navigate(page, "Gợi ý phù hợp");
  await fillDateTime(page, "availableFrom", "2030-01-20T08:00");
  await fillDateTime(page, "availableTo", "2030-01-20T10:00");
  await page.getByLabel("Sở thích (không bắt buộc)").fill("Cây xanh DEMO");
  const pending = page.waitForResponse(response => response.url().endsWith("/api/ai/recommendations") && response.request().method() === "POST");
  await page.getByRole("button", { name: "Tìm gợi ý", exact: true }).click();
  const response = await pending;
  expect(response.ok()).toBeTruthy();
  const result = await response.json();
  expect(result.mode).toBe("Basic"); // The scripted test provider's unrelated JSON must be rejected.
  expect(result.fallbackCode).toBe("AI_INVALID_RESPONSE");
  expect(result.recommendations.map((row: { activity: { id: string } }) => row.activity.id)).toEqual([activity.id]);
  await expect(page.getByText("Danh sách lọc cơ bản", { exact: true })).toBeVisible();
  const url = apiUrl + "/api/students/me/registrations";
  const before = await request.get(url, { headers: bearer(token) });
  expect((await before.json()).items.some((row: { activityId: string }) => row.activityId === activity.id)).toBeFalsy();
  await page.getByRole("link", { name: "Xem chi tiết và đăng ký", exact: true }).click();
  await expect(page.getByRole("heading", { name: activity.title, exact: true, level: 1 })).toBeVisible();
  page.once("dialog", dialog => dialog.dismiss());
  await page.getByRole("button", { name: "Đăng ký tham gia", exact: true }).click();
  const canceled = await request.get(url, { headers: bearer(token) });
  expect((await canceled.json()).items.some((row: { activityId: string }) => row.activityId === activity.id)).toBeFalsy();
  page.once("dialog", dialog => dialog.accept());
  await page.getByRole("button", { name: "Đăng ký tham gia", exact: true }).click();
  await expect(page.getByText("Đã lưu thành công.", { exact: true })).toBeVisible();
  const saved = await request.get(url, { headers: bearer(token) });
  expect((await saved.json()).items.filter((row: { activityId: string }) => row.activityId === activity.id)).toHaveLength(1);
  expect((await (await request.get(apiUrl + "/api/students/me", { headers: bearer(token) })).json()).totalRecognizedSessions).toBe(3);
});

test("Real API: work areas with a leader, late filter, rain record and its undo, then area inspection", async ({ page, request }) => {
  page.on("dialog", dialog => dialog.accept());
  const adminToken = await login(page, "admin");
  // Totals are read through the admin API: the login rate limit leaves no room for more student sign-ins in this run.
  const studentId = async (code: string) => (await (await request.get(apiUrl + "/api/admin/students?search=" + code,
    { headers: bearer(adminToken) })).json()).items.find((x: { studentCode: string }) => x.studentCode === code).id as string;
  const sessionsOf = async (id: string) => (await (await request.get(apiUrl + "/api/admin/students/" + id + "/completion",
    { headers: bearer(adminToken) })).json()).totalRecognizedSessions as number;
  const setClock = async (now: string) =>
    expect((await request.post(apiUrl + "/api/__tests/clock", { headers: bearer(adminToken), data: { now } })).ok()).toBeTruthy();

  // Monday 2030-01-14, 08:00–11:00 Vietnam time.
  const title = "Lao động hiện trường DEMO " + suffix;
  const created = await request.post(apiUrl + "/api/admin/activities", { headers: bearer(adminToken), data: {
    title, description: "Kiểm thử khu vực và mưa DEMO.", location: "Khu C DEMO",
    startAt: "2030-01-14T01:00:00Z", endAt: "2030-01-14T04:00:00Z", creditSessions: 2, capacity: 5, enrollmentMode: "Assigned" } });
  expect(created.ok()).toBeTruthy();
  const activityId = (await created.json()).id as string;
  expect((await request.post(apiUrl + "/api/admin/activities/" + activityId + "/open", { headers: bearer(adminToken) })).ok()).toBeTruthy();
  const assigned = await request.post(apiUrl + "/api/admin/activities/" + activityId + "/registrations/assign",
    { headers: bearer(adminToken), data: { studentCodes: ["DEMO001", "DEMO002"] } });
  expect(assigned.ok(), await assigned.text()).toBeTruthy();
  const studentA = await studentId("DEMO001");
  const studentB = await studentId("DEMO002");
  const before = { a: await sessionsOf(studentA), b: await sessionsOf(studentB) };

  const openRoster = async () => {
    await navigate(page, "Đợt lao động");
    await page.getByLabel("Tìm tên đợt", { exact: true }).fill(title);
    await page.getByRole("button", { name: "Tìm kiếm", exact: true }).click();
    await page.getByRole("link", { name: title, exact: true }).click();
    await page.getByRole("link", { name: "Điểm danh & kết quả", exact: true }).click();
    await expect(page.getByRole("table", { name: "Danh sách điểm danh" })).toBeVisible();
  };
  const rowA = page.getByRole("row").filter({ hasText: "DEMO001" });
  const rowB = page.getByRole("row").filter({ hasText: "DEMO002" });

  // Gathering point: give both students the same area and make A its leader.
  await openRoster();
  await rowA.getByRole("checkbox").check();
  await rowB.getByRole("checkbox").check();
  await page.getByLabel(/Khu vực cho 2 sinh viên/).fill("Sân E2E DEMO");
  await page.getByRole("button", { name: "Lưu khu vực", exact: true }).click();
  await expect(rowB).toContainText("Khu vực: Sân E2E DEMO");
  await rowB.getByRole("button", { name: "Đặt phụ trách", exact: true }).click();
  await expect(rowB).toContainText("Phụ trách khu vực");
  await rowA.getByRole("button", { name: "Đặt phụ trách", exact: true }).click();
  await expect(rowA).toContainText("Phụ trách khu vực");
  await expect(rowB).not.toContainText("Phụ trách khu vực");

  // A arrives on time, B more than 15 minutes after the start.
  await setClock("2030-01-14T01:10:00Z");
  await openRoster();
  await rowA.getByRole("button", { name: "Check-in", exact: true }).click();
  await expect(rowA.getByText(/^Check-in /)).toBeVisible();
  await setClock("2030-01-14T01:20:00Z");
  await openRoster();
  await rowB.getByRole("button", { name: "Check-in", exact: true }).click();
  await expect(rowB).toContainText("Đến muộn");
  await page.getByLabel("Chỉ hiện sinh viên đến muộn").check();
  await expect(rowB).toBeVisible();
  await expect(rowA).toHaveCount(0);
  await page.getByLabel("Chỉ hiện sinh viên đến muộn").uncheck();
  await expect(rowA).toBeVisible();

  // Heavy rain credits everyone present and ends the activity early; the undo removes exactly those credits.
  await setClock("2030-01-14T01:40:00Z");
  await openRoster();
  await page.getByText("Xử lý khi trời mưa", { exact: true }).click();
  await page.getByLabel("Tình trạng").selectOption("HeavyRain");
  await page.getByRole("button", { name: "Ghi nhận", exact: true }).click();
  await expect(page.getByRole("status").filter({ hasText: "công nhận 2 sinh viên có mặt" })).toBeVisible();
  await expect(rowA).toContainText("2 buổi");
  expect(await sessionsOf(studentA)).toBe(before.a + 2);

  await page.getByRole("button", { name: "Hoàn tác ghi nhận mưa", exact: true }).click();
  await expect(page.getByRole("status").filter({ hasText: "gỡ 2 kết quả" })).toBeVisible();
  await expect(rowA).toContainText("Chưa công nhận");
  await expect(page.getByText("Xử lý khi trời mưa", { exact: true })).toBeVisible();
  expect([await sessionsOf(studentA), await sessionsOf(studentB)]).toEqual([before.a, before.b]);

  // The area is clean: inspection checks out every checked-in student of the area.
  await page.getByRole("button", { name: "Nghiệm thu “Sân E2E DEMO”", exact: true }).click();
  await expect(page.getByRole("status").filter({ hasText: "check-out 2 sinh viên" })).toBeVisible();
  await expect(rowA.getByText(/^Check-out /)).toBeVisible();
  await expect(rowB.getByText(/^Check-out /)).toBeVisible();
});

test("School issues an account, updates the student profile and verifies password recovery", async ({ page }) => {
  await login(page, "admin");
  await navigate(page, "Sinh viên");
  await expect(page.getByRole("link", { name: "Duyệt tài khoản" })).toHaveCount(0);
  const row = page.getByRole("row").filter({ hasText: "DEMO003" });
  await row.getByRole("link", { name: "Sửa", exact: true }).click();
  await expect(page.getByText("demo.student.c", { exact: true })).toBeVisible();
  await fill(page, { major: "Ngành DEMO", cohort: "K25", schoolEmail: "school@example.edu", phone: "0000000000" });
  await page.getByRole("button", { name: "Lưu thông tin" }).click();
  await expect(row).toContainText("Ngành DEMO");
  await expect(row).toContainText("K25");

  const guest = await page.context().newPage();
  await guest.setViewportSize({ width: 360, height: 800 });
  await guest.goto("/login");
  await expect(guest.getByRole("button", { name: "Đăng ký ngay" })).toHaveCount(0);
  await guest.getByRole("button", { name: "Quên mật khẩu?" }).click();
  await guest.getByRole("button", { name: "Tôi không truy cập được email trường" }).click();
  await guest.getByLabel("Mã sinh viên").fill("DEMO003");
  await guest.getByRole("button", { name: "Gửi yêu cầu hỗ trợ" }).click();
  await expect(guest.getByRole("status")).toContainText("Đã nhận yêu cầu");
  await page.getByRole("link", { name: "Khôi phục mật khẩu" }).click();
  page.once("dialog", dialog => dialog.accept());
  await row.getByRole("button", { name: "Cấp mã", exact: true }).click();
  const modal = page.getByRole("dialog", { name: "Mã khôi phục cho DEMO003" });
  const code = await modal.locator("code").innerText();
  await modal.getByRole("button", { name: "Đóng" }).click();
  const newPassword = "New-TEST-password-" + suffix;
  await guest.getByLabel("Mã khôi phục").fill(code);
  await guest.getByLabel("Mật khẩu mới", { exact: true }).fill(newPassword);
  await guest.getByLabel("Nhập lại mật khẩu mới", { exact: true }).fill(newPassword);
  await guest.getByRole("button", { name: "Đặt lại mật khẩu" }).click();
  await expect(guest.getByRole("status")).toContainText("Đặt lại mật khẩu thành công");
  await guest.getByRole("button", { name: "Đăng nhập ngay" }).click();
  await login(guest, "demo.student.c", newPassword);
  await navigate(guest, "Hồ sơ");
  await expect(guest.getByText("school@example.edu")).toBeVisible();
  await expect(guest.getByText("0000000000")).toBeVisible();
  await page.getByRole("button", { name: "Tải lại" }).click();
  await expect(row).toHaveCount(0);
});

test("Real API: class representative request, approval with class priority, then the whole school fills free slots", async ({ page, request }) => {
  page.on("dialog", dialog => dialog.accept());
  const adminToken = await login(page, "admin");
  const setClock = async (now: string) =>
    expect((await request.post(apiUrl + "/api/__tests/clock", { headers: bearer(adminToken), data: { now } })).ok()).toBeTruthy();
  // Wednesday 2030-02-06 morning is 120 hours away: past the DEMO 72-hour submit and 48-hour approval lead times.
  await setClock("2030-02-01T00:00:00Z");

  await navigate(page, "Sinh viên");
  await page.getByRole("row").filter({ hasText: "DEMO002" }).getByRole("link").first().click();
  await page.getByRole("button", { name: "Cấp quyền lớp phó", exact: true }).click();
  await expect(page.getByText("Lớp phó lao động", { exact: true })).toBeVisible();

  const representative = await page.context().newPage();
  representative.on("dialog", dialog => dialog.accept());
  await login(representative, "demo.student.b");
  await navigate(representative, "Đăng ký theo lớp");
  await representative.getByRole("link", { name: "Lập yêu cầu mới", exact: true }).click();
  const title = "Lớp DEMO01 đi lao động " + suffix;
  await representative.locator("#title").fill(title);
  await representative.locator("#preferredDate").fill("2030-02-06");
  await representative.locator("#availabilityNote").fill("Sáng thứ Tư hoặc thứ Năm DEMO");
  // The classmate list shows only code, name and class; pick a classmate and the representative.
  await representative.getByRole("checkbox", { name: /DEMO001/ }).check();
  await representative.getByRole("checkbox", { name: /DEMO002/ }).check();
  await expect(representative.getByRole("heading", { name: "Thành viên đã đồng ý (2)" })).toBeVisible();
  await representative.getByRole("button", { name: "Lưu và gửi cán bộ" }).click();
  await expect(representative.getByRole("heading", { name: title, level: 2 })).toBeVisible();
  await expect(representative.locator(".badge").filter({ hasText: "Chờ duyệt" })).toBeVisible();

  await navigate(page, "Yêu cầu theo lớp");
  await page.getByRole("link", { name: title, exact: true }).click();
  await fill(page, { location: "Khu B DEMO", creditSessions: "1", capacity: "3" });
  await page.getByLabel("Bổ sung suất trống và suất trả lại").selectOption("ClassPriorityThenSchool");
  await page.getByRole("button", { name: "Duyệt và tạo đợt", exact: true }).click();
  await expect(page.getByText("Đã tạo đợt. Ghi danh 2/2 sinh viên.", { exact: true })).toBeVisible();
  await expect(page.getByText(/ưu tiên lớp đến/)).toBeVisible();
  const activityLink = page.getByRole("link", { name: "Mở danh sách đợt đã tạo" });
  const activityId = (await activityLink.getAttribute("href"))!.split("/").at(-2)!;

  // A student of another class waits for the 12-hour class priority window, then takes a free slot.
  const outsider = { studentCode: "OUT" + suffix.toUpperCase(), fullName: "Sinh viên lớp khác DEMO", className: "TEST",
    faculty: "Khoa DEMO", username: "out." + suffix, initialPassword: "Generated-E2E-password-" + suffix };
  expect((await request.post(apiUrl + "/api/admin/students", { headers: bearer(adminToken), data: outsider })).ok()).toBeTruthy();
  const outsiderLogin = await request.post(apiUrl + "/api/auth/login",
    { data: { username: outsider.username, password: outsider.initialPassword } });
  expect(outsiderLogin.ok()).toBeTruthy();
  const outsiderToken = (await outsiderLogin.json()).accessToken as string;
  const early = await request.post(apiUrl + "/api/activities/" + activityId + "/registrations", { headers: bearer(outsiderToken) });
  expect(early.ok()).toBeFalsy();
  expect((await early.json()).code).toBe("CLASS_PRIORITY_WINDOW");
  const reserved = await (await request.get(apiUrl + "/api/activities/" + activityId, { headers: bearer(outsiderToken) })).json();
  expect(reserved.priorityClassName).toBe("DEMO01");
  expect(reserved.registrationBlockCode).toBe("CLASS_PRIORITY_WINDOW");

  await setClock("2030-02-01T12:00:00Z");
  const late = await request.post(apiUrl + "/api/activities/" + activityId + "/registrations", { headers: bearer(outsiderToken) });
  expect(late.ok()).toBeTruthy();

  await navigate(representative, "Đăng ký theo lớp");
  await representative.getByRole("link", { name: title, exact: true }).click();
  await expect(representative.locator(".badge").filter({ hasText: "Đã tạo đợt" })).toBeVisible();
  await expect(representative.getByText(/trong đó 1 người ngoài lớp/)).toBeVisible();
  await expect(representative.getByRole("row").filter({ hasText: "DEMO001" })).toContainText("Đã ghi danh");
  await expect(representative.getByText(outsider.fullName)).toHaveCount(0);
});

test("Weekly view registers a selected activity and refreshes overlaps from the real API", async ({ page, request }) => {
  const admin = await page.context().newPage();
  const headers = bearer(await login(admin, "admin"));
  const base = apiUrl + "/api/admin/activities";
  const prefix = "Lịch tuần DEMO " + suffix;
  for (const [start, end] of [["07", "09"], ["08", "10"], ["10", "11"]]) {
    const created = await request.post(base, { headers, data: {
      title: prefix + " " + start, description: "TEST DEMO", location: "Khu A DEMO", creditSessions: 2, capacity: 5,
      startAt: `2030-03-04T${start}:00:00+07:00`, endAt: `2030-03-04T${end}:00:00+07:00`,
    } });
    expect(created.ok()).toBeTruthy();
    expect((await request.post(base + "/" + (await created.json()).id + "/open", { headers })).ok()).toBeTruthy();
  }
  await login(page, "sinhvien1");
  await page.clock.setFixedTime(new Date("2030-03-03T17:30:00Z"));
  await navigate(page, "Đợt lao động");
  await page.getByLabel("Tìm tên đợt").fill(prefix);
  await page.getByRole("button", { name: "Tìm kiếm" }).click();
  await page.getByRole("button", { name: "Lịch tuần" }).click();
  await expect(page.locator(".week-summary")).toContainText("đăng ký 3 đợt");
  await page.getByRole("button", { name: "+1 đợt khác" }).click();
  await page.getByRole("dialog").getByRole("button").filter({ hasText: prefix + " 08" }).click();
  await expect(page.locator(".week-selected h3")).toHaveText(prefix + " 08");
  page.once("dialog", dialog => dialog.accept());
  await page.getByRole("button", { name: "Đăng ký đợt này" }).click();
  await expect(page.locator(".activity-week .success")).toContainText(prefix + " 08");
  await expect(page.locator(".week-event").filter({ hasText: prefix + " 07" })).toContainText("Trùng lịch");
  await expect(page.locator(".week-event").filter({ hasText: prefix + " 08" })).toContainText("Đã đăng ký");
  await expect(page.locator(".week-summary")).toContainText("đăng ký 1 đợt");
  await expect(page.locator(".week-selected h3")).toHaveText(prefix + " 10");
});

test("Real API: staff lock a student who left, the open session ends and unlocking restores access", async ({ page, request }) => {
  page.on("dialog", dialog => dialog.accept());
  const adminToken = await login(page, "admin");
  const leaver = { studentCode: "LOCK" + suffix.toUpperCase(), fullName: "Sinh viên nghỉ học DEMO", className: "TEST",
    faculty: "Khoa DEMO", username: "lock." + suffix, initialPassword: "Generated-E2E-password-" + suffix };
  expect((await request.post(apiUrl + "/api/admin/students", { headers: bearer(adminToken), data: leaver })).ok()).toBeTruthy();
  const studentPage = await page.context().newPage();
  await login(studentPage, leaver.username, leaver.initialPassword);

  await navigate(page, "Sinh viên");
  await page.getByLabel("Tìm sinh viên").fill(leaver.studentCode);
  const row = page.getByRole("row").filter({ hasText: leaver.studentCode });
  await row.getByRole("link", { name: leaver.fullName }).click();
  const panel = page.getByRole("region", { name: "Khóa tài khoản" });
  await panel.getByLabel("Lý do khóa").fill("Đã nghỉ học DEMO");
  await panel.getByRole("button", { name: "Khóa tài khoản", exact: true }).click();
  await expect(panel).toContainText("Lý do: Đã nghỉ học DEMO");

  await navigate(studentPage, "Hồ sơ");
  await expect(studentPage).toHaveURL(/\/login$/);
  await studentPage.getByLabel("Tên đăng nhập").fill(leaver.username);
  await studentPage.getByLabel("Mật khẩu", { exact: true }).fill(leaver.initialPassword);
  await studentPage.getByRole("button", { name: "Đăng nhập", exact: true }).click();
  await expect(studentPage.getByRole("alert").filter({ hasText: "Tài khoản đã bị khóa" })).toBeVisible();

  await panel.getByRole("button", { name: "Mở khóa tài khoản" }).click();
  await expect(panel.getByLabel("Lý do khóa")).toBeVisible();
  await login(studentPage, leaver.username, leaver.initialPassword);
});

test("Real API: open an activity, invite students below their target and message participants", async ({ page, request }) => {
  page.on("dialog", dialog => dialog.accept());
  const headers = bearer(await login(page, "admin"));
  const invitee = { studentCode: "NOTI" + suffix.toUpperCase(), fullName: "Sinh viên nhận tin DEMO", className: "TEST",
    faculty: "Khoa DEMO", username: "noti." + suffix, initialPassword: "Generated-E2E-password-" + suffix };
  expect((await request.post(apiUrl + "/api/admin/students", { headers, data: invitee })).ok()).toBeTruthy();
  const title = "Thông báo DEMO " + suffix;
  const create = async (name: string, day: string) => {
    const created = await request.post(apiUrl + "/api/admin/activities", { headers, data: {
      title: name, description: "TEST DEMO", location: "Khu A DEMO", creditSessions: 2, capacity: 5,
      startAt: `2030-03-${day}T07:00:00+07:00`, endAt: `2030-03-${day}T09:00:00+07:00`,
    } });
    expect(created.ok()).toBeTruthy();
    return (await created.json()).id as string;
  };

  const openActivity = async (name: string) => {
    await navigate(page, "Đợt lao động");
    await page.getByLabel("Tìm tên đợt").fill(name);
    await page.getByRole("button", { name: "Tìm kiếm" }).click();
    await page.getByRole("link", { name, exact: true }).click();
  };

  // The checkbox next to "Mở đăng ký" opens the activity and invites in one step.
  await create(title + " nhanh", "19");
  await openActivity(title + " nhanh");
  await page.getByLabel("Báo cho sinh viên phù hợp khi mở đăng ký").check();
  await page.getByRole("button", { name: "Mở đăng ký", exact: true }).click();
  await expect(page.getByRole("status").filter({ hasText: /báo cho \d+ sinh viên/ })).toBeVisible();

  const id = await create(title, "20");
  expect((await request.post(`${apiUrl}/api/admin/activities/${id}/open`, { headers })).ok()).toBeTruthy();
  await openActivity(title);
  await page.getByRole("button", { name: "Gửi thông báo", exact: true }).click();
  const dialog = page.getByRole("dialog", { name: "Gửi thông báo" });
  await dialog.getByLabel("Khoa", { exact: true }).selectOption("Khoa DEMO");
  await dialog.getByLabel("Lớp", { exact: true }).selectOption("TEST");
  await dialog.getByLabel("Chỉ gửi cho người còn thiếu buổi").check();
  await dialog.getByLabel("Lời nhắn thêm (tùy chọn)").fill("Nhớ mang găng tay");
  await dialog.getByRole("button", { name: "Xem trước" }).click();
  await expect(dialog).toContainText(/Sẽ gửi tới \d+ sinh viên/);
  await expect(dialog).toContainText("Lời nhắn: Nhớ mang găng tay");
  await dialog.getByRole("button", { name: "Gửi thông báo", exact: true }).click();
  await expect(page.getByRole("status").filter({ hasText: "Đã gửi thông báo tới" })).toBeVisible();

  // A second message within six hours is refused and the history shows the first one.
  await page.getByRole("button", { name: "Gửi thông báo", exact: true }).click();
  await expect(dialog).toContainText("Gửi tiếp được từ");
  await expect(dialog.getByRole("region", { name: "Thông báo đã gửi" })).toContainText("Lớp TEST");
  await dialog.getByRole("button", { name: "Đóng", exact: true }).click();

  const studentPage = await page.context().newPage();
  await studentPage.setViewportSize({ width: 390, height: 844 });
  await login(studentPage, invitee.username, invitee.initialPassword);
  await studentPage.getByRole("button", { name: /thông báo/i }).first().click();
  await studentPage.locator(".notification-item").filter({ hasText: `"${title}"` }).click();
  await expect(studentPage).toHaveURL(new RegExp("/student/activities/" + id));
  await expect(studentPage.getByRole("button", { name: "Đăng ký tham gia" })).toBeEnabled();
});

test("Real API: publish, edit and remove a general notice that guests and students can read", async ({ page, browser, request }) => {
  page.on("dialog", dialog => dialog.accept());
  // The expiry date depends on today, so the browser and the API must agree on the day.
  const now = "2030-04-02T03:00:00Z";
  const advance = await request.post(apiUrl + "/api/__tests/clock", { headers: bearer(await login(page, "admin")), data: { now } });
  expect(advance.ok()).toBeTruthy();
  await page.clock.setFixedTime(new Date(now));
  await login(page, "admin");
  await navigate(page, "Thông báo chung");
  const title = "Tuần thi DEMO " + suffix;
  await page.getByLabel("Tiêu đề").fill(title);
  await page.getByLabel("Nội dung ngắn").fill("Không mở đợt mới trong tuần thi DEMO.");
  await page.getByLabel("Ngày hết hạn").fill("2030-04-02");
  await page.getByLabel("Ghim lên đầu").check();
  await page.getByRole("button", { name: "Đăng thông báo" }).click();
  await expect(page.getByRole("status").filter({ hasText: "Đã đăng thông báo." })).toBeVisible();
  const row = page.getByRole("row").filter({ hasText: title });
  await expect(row).toContainText("Đang ghim");
  await expect(page.getByLabel("Tiêu đề")).toHaveValue("");

  // A browser without any session reads the notice on the homepage.
  const guestContext = await browser.newContext({ viewport: { width: 390, height: 844 } });
  const guest = await guestContext.newPage();
  await guest.goto("/");
  const section = guest.getByRole("region", { name: "Thông báo chung" });
  const card = section.getByRole("listitem").filter({ hasText: title });
  await expect(card).toContainText("Ghim");
  await section.getByRole("button", { name: "Xem tất cả" }).click();
  await expect(section.getByRole("button", { name: "Thu gọn" })).toBeVisible();
  expect(await guest.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1)).toBe(true);

  await row.getByRole("button", { name: "Sửa " + title }).click();
  await expect(page.getByLabel("Tiêu đề")).toBeFocused();
  await page.getByLabel("Nội dung ngắn").fill("Các đợt đã mở vẫn diễn ra DEMO.");
  await page.getByLabel("Ghim lên đầu").uncheck();
  await page.getByRole("button", { name: "Lưu thay đổi" }).click();
  await expect(row).toContainText("Đang hiện");

  await login(guest, "sinhvien1");
  const overview = guest.getByRole("region", { name: "Thông báo chung" });
  await expect(overview).toContainText(title);
  await overview.getByRole("link", { name: "Xem tất cả" }).click();
  await expect(guest).toHaveURL(/\/student\/notices$/);
  const item = guest.getByRole("listitem").filter({ hasText: title });
  await expect(item).toContainText("Các đợt đã mở vẫn diễn ra DEMO.");
  await expect(item).not.toContainText("Ghim");

  await row.getByRole("button", { name: "Gỡ " + title }).click();
  await expect(row).toHaveCount(0);
  await openSection(guest, "Tổng quan");
  await expect(guest.getByRole("heading", { name: "Lịch sắp tới" })).toBeVisible();
  await expect(guest.getByText(title)).toHaveCount(0);
  await guestContext.close();

  await navigate(page, "Nhật ký");
  await page.getByRole("combobox", { name: /^Loại/ }).selectOption("Thông báo chung");
  const log = page.getByRole("row").filter({ hasText: title });
  await expect(log).toHaveCount(3);
});

test("Real API: admin can cancel the prompt, then delete a draft and return to the filtered list", async ({ page, request }) => {
  const headers = bearer(await login(page, "admin"));
  const title = "Đợt nháp cần xóa DEMO " + suffix;
  const endpoint = apiUrl + "/api/admin/activities";
  const created = await request.post(endpoint, { headers, data: {
    title, description: "TEST DEMO", location: "Khu A DEMO", creditSessions: 2, capacity: 4,
    startAt: "2030-05-06T07:00:00+07:00", endAt: "2030-05-06T09:00:00+07:00",
  } });
  expect(created.ok()).toBeTruthy();
  const { id } = await created.json();
  await navigate(page, "Đợt lao động");
  await page.getByRole("combobox", { name: "Trạng thái" }).selectOption("Draft");
  await page.getByRole("searchbox", { name: "Tìm tên đợt" }).fill(title);
  await page.getByRole("button", { name: "Tìm kiếm" }).click();
  await page.getByRole("link", { name: title, exact: true }).click();
  const remove = page.getByRole("button", { name: "Xóa đợt nháp" });
  let confirmation = "";
  page.once("dialog", async dialog => {
    confirmation = dialog.message();
    await dialog.dismiss();
  });
  await remove.click();
  expect(confirmation).toContain(title);
  expect((await request.get(endpoint + "/" + id, { headers })).status()).toBe(200);
  page.once("dialog", dialog => dialog.accept());
  const deleted = page.waitForResponse(r => r.url() === endpoint + "/" + id && r.request().method() === "DELETE");
  await remove.click();
  expect((await deleted).status()).toBe(204);
  await expect(page.getByRole("searchbox")).toHaveValue(title);
  await expect(page.getByRole("combobox", { name: "Trạng thái" })).toHaveValue("Draft");
  await expect(page.getByText("Chưa có đợt phù hợp.")).toBeVisible();
  expect((await request.get(endpoint + "/" + id, { headers })).status()).toBe(404);
  await navigate(page, "Nhật ký");
  const entry = page.getByRole("row").filter({ hasText: "Xóa đợt nháp" }).filter({ hasText: title });
  await expect(entry).toContainText("Đợt đã xóa");
});
