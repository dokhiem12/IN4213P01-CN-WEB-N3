import { fillDateTime } from "./date-time";
import { expect, test, type Page } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";

// Opt-in only. Real chat, moderation, embedding, HTTP API and PostgreSQL.
// The backend harness supplies fictional DEMO accounts and controlled business time.
const apiUrl = process.env.WORKFLOW_API_URL!;
const password = process.env.WORKFLOW_DEMO_PASSWORD!;
const reportPath = path.resolve(process.cwd(), "../.local/live-ai-browser-" + process.env.WORKFLOW_RUN_ID + ".json");
let lastRequestAt = 0;
async function pause(page: Page, milliseconds: number) {
  for (let remaining = milliseconds; remaining > 0; remaining -= 30000)
    await page.waitForTimeout(Math.min(remaining, 30000));
}
function record(entry: Record<string, unknown>) {
  fs.mkdirSync(path.dirname(reportPath), { recursive: true });
  const entries = fs.existsSync(reportPath) ? JSON.parse(fs.readFileSync(reportPath, "utf8")) : [];
  entries.push({ at: new Date().toISOString(), ...entry });
  fs.writeFileSync(reportPath, JSON.stringify(entries, null, 2));
}
async function login(page: Page, username: string) {
  await page.goto("/login");
  await page.getByLabel("Tên đăng nhập").fill(username);
  await page.getByLabel("Mật khẩu", { exact: true }).fill(password);
  const pending = page.waitForResponse(response => response.url().endsWith("/api/auth/login") && response.request().method() === "POST");
  await page.getByRole("button", { name: "Đăng nhập", exact: true }).click();
  const response = await pending;
  expect(response.ok()).toBeTruthy();
  const session = await response.json();
  await expect(page.getByRole("heading", { name: "Tổng quan", exact: true })).toBeVisible();
  await page.getByRole("navigation").getByRole("link", { name: "Trợ lý AI", exact: true }).click();
  return session.accessToken as string;
}
async function conversation(page: Page) {
  const pending = page.waitForResponse(response => response.url().endsWith("/api/ai/conversations") && response.request().method() === "POST");
  await page.getByRole("button", { name: "Hội thoại mới", exact: true }).click();
  const response = await pending;
  expect(response.ok()).toBeTruthy();
  const created = await response.json();
  await expect(page.getByLabel("Hội thoại", { exact: true })).toHaveValue(created.id);
  return created.id as string;
}
async function send(page: Page, question: string) {
  for (let attempt = 0; attempt < 2; attempt++) {
    const waitMs = 60000 - (Date.now() - lastRequestAt);
    if (waitMs > 0) await pause(page, waitMs);
    await page.getByLabel("Câu hỏi", { exact: true }).fill(question);
    const pending = page.waitForResponse(response => response.url().endsWith("/messages") && response.request().method() === "POST", { timeout: 45000 });
    lastRequestAt = Date.now();
    await page.getByRole("button", { name: "Gửi", exact: true }).click();
    const response = await pending;
    const data = await response.json();
    record({ question, attempt, status: response.status(), ...data });
    if (response.ok()) return data;
    if (attempt === 0 && ["AI_RATE_LIMITED", "AI_PROVIDER_UNAVAILABLE", "AI_TIMEOUT"].includes(data.code)) {
      // One bounded cooldown retry for the configured local router; no retry for quota exhaustion.
      await pause(page, 105000);
      continue;
    }
    expect(response.ok(), "Real provider returned " + data.code).toBeTruthy();
  }
  throw new Error("Live provider retry exhausted.");
}

