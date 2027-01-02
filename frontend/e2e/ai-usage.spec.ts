import { expect, test } from "@playwright/test";
import { openSection } from "./open-section";
import { mockSession } from "./mock-session";

// UI states only. Responses are intentionally mocked, not evidence of real AI usage.
test("Admin usage report distinguishes missing token metadata and handles loading, validation, empty, errors and retry", async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  let phase = "partial";
  const observed = new Set<string>();
  let release: () => void = () => {};
  const loading = new Promise<void>(resolve => { release = resolve; });
  const queries: URLSearchParams[] = [];
  await page.route("**/api/**", async route => {
    const url = new URL(route.request().url());
    const path = url.pathname.replace("/api/", "");
    if (path === "auth/login") return route.fulfill({ json: {
      accessToken: "test-only-token", expiresAt: "2030-01-01T00:00:00Z",
      account: { id: "test-admin", username: "TEST DEMO", role: "Admin" },
    } });
    if (path === "admin/dashboard") return route.fulfill({ json: {
      studentCount: 0, activityCount: 0, registrationCount: 0, completedCount: 0, recentActivities: [],
    } });
    if (path === "admin/ai/usage") {
      queries.push(url.searchParams);
      const currentPhase = phase;
      if (url.searchParams.get("from")! > url.searchParams.get("to")!) {
        observed.add("validation");
        return route.fulfill({ status: 400, json: {
        code: "VALIDATION_ERROR", message: "Khoảng ngày chưa hợp lệ TEST DEMO.",
        fieldErrors: { from: ["Ngày bắt đầu phải trước ngày kết thúc TEST DEMO."] },
      } }); }
      observed.add(currentPhase);
      if (currentPhase === "partial") await loading;
      if (currentPhase === "error") return route.fulfill({ status: 503, json: { code: "SERVICE_UNAVAILABLE", message: "Không thể tải báo cáo TEST DEMO." } });
      const empty = currentPhase === "empty";
      const zero = currentPhase === "zero";
      const metrics = (requestCount: number, successfulRequests: number, failedRequests: number, inputTokens: number | null,
        outputTokens: number | null, inputReportedRequests: number, outputReportedRequests: number) =>
        ({ requestCount, successfulRequests, failedRequests, inputTokens, outputTokens, inputReportedRequests, outputReportedRequests });
      return route.fulfill({ json: {
        from: url.searchParams.get("from"), to: url.searchParams.get("to"), observedAt: "2030-01-01T00:00:00Z",
        totals: empty ? metrics(0, 0, 0, null, null, 0, 0) : zero ? metrics(1, 1, 0, 0, null, 1, 0) : metrics(5, 3, 2, 123, 20, 2, 1),
        groups: empty ? [] : zero ? [{ operation: "chat", model: "ZERO TOKEN TEST DEMO", metrics: metrics(1, 1, 0, 0, null, 1, 0) }] : [
          { operation: "chat", model: "TEST CHAT DEMO", metrics: metrics(3, 2, 1, 123, 20, 2, 1) },
          { operation: "moderation", model: "TEST MODERATION DEMO", metrics: metrics(2, 1, 1, null, null, 0, 0) },
        ],
      } });
    }
    return route.fulfill({ json: {} });
  });
  await mockSession(page);
  await page.goto("/login");
  await page.getByLabel("Tên đăng nhập").fill("test.demo");
  await page.getByLabel("Mật khẩu", { exact: true }).fill("test-only-password");
  await page.getByRole("button", { name: "Đăng nhập", exact: true }).click();
  await openSection(page, "Thống kê AI");
  await expect(page.getByRole("status").filter({ hasText: "Đang tải thống kê AI" })).toBeVisible();
  await expect(page.getByLabel("Từ ngày", { exact: true })).toBeDisabled();
  release();
  await expect(page.locator(".stat").filter({ hasText: "Lượt gọi đã ghi nhận" }).locator("strong")).toHaveText("5");
  await expect(page.locator(".stat").filter({ hasText: "Token đầu vào đã biết" })).toContainText("Có số liệu: 2/5 lượt");
  const moderation = page.getByRole("row").filter({ hasText: "TEST MODERATION DEMO" });
  await expect(moderation.getByText("Chưa có số liệu", { exact: true })).toHaveCount(2);
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy();
  await page.getByLabel("Từ ngày", { exact: true }).fill("2030-01-16");
  await page.getByLabel("Đến ngày", { exact: true }).fill("2030-01-15");
  const submit = page.getByRole("button", { name: "Xem thống kê", exact: true });
  await submit.click();
  await expect(page.locator("#usage-from-error")).toHaveText("Ngày bắt đầu phải trước ngày kết thúc TEST DEMO.");
  await expect(page.locator("#usage-from")).toHaveAttribute("aria-invalid", "true");
  await expect(page.locator(".stat")).toHaveCount(0);
  await expect(page.locator("#usage-from")).toHaveValue("2030-01-16");
  await page.locator("#usage-from").fill("2030-01-15");
  phase = "empty";
  await submit.click();
  await expect(page.getByText("Chưa có lượt gọi AI được ghi nhận trong khoảng ngày này.", { exact: true })).toBeVisible();
  await expect(page.locator(".stat").filter({ hasText: "Lượt gọi đã ghi nhận" }).locator("strong")).toHaveText("0");
  expect(queries.at(-1)!.get("from")).toBe("2030-01-15");
  expect(queries.at(-1)!.get("to")).toBe("2030-01-15");
  phase = "error";
  await submit.click();
  await expect(page.getByRole("alert").filter({ hasText: "Không thể tải báo cáo TEST DEMO." })).toBeVisible();
  await expect(page.locator(".stat")).toHaveCount(0);
  await expect(submit).toBeEnabled();
  phase = "zero";
  await submit.click();
  const row = page.getByRole("row").filter({ hasText: "ZERO TOKEN TEST DEMO" });
  await expect(row.getByRole("cell").nth(5)).toHaveText("0Có số liệu: 1/1 lượt");
  await expect(row.getByRole("cell").nth(6)).toHaveText("Chưa có số liệuCó số liệu: 0/1 lượt");
  expect([...observed].sort()).toEqual(["empty", "error", "partial", "validation", "zero"]);
});
