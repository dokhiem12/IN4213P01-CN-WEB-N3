import { expect, test, type Page } from "@playwright/test";

// Real HTTP API, real PostgreSQL and real JWT. Only business time and AI provider
// are controlled by the test-only backend harness. No API routes are mocked here.
const apiUrl = process.env.WORKFLOW_API_URL!;
const demoPassword = process.env.WORKFLOW_DEMO_PASSWORD!;
const suffix = Date.now().toString(36);
const student = { studentCode: "E2E" + suffix.toUpperCase(), username: "e2e." + suffix,
  initialPassword: "Generated-E2E-password-" + suffix, fullName: "Sinh viên E2E DEMO", className: "E2E DEMO", faculty: "Khoa DEMO" };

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
  await page.getByRole("navigation").getByRole("link", { name, exact: true }).click();
}
async function fill(page: Page, values: Record<string, string>) {
  for (const [name, value] of Object.entries(values)) await page.locator("#" + name).fill(value);
}
function bearer(token: string) { return { Authorization: "Bearer " + token }; }

test("Admin usage screen aggregates seeded TEST metadata through real HTTP and PostgreSQL", async ({ page }) => {
  await login(page, "demo.admin");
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

test("Real API: create/edit Student and Activity, register, attend and recognize sessions exactly once", async ({ page, request }) => {
  page.on("dialog", dialog => dialog.accept());
  let adminToken = await login(page, "demo.admin");
  await navigate(page, "Sinh viên");
  await page.getByRole("link", { name: "Thêm sinh viên", exact: true }).click();
  await fill(page, student);
  await page.getByRole("button", { name: "Lưu thông tin", exact: true }).click();
  let row = page.getByRole("row").filter({ hasText: student.studentCode });
  await expect(row).toContainText(student.fullName);
  await row.getByRole("link", { name: "Sửa", exact: true }).click();
  await expect(page.locator("#studentCode")).toHaveCount(0);
  await fill(page, { fullName: "Sinh viên cập nhật E2E DEMO", className: "E2E02 DEMO", faculty: "Khoa cập nhật DEMO" });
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
  await page.getByRole("link", { name: "Tạo đợt", exact: true }).click();
  await fill(page, { title, description: "Công việc kiểm thử E2E DEMO", location: "Khu A DEMO",
    startAt: "2030-01-05T08:00", endAt: "2030-01-05T07:00", creditSessions: "3", capacity: "1" });
  await page.getByRole("button", { name: "Lưu thông tin", exact: true }).click();
  await expect(page.locator("#endAt-error")).toBeVisible();
  await expect(page.locator("#title")).toHaveValue(title);
  await page.locator("#endAt").fill("2030-01-05T11:00");
  await page.getByRole("button", { name: "Lưu thông tin", exact: true }).click();
  await page.getByRole("link", { name: title, exact: true }).click();
  await expect(page.getByRole("heading", { name: title, exact: true, level: 1 })).toBeVisible();
  await expect(page.getByText("Bản nháp", { exact: true })).toBeVisible();
  const activityId = new URL(page.url()).pathname.split("/").at(-1)!;
  await page.getByRole("link", { name: "Sửa thông tin", exact: true }).click();
  await page.locator("#location").fill("Khu B cập nhật DEMO");
  await page.getByRole("button", { name: "Lưu thông tin", exact: true }).click();
  await page.getByRole("link", { name: title, exact: true }).click();
  await expect(page.getByText("Khu B cập nhật DEMO", { exact: false })).toBeVisible();

  const studentToken = await login(page, student.username, student.initialPassword);
  await navigate(page, "Hồ sơ");
  await expect(page.getByText("Sinh viên cập nhật E2E DEMO", { exact: true })).toBeVisible();
  await expect(page.getByText("0 buổi đã công nhận", { exact: true })).toBeVisible();
  const hiddenDraft = await request.get(apiUrl + "/api/activities/" + activityId, { headers: bearer(studentToken) });
  expect(hiddenDraft.status()).toBe(404);

  adminToken = await login(page, "demo.admin");
  await navigate(page, "Đợt lao động");
  await page.getByRole("link", { name: title, exact: true }).click();
  await page.getByRole("button", { name: "Mở đăng ký", exact: true }).click();
  await expect(page.getByText("Đang mở", { exact: true })).toBeVisible();
  await login(page, student.username, student.initialPassword);
  await navigate(page, "Đợt lao động");
  await page.getByRole("link", { name: title, exact: true }).click();
  await page.getByRole("button", { name: "Đăng ký tham gia", exact: true }).click();
  await expect(page.getByRole("button", { name: "Bạn đã đăng ký", exact: true })).toBeDisabled();
  await navigate(page, "Lao động của tôi");
  await expect(page.getByRole("columnheader", { name: "Đăng ký lúc", exact: true })).toBeVisible();
  await expect(page.getByRole("row").filter({ hasText: title })).toContainText("Chưa công nhận");

  await login(page, "demo.student.b");
  await navigate(page, "Đợt lao động");
  await page.getByRole("link", { name: title, exact: true }).click();
  await expect(page.getByRole("button", { name: "Đã hết chỗ", exact: true })).toBeDisabled();

  await login(page, "demo.admin");
  await navigate(page, "Đợt lao động");
  await page.getByRole("link", { name: title, exact: true }).click();
  await page.getByRole("button", { name: "Đóng đăng ký", exact: true }).click();
  await expect(page.getByText("Đã đóng", { exact: true })).toBeVisible();
  await page.getByRole("link", { name: "Điểm danh & kết quả", exact: true }).click();
  row = page.getByRole("row").filter({ hasText: student.studentCode });
  await row.getByRole("button", { name: "Có mặt", exact: true }).click();
  await expect(page.getByRole("alert").filter({ hasText: "chưa bắt đầu" })).toBeVisible();
  const advance = await request.post(apiUrl + "/api/__tests/clock", { headers: bearer(adminToken), data: { now: "2030-01-05T01:30:00Z" } });
  expect(advance.ok()).toBeTruthy();
  await row.getByRole("button", { name: "Có mặt", exact: true }).click();
  await expect(row.getByRole("cell", { name: "Có mặt", exact: true })).toBeVisible();
  const beforeResult = await request.get(apiUrl + "/api/students/me", { headers: bearer(studentToken) });
  expect((await beforeResult.json()).totalRecognizedSessions).toBe(0);
  await row.getByRole("button", { name: "Công nhận kết quả", exact: true }).click();
  await expect(page.getByRole("alert").filter({ hasText: "chưa kết thúc" })).toBeVisible();
  const finish = await request.post(apiUrl + "/api/__tests/clock", { headers: bearer(adminToken), data: { now: "2030-01-05T04:01:00Z" } });
  expect(finish.ok()).toBeTruthy();
  const saved = await request.get(apiUrl + "/api/admin/activities/" + activityId + "/registrations", { headers: bearer(adminToken) });
  const registration = (await saved.json()).items.find((item: { studentCode: string }) => item.studentCode === student.studentCode);
  await row.getByRole("button", { name: "Công nhận kết quả", exact: true }).click();
  await expect(row.getByRole("cell", { name: "Hoàn thành", exact: true })).toBeVisible();
  await expect(row.getByRole("cell", { name: "3 buổi", exact: true })).toBeVisible();
  await expect(row.getByRole("button", { name: "Công nhận kết quả", exact: true })).toBeDisabled();
  const repeated = await request.post(apiUrl + "/api/admin/activities/" + activityId + "/registrations/" + registration.id + "/confirm", { headers: bearer(adminToken) });
  expect(repeated.ok()).toBeTruthy();
  await navigate(page, "Đợt lao động");
  await page.getByRole("link", { name: title, exact: true }).click();
  await page.getByRole("button", { name: "Hoàn tất đợt", exact: true }).click();
  await expect(page.getByText("Hoàn thành", { exact: true })).toBeVisible();

  await login(page, student.username, student.initialPassword);
  await navigate(page, "Hồ sơ");
  await expect(page.getByText("3 buổi đã công nhận", { exact: true })).toBeVisible();
  await navigate(page, "Tổng quan");
  await expect(page.locator(".stat").filter({ hasText: "Buổi đã công nhận" }).locator("strong")).toHaveText("3");
  await navigate(page, "Lao động của tôi");
  await expect(page.getByRole("row").filter({ hasText: title })).toContainText("Hoàn thành");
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
  const adminSession = await request.post(apiUrl + "/api/auth/login", { data: { username: "demo.admin", password: demoPassword } });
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
  const adminLogin = await request.post(apiUrl + "/api/auth/login", { data: { username: "demo.admin", password: demoPassword } });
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
  const token = await login(page, "demo.student.a");
  await navigate(page, "Gợi ý phù hợp");
  await page.getByLabel("Rảnh từ", { exact: true }).fill("2030-01-20T08:00");
  await page.getByLabel("Rảnh đến", { exact: true }).fill("2030-01-20T10:00");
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
