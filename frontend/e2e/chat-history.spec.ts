import { expect, test } from "@playwright/test";

test("Chat pagination and switching conversations clear stale messages", async ({ page }) => {
  let releaseHistory: () => void = () => {};
  const pendingHistory = new Promise<void>((resolve) => { releaseHistory = resolve; });
  const requestedPages: string[] = [];
  const turn = (id: string, question: string) => ({
    messageId: id,
    question,
    answer: "Trả lời TEST",
    errorCode: null,
    pendingAction: null,
    cardsJson: null,
    citations: [],
    createdAt: "2030-01-01T01:00:00Z",
  });

  // UI-only regression test. All API responses here are explicitly mocked.
  await page.route("**/api/**", async (route) => {
    const url = new URL(route.request().url());
    const path = url.pathname.replace("/api/", "");
    const pageNumber = Number(url.searchParams.get("page") ?? "1");
    let data: unknown;
    if (path === "auth/login") {
      data = { accessToken: "test-only-token", expiresAt: "2030-01-01T00:00:00Z",
        account: { id: "test-student", username: "TEST DEMO", role: "Student" } };
    } else if (path === "students/me/dashboard") {
      data = { totalRecognizedHours: 0, completedCount: 0, registrationCount: 0, upcomingCount: 0, upcoming: [] };
    } else if (path === "ai/status") {
      data = { configured: false };
    } else if (path === "ai/conversations") {
      requestedPages.push("conversations:" + pageNumber);
      data = { pageNumber, hasMore: pageNumber === 1, items: pageNumber === 1
        ? Array.from({length: 20}, (_, index) => ({id: "conversation-" + index, createdAt: new Date(Date.UTC(2030, 0, 1, index)).toISOString()}))
        : [{id: "conversation-last", createdAt: "2030-02-01T01:00:00Z"}] };
    } else if (path === "ai/conversations/conversation-0/messages") {
      requestedPages.push("messages:" + pageNumber);
      data = { pageNumber, hasMore: pageNumber === 1, items: pageNumber === 1
        ? Array.from({length: 20}, (_, index) => turn("turn-" + index, "Tin mới " + index))
        : [turn("old-turn", "Tin cũ duy nhất")] };
    } else if (path === "ai/conversations/conversation-1/messages") {
      await pendingHistory;
      data = { pageNumber: 1, hasMore: false, items: [turn("new-conversation-turn", "Tin hội thoại mới")] };
    } else {
      data = { pageNumber: 1, hasMore: false, items: [] };
    }
    await route.fulfill({ json: data });
  });

  await page.goto("/login");
  await page.getByLabel("Tên đăng nhập").fill("test.demo");
  await page.getByLabel("Mật khẩu", {exact: true}).fill("test-only-password");
  await page.getByRole("button", {name: "Đăng nhập", exact: true}).click();
  await page.getByRole("navigation").getByRole("link", {name: "Trợ lý AI", exact: true}).click();
  await page.getByLabel("Hội thoại", {exact: true}).selectOption("conversation-0");
  await expect(page.getByText("Tin mới 0", {exact: true})).toBeVisible();
  await page.getByRole("region", {name: "Phân trang tin nhắn"}).getByRole("button", {name: "Trang sau"}).click();
  await expect(page.getByText("Tin cũ duy nhất", {exact: true})).toBeVisible();
  try {
    await page.getByLabel("Hội thoại", {exact: true}).selectOption("conversation-1");
    expect(await page.getByText("Tin cũ duy nhất", {exact: true}).count()).toBe(0);
  } finally {
    releaseHistory();
  }
  await expect(page.getByText("Tin hội thoại mới", {exact: true})).toBeVisible();
  await page.getByRole("region", {name: "Phân trang hội thoại"}).getByRole("button", {name: "Trang sau"}).click();
  await expect(page.getByLabel("Hội thoại", {exact: true}).locator("option")).toHaveCount(2);
  expect(requestedPages).toContain("conversations:2");
  expect(requestedPages).toContain("messages:2");
});
