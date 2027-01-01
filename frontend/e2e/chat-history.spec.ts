import { expect, test } from "@playwright/test";
import { openSection } from "./open-section";
import { mockSession } from "./mock-session";

test("Chat pagination and switching conversations clear stale messages", async ({ page }) => {
  let releaseHistory: () => void = () => {};
  const pendingHistory = new Promise<void>((resolve) => { releaseHistory = resolve; });
  const requestedPages: string[] = [];
  const chatWrites: string[] = [];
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
    if (path.startsWith("ai/conversations") && route.request().method() === "POST") {
      chatWrites.push(path);
    }
    let data: unknown;
    if (path === "auth/login") {
      data = { accessToken: "test-only-token", expiresAt: "2030-01-01T00:00:00Z",
        account: { id: "test-student", username: "TEST DEMO", role: "Student" } };
    } else if (path === "students/me/dashboard") {
      data = { totalRecognizedSessions: 0, completedCount: 0, registrationCount: 0, upcomingCount: 0, upcoming: [] };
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

  await mockSession(page);
  await page.goto("/login");
  await page.getByLabel("Tên đăng nhập").fill("test.demo");
  await page.getByLabel("Mật khẩu", {exact: true}).fill("test-only-password");
  await page.getByRole("button", {name: "Đăng nhập", exact: true}).click();
  await openSection(page, "Trợ lý AI");
  await expect(page.getByLabel("Hội thoại", {exact: true})).toHaveValue("conversation-0");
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
  await mockSession(page);
  await page.goto("/login");
  await page.getByLabel("Tên đăng nhập").fill("test.demo");
  await page.getByLabel("Mật khẩu", {exact: true}).fill("test-only-password");
  await page.getByRole("button", {name: "Đăng nhập", exact: true}).click();
  await openSection(page, "Trợ lý AI");
  await expect(page.getByLabel("Hội thoại", {exact: true})).toHaveValue("conversation-0");
  await expect(page.getByText("Tin mới 0", {exact: true})).toBeVisible();

  const suggestions = page.getByRole("group", {name: "Câu hỏi gợi ý"});
  const buttons = suggestions.getByRole("button");
  const thread = page.getByRole("region", {name: "Tin nhắn hội thoại"});
  const composer = page.getByRole("textbox", {name: "Câu hỏi"});
  await expect(buttons).toHaveCount(6);
  expect(await thread.evaluate((element) => element.scrollHeight)).toBeGreaterThan(
    await thread.evaluate((element) => element.clientHeight)
  );
  await expect.poll(() => thread.evaluate((element) =>
    element.scrollHeight - element.clientHeight - element.scrollTop
  )).toBeLessThanOrEqual(1);

  for (const {width, height} of [{width: 1440, height: 820}, {width: 390, height: 844}, {width: 320, height: 760}]) {
    await page.setViewportSize({width, height});
    const threadBox = await thread.boundingBox();
    const suggestionsBox = await suggestions.boundingBox();
    const composerBox = await composer.boundingBox();
    expect(threadBox!.y + threadBox!.height).toBeLessThan(suggestionsBox!.y);
    expect(threadBox!.height).toBeGreaterThan(75);
    expect(suggestionsBox!.y + suggestionsBox!.height).toBeLessThan(composerBox!.y);
    expect(composerBox!.y + composerBox!.height).toBeLessThan(height);
    expect(threadBox!.x + threadBox!.width).toBeGreaterThan(width - 44);
    const viewport = await page.evaluate(() => ({
      width: document.documentElement.scrollWidth,
      height: document.documentElement.scrollHeight,
    }));
    expect(viewport.width).toBeLessThanOrEqual(width);
    expect(viewport.height).toBeLessThanOrEqual(height);
    expect(await suggestions.evaluate((element) => element.scrollWidth)).toBeLessThanOrEqual(suggestionsBox!.width);
    const buttonTops = await buttons.evaluateAll((elements) =>
      elements.map((element) => element.getBoundingClientRect().top)
    );
    // Six suggestions may take two rows on a phone, never more.
    expect(new Set(buttonTops).size).toBeLessThanOrEqual(width > 1000 ? 1 : 2);
  }
  await suggestions.getByRole("button", {name: "Đăng ký và điểm danh"}).click();
  await expect(composer).toHaveValue("Quy trình đăng ký và điểm danh lao động như thế nào?");
  await expect(composer).toBeFocused();
  expect(chatWrites).toHaveLength(0);

  await page.setViewportSize({width: 390, height: 580});
  await expect(thread).toHaveCSS("overflow-y", "visible");
  await expect(composer).toBeVisible();
});

test("Chat renders a fragmented SSE frame and reloads the completed progress card", async ({ page }) => {
  const question = "Tôi còn thiếu bao nhiêu buổi?";
  const turn = {
    conversationId: "demo-conversation", messageId: "demo-turn", question,
    answer: "Kết quả tra cứu từ hệ thống:", errorCode: null, pendingAction: null, citations: [],
    cardsJson: JSON.stringify([
      { kind: "hours", data: { totalRecognizedHours: 7, completedCount: 1 } },
      { kind: "laborTotals", data: {
        totalRecognizedSessions: 3, completedCount: 1, totalRecognizedHours: 8,
        requiredSessions: 18, remainingSessions: 15, isDemo: true,
      } },
    ]),
    createdAt: "2030-01-01T00:00:00Z",
  };
  let completed = false;
  await page.route("**/api/**", async (route) => {
    const path = new URL(route.request().url()).pathname;
    if (path === "/api/auth/login") {
      return route.fulfill({ json: {
        accessToken: "test-only-token", expiresAt: "2030-02-01T00:00:00Z",
        account: { id: "demo-student", username: "TEST DEMO", role: "Student" },
      } });
    }
    if (path === "/api/ai/status") return route.fulfill({ json: { configured: true } });
    if (path === "/api/students/me/dashboard") {
      return route.fulfill({ json: {
        totalRecognizedSessions: 3, completedCount: 1, registrationCount: 1, upcomingCount: 0, upcoming: [],
      } });
    }
    const items = path === "/api/ai/conversations"
      ? [{ id: turn.conversationId, createdAt: turn.createdAt }]
      : completed && path.endsWith("/messages") ? [turn] : [];
    return route.fulfill({ json: { items, pageNumber: 1, hasMore: false } });
  });
  await page.addInitScript((savedTurn) => {
    const fetchApi = window.fetch.bind(window);
    window.fetch = (input, init) => {
      if (typeof input !== "string" || !input.endsWith("/messages/stream")) return fetchApi(input, init);
      const encoder = new TextEncoder();
      const body = new ReadableStream({
        start(controller) {
          controller.enqueue(encoder.encode("event: processing\ndata: {}\n\nevent: ans"));
          controller.enqueue(encoder.encode("wer\ndata: {\"text\":\"Kết quả tra cứu\"}\n\n"));
          window.addEventListener("complete-demo-stream", () => {
            controller.enqueue(encoder.encode("event: answer\ndata: {\"text\":\" từ hệ thống:\"}\n\n"));
            controller.enqueue(encoder.encode("event: complete\ndata: " + JSON.stringify(savedTurn) + "\n\n"));
            controller.close();
          }, { once: true });
        },
      });
      return Promise.resolve(new Response(body, { headers: { "Content-Type": "text/event-stream" } }));
    };
  }, turn);

  await mockSession(page);
  await page.goto("/login");
  await page.getByLabel("Tên đăng nhập").fill("test.demo");
  await page.getByLabel("Mật khẩu", { exact: true }).fill("test-only-password");
  await page.getByRole("button", { name: "Đăng nhập", exact: true }).click();
  await openSection(page, "Trợ lý AI");
  await page.getByLabel("Hiện dần câu trả lời", { exact: true }).check();
  await page.getByRole("textbox", { name: "Câu hỏi" }).fill(question);
  await page.getByRole("button", { name: "Gửi", exact: true }).click();
  await expect(page.getByText("Kết quả tra cứu", { exact: true })).toBeVisible();
  completed = true;
  await page.evaluate(() => window.dispatchEvent(new Event("complete-demo-stream")));
  await expect(page.getByText("Mốc tham khảo 18 buổi · Còn thiếu 15 buổi")).toBeVisible();
  await expect(page.getByText("Kết quả tra cứu từ hệ thống:", { exact: true })).toBeVisible();
  await expect(page.getByText(/7 giờ|8 giờ/)).toHaveCount(0);
});