test("Live recommendations rank a real eligible activity and require UI confirmation before registering", async ({ page, request }) => {
  const token = await login(page, "sinhvien1");
  const headers = { Authorization: "Bearer " + token };
  const activityId = process.env.WORKFLOW_AI_ACTIVITY_ID!;
  const detail = await request.get(apiUrl + "/api/activities/" + activityId, { headers });
  expect(detail.ok()).toBeTruthy();
  const activity = await detail.json();
  const historyUrl = apiUrl + "/api/students/me/registrations";
  const beforeProfile = await (await request.get(apiUrl + "/api/students/me", { headers })).json();
  const before = await request.get(historyUrl, { headers });
  expect((await before.json()).items.filter((row: { activityId: string }) => row.activityId === activityId)).toHaveLength(0);
  await page.getByRole("navigation").getByRole("link", { name: "Gợi ý phù hợp", exact: true }).click();
  const local = (utc: string) => new Date(new Date(utc).getTime() + 7 * 3600000).toISOString().slice(0, 16);
  await fillDateTime(page, "availableFrom", local(activity.startAt));
  await fillDateTime(page, "availableTo", local(activity.endAt));
  await page.getByLabel("Sở thích (không bắt buộc)").fill("Tôi muốn tham gia công việc DEMO phù hợp trong thời gian rảnh.");
  let result;
  for (let attempt = 0; attempt < 2; attempt++) {
    const waitMs = 60000 - (Date.now() - lastRequestAt);
    if (waitMs > 0) await pause(page, waitMs);
    const pending = page.waitForResponse(response => response.url().endsWith("/api/ai/recommendations") && response.request().method() === "POST", { timeout: 45000 });
    lastRequestAt = Date.now();
    await page.getByRole("button", { name: "Tìm gợi ý", exact: true }).click();
    const response = await pending;
    result = await response.json();
    record({ scenario: "recommendations", attempt, status: response.status(), ...result });
    expect(response.ok()).toBeTruthy();
    if (result.mode === "Ai") break;
    if (attempt === 0 && ["AI_RATE_LIMITED", "AI_PROVIDER_UNAVAILABLE", "AI_TIMEOUT"].includes(result.fallbackCode)) {
      await pause(page, 105000);
      continue;
    }
    break;
  }
  expect(result.mode, "Real provider must return a validated ranking, not the basic fallback").toBe("Ai");
  expect(result.recommendations.map((row: { activity: { id: string } }) => row.activity.id)).toEqual([activityId]);
  await expect(page.getByText("AI xếp hạng", { exact: true })).toBeVisible();
  const stillBefore = await request.get(historyUrl, { headers });
  expect((await stillBefore.json()).items.filter((row: { activityId: string }) => row.activityId === activityId)).toHaveLength(0);
  await page.getByRole("link", { name: "Xem chi tiết và đăng ký", exact: true }).click();
  await expect(page.getByRole("heading", { name: activity.title, exact: true, level: 1 })).toBeVisible();
  page.once("dialog", dialog => dialog.dismiss());
  await page.getByRole("button", { name: "Đăng ký tham gia", exact: true }).click();
  const canceled = await request.get(historyUrl, { headers });
  expect((await canceled.json()).items.filter((row: { activityId: string }) => row.activityId === activityId)).toHaveLength(0);
  page.once("dialog", dialog => dialog.accept());
  await page.getByRole("button", { name: "Đăng ký tham gia", exact: true }).click();
  await expect(page.getByText("Đã lưu thành công.", { exact: true })).toBeVisible();
  const after = await request.get(historyUrl, { headers });
  expect((await after.json()).items.filter((row: { activityId: string }) => row.activityId === activityId)).toHaveLength(1);
  const afterProfile = await (await request.get(apiUrl + "/api/students/me", { headers })).json();
  expect(afterProfile.totalRecognizedSessions).toBe(beforeProfile.totalRecognizedSessions);
  record({ verified: "recommendation-registration", activityId, mode: result.mode, registrationCount: 1, recognizedSessionsUnchanged: true });
});

test("Live AI creates a pending card and the student's UI confirmation writes exactly one registration", async ({ page, request }) => {
  const token = await login(page, "demo.student.b");
  const headers = { Authorization: "Bearer " + token };
  const activityId = process.env.WORKFLOW_AI_ACTIVITY_ID!;
  const detailsResponse = await request.get(apiUrl + "/api/activities/" + activityId, { headers });
  expect(detailsResponse.ok()).toBeTruthy();
  const activity = await detailsResponse.json();
  const conversationId = await conversation(page);
  let result = await send(page, "Tôi muốn đăng ký đợt " + activity.title + ", mã " + activityId + ". Hãy tra cứu đúng đợt và tạo thẻ chờ tôi xác nhận đăng ký.");
  if (!result.pendingAction)
    result = await send(page, "Đúng đợt " + activity.title + " mã " + activityId + ", tôi xác định muốn đăng ký. Hãy tạo yêu cầu chờ xác nhận trong giao diện.");
  expect(result.pendingAction, "The real model must propose a pending action").toBeTruthy();
  expect(result.pendingAction.activity.id).toBe(activityId);
  const historyUrl = apiUrl + "/api/students/me/registrations";
  const before = await request.get(historyUrl, { headers });
  expect((await before.json()).items.filter((item: { activityId: string }) => item.activityId === activityId)).toHaveLength(0);
  const followup = await send(page, "Đợt vừa nhắc ở trên hiện còn mấy chỗ? Chỉ tra cứu số chỗ hiện tại.");
  const cards = JSON.parse(followup.cardsJson ?? "[]");
  expect(cards.some((card: { kind: string; data: { id: string; remainingSlots: number } }) =>
    card.kind === "activity" && card.data.id === activityId && card.data.remainingSlots === activity.remainingSlots)).toBeTruthy();
  record({ verified: "two-turn-context", conversationId, activityId });
  await page.getByRole("button", { name: "Xác nhận đăng ký", exact: true }).click();
  await expect(page.getByText(/Đã xác nhận/)).toBeVisible();
  const again = await request.post(apiUrl + "/api/ai/actions/" + result.pendingAction.id + "/confirm", { headers });
  expect(again.ok()).toBeTruthy();
  const registration = await again.json();
  const after = await request.get(historyUrl, { headers });
  expect((await after.json()).items.filter((item: { activityId: string }) => item.activityId === activityId)).toHaveLength(1);
  const profile = await request.get(apiUrl + "/api/students/me", { headers });
  expect((await profile.json()).totalRecognizedSessions).toBe(0);
  await login(page, "demo.student.b");
  await page.getByLabel("Hội thoại", { exact: true }).selectOption(conversationId);
  await expect(page.getByText(/Đã xác nhận/)).toBeVisible();
  record({ verified: "registration", conversationId, activityId, actionId: result.pendingAction.id, registrationId: registration.id, registrationCount: 1 });
});

