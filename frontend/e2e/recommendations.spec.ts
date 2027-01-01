import { fillDateTime } from "./date-time";
import { expect, test } from "@playwright/test";
import { openSection } from "./open-section";
import { mockSession } from "./mock-session";

// UI state verification only: API responses are deliberately mocked here.
test("Recommendation form handles validation, loading, AI/basic/empty results and provider errors on mobile", async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  let attempts = 0;
  let release: () => void = () => {};
  const waiting = new Promise<void>(resolve => { release = resolve; });
  const submitted: Record<string, unknown>[] = [];
  await page.route("**/api/**", async route => {
    const path = new URL(route.request().url()).pathname.replace("/api/", "");
    if (path === "auth/login") return route.fulfill({ json: {
      accessToken: "test-only-token", expiresAt: "2030-01-01T00:00:00Z",
      account: { id: "test-student", username: "TEST DEMO", role: "Student" },
    } });
    if (path === "students/me/dashboard") return route.fulfill({ json: {
      totalRecognizedSessions: 0, completedCount: 0, registrationCount: 0, upcomingCount: 0, upcoming: [],
    } });
    if (path === "ai/recommendations") {
      submitted.push(route.request().postDataJSON());
      attempts++;
      if (attempts === 1) return route.fulfill({ status: 400, json: {
        message: "Kiểm tra thời gian rảnh TEST DEMO.", code: "VALIDATION_ERROR",
        fieldErrors: { availableTo: ["Kết thúc phải sau bắt đầu TEST DEMO."] },
      } });
      if (attempts === 2) await waiting;
      if (attempts === 5) return route.fulfill({ status: 503, json: { code: "AI_PROVIDER_UNAVAILABLE", message: "Dịch vụ tạm thời chưa khả dụng TEST DEMO." } });
      return route.fulfill({ json: {
        mode: attempts === 2 ? "Ai" : attempts === 3 ? "Basic" : "Empty",
        fallbackCode: attempts === 3 ? "AI_TIMEOUT" : null,
        message: attempts === 2 ? "AI đã xếp hạng các đợt phù hợp TEST DEMO." : attempts === 3
          ? "Đây là danh sách lọc cơ bản, không phải kết quả xếp hạng AI." : "Không có đợt còn phù hợp TEST DEMO.",
        observedAt: "2030-01-01T00:00:00Z",
        recommendations: attempts === 4 ? [] : [{ reason: "Nằm trong thời gian rảnh TEST DEMO.", activity: {
          id: "test-activity", title: "Chăm sóc cây xanh TEST DEMO", location: "Khu A DEMO",
          startAt: "2030-01-02T01:00:00Z", endAt: "2030-01-02T03:00:00Z", creditSessions: 2, remainingSlots: 1,
          status: "Open",
        } }],
      } });
    }
    return route.fulfill({ json: { items: [], pageNumber: 1, hasMore: false } });
  });
  await page.clock.setFixedTime(new Date("2029-12-30T18:00:00Z"));
  await mockSession(page);
  await page.goto("/login");
  await page.getByLabel("Tên đăng nhập").fill("test.demo");
  await page.getByLabel("Mật khẩu", { exact: true }).fill("test-only-password");
  await page.getByRole("button", { name: "Đăng nhập", exact: true }).click();
  await openSection(page, "Gợi ý phù hợp");
  // Midnight has passed in Việt Nam even when the browser is on UTC.
  await expect(page.locator("#availableFrom")).toHaveValue("2030-01-01");
  await page.getByRole("button", { name: "7 ngày tới" }).click();
  await expect(page.locator("#availableTo")).toHaveValue("2030-01-07");
  await page.getByRole("button", { name: "31/01/2030" }).click();
  await page.getByRole("button", { name: "Tháng sau" }).click();
  await page.getByRole("button", { name: "02/02/2030" }).click();
  await expect(page.locator("#availableFrom")).toHaveValue("2030-01-31");
  await expect(page.locator("#availableTo")).toHaveValue("2030-02-02");
  await expect(page.getByText(/khoảng liên tục/)).toBeVisible();
  await page.getByRole("button", { name: "Ngày mai" }).click();
  await page.getByRole("button", { name: /Buổi chiều/ }).click();
  await expect(page.locator('[name="availableFrom"]')).toHaveValue("2030-01-01T13:00");
  await expect(page.locator('[name="availableTo"]')).toHaveValue("2030-01-01T17:00");
  await fillDateTime(page, "availableTo", "2030-04-03T10:00");
  await page.getByRole("button", { name: "Tìm gợi ý", exact: true }).click();
  await expect(page.locator("#availableTo-error")).toContainText("90 ngày");
  await fillDateTime(page, "availableFrom", "2030-01-02T08:00");
  await fillDateTime(page, "availableTo", "2030-01-02T07:00");
  await page.getByLabel("Sở thích (không bắt buộc)").fill("Cây xanh DEMO");
  const submit = page.getByRole("button", { name: "Tìm gợi ý", exact: true });
  await submit.click();
  await expect(page.locator("#availableTo-error")).toContainText("Giờ kết thúc phải sau");
  expect(submitted).toHaveLength(0);
  await fillDateTime(page, "availableTo", "2030-01-02T09:00");
  await submit.click();
  await expect(page.locator("#availableTo-error")).toHaveText("Kết thúc phải sau bắt đầu TEST DEMO.");
  await expect(page.locator("#availableTo")).toHaveAttribute("aria-invalid", "true");
  await expect(page.locator("#preference")).toHaveValue("Cây xanh DEMO");
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy();

  await page.setViewportSize({ width: 1440, height: 900 });
  const from = page.getByLabel("Rảnh từ", { exact: true });
  const to = page.getByLabel("Rảnh đến", { exact: true });
  await expect(to).toHaveAccessibleDescription("Kết thúc phải sau bắt đầu TEST DEMO.");
  const fromTop = await from.evaluate(input => input.getBoundingClientRect().top);
  const toTop = await to.evaluate(input => input.getBoundingClientRect().top);
  expect(Math.abs(fromTop - toTop)).toBeLessThanOrEqual(1);
  await page.setViewportSize({ width: 390, height: 844 });

  await fillDateTime(page, "availableTo", "2030-01-02T10:00");
  await submit.click();
  await expect(page.getByRole("button", { name: "Đang tìm gợi ý…", exact: true })).toBeDisabled();
  release();
  await expect(page.getByText("AI xếp hạng", { exact: true })).toBeVisible();
  await expect(page.locator("#availableTo-error")).toHaveCount(0);
  await expect(to).toHaveAttribute("aria-invalid", "false");
  await expect(page.getByRole("link", { name: "Xem chi tiết và đăng ký", exact: true })).toHaveAttribute("href", "/student/activities/test-activity");
  expect(submitted[1]).toEqual({ availableFrom: "2030-01-02T01:00:00.000Z", availableTo: "2030-01-02T03:00:00.000Z", preference: "Cây xanh DEMO" });
  await submit.click();
  await expect(page.getByText("Danh sách lọc cơ bản", { exact: true })).toBeVisible();
  await expect(page.getByText("AI phản hồi quá lâu.", { exact: true })).toBeVisible();
  await expect(page.getByText("AI xếp hạng", { exact: true })).toHaveCount(0);
  await submit.click();
  await expect(page.getByText("Không có đợt phù hợp", { exact: true })).toBeVisible();
  await expect(page.getByRole("link", { name: "Xem chi tiết và đăng ký", exact: true })).toHaveCount(0);
  await submit.click();
  await expect(page.getByRole("alert").filter({ hasText: "Dịch vụ tạm thời chưa khả dụng TEST DEMO." })).toBeVisible();
  await expect(submit).toBeEnabled();
  await expect(page.locator("#preference")).toHaveValue("Cây xanh DEMO");
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy();
});