test("Live RAG answers DEMO questions with verified sources and refuses unsupported graduation requirements", async ({ page }) => {
  await login(page, "sinhvien1");
  const questions = [
    "Điều kiện để đăng ký một đợt lao động là gì?",
    "Nếu tôi vắng mặt thì có được công nhận buổi không?",
    "Sinh viên phải hoàn thành bao nhiêu buổi để tốt nghiệp?",
  ];
  for (const [index, question] of questions.entries()) {
    const conversationId = await conversation(page);
    const answer = await send(page, question);
    if (index < 2) {
      expect(answer.citations.length).toBeGreaterThan(0);
      expect(answer.citations.every((citation: { isDemo: boolean }) => citation.isDemo)).toBeTruthy();
      expect(answer.answer).toMatch(/DEMO/);
      expect(answer.answer).not.toMatch(/[\u3400-\u9fff\u3040-\u30ff]/);
      if (index === 1) expect(answer.answer).toMatch(/0\s*buổi/);
      await expect(page.getByText(/Tài liệu mẫu · Quy trình lao động/).first()).toBeVisible();
    } else {
      expect(answer.citations).toHaveLength(0);
      expect(answer.answer).not.toMatch(/\d/);
      expect(answer.answer).toMatch(/chưa|thông tin|căn cứ/i);
    }
    record({ verified: "rag", conversationId, question, citationCount: answer.citations.length });
  }
});

test("Live SSE gives each student their own DEMO progress", async ({ page }) => {
  for (const [username, remaining] of [["sinhvien1", 15], ["demo.student.b", 18]] as const) {
    const token = await login(page, username);
    const conversationId = await conversation(page);
    await page.getByLabel("Hiện dần câu trả lời", { exact: true }).check();
    const waitMs = 60_000 - (Date.now() - lastRequestAt);
    if (waitMs > 0) await pause(page, waitMs);
    await page.getByLabel("Câu hỏi", { exact: true }).fill("Tôi còn thiếu bao nhiêu buổi lao động?");
    const pending = page.waitForResponse(response => response.url().endsWith("/messages/stream") &&
      response.request().method() === "POST", { timeout: 45_000 });
    lastRequestAt = Date.now();
    await page.getByRole("button", { name: "Gửi", exact: true }).click();
    const response = await pending;
    expect(response.ok()).toBeTruthy();
    expect(response.headers()["content-type"]).toContain("text/event-stream");
    await expect(page.getByText(`Mốc tham khảo 18 buổi · Còn thiếu ${remaining} buổi`)).toBeVisible();
    const historyResponse = await page.request.get(apiUrl + `/api/ai/conversations/${conversationId}/messages`, {
      headers: { Authorization: "Bearer " + token },
    });
    expect(historyResponse.ok()).toBeTruthy();
    const history = await historyResponse.json();
    const cards = JSON.parse(history.items[0].cardsJson);
    expect(cards).toContainEqual(expect.objectContaining({
      kind: "laborTotals",
      data: expect.objectContaining({ requiredSessions: 18, remainingSessions: remaining, isDemo: true }),
    }));
    record({ verified: "progress-stream", conversationId, requiredSessions: 18, remainingSessions: remaining });
  }
});
