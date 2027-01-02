import { expect, test, type Page } from "@playwright/test";
import { openSection } from "./open-section";
import { mockSession } from "./mock-session";

// All responses in this suite are test-only DEMO fixtures.
async function openWeek(page: Page) {
  const activities = [7, 8, 10, 13, 14].map(hour => ({
    id: "demo-" + hour, title: "Đợt DEMO " + hour, description: "TEST", location: "Khu A DEMO",
    startAt: new Date(Date.UTC(2030, 0, 1, hour - 7)).toISOString(),
    endAt: new Date(Date.UTC(2030, 0, 1, hour - 6)).toISOString(),
    capacity: 8, remainingSlots: 4, creditSessions: 2, status: "Open", phase: "Open",
    selfCancellationDeadline: "2029-12-31T00:00:00Z", observedAt: "2029-12-31T21:00:00Z",
    registrationBlockCode: null,
  }));
  const posts: string[] = [];
  await page.route("**/api/**", async route => {
    const url = new URL(route.request().url());
    const path = url.pathname.replace("/api/", "");
    const params = url.searchParams;
    if (path === "auth/login") return route.fulfill({ json: {
      accessToken: "test-only", expiresAt: "2031-02-01T00:00:00Z",
      account: { id: "demo", username: "TEST DEMO", role: "Student" },
    } });
    if (path === "students/me/dashboard") return route.fulfill({ json: {
      totalRecognizedSessions: 3, completedCount: 1, registrationCount: 2, upcomingCount: 0, upcoming: [],
    } });
    if (path === "students/me/completion") return route.fulfill({ json: {
      totalRecognizedSessions: 3, requiredSessions: 12, remainingSessions: 9, status: "InProgress", isReduced: true,
    } });
    if (path === "students/me/registrations" && params.get("status") === "Registered")
      return route.fulfill({ json: { items: [{ id: "reg", activityId: "demo-7", creditSessions: 2 }], hasMore: false } });
    if (path === "activities" && params.get("from") === "2030-01-01" && params.get("to") === "2030-01-07") {
      const pageNumber = Number(params.get("page"));
      const matching = activities.filter(a => a.title.includes(params.get("search") ?? "") &&
        (!params.get("status") || params.get("status") === a.status));
      return route.fulfill({ json: { items: matching.slice((pageNumber - 1) * 2, pageNumber * 2),
        pageNumber, hasMore: pageNumber * 2 < matching.length } });
    }
    if (path.startsWith("activities/") && route.request().method() === "POST") {
      posts.push(path);
      return route.fulfill({ status: 409, json: { message: "Đợt đã hết chỗ DEMO." } });
    }
    const item = activities.find(a => path === "activities/" + a.id);
    if (item) return route.fulfill({ json: { ...item, registrationBlockCode: item.id === "demo-8" ? "SCHEDULE_CONFLICT" : null } });
    return route.fulfill({ json: { items: [], hasMore: false } });
  });
  await mockSession(page);
  await page.goto("/login");
  await page.getByLabel("Tên đăng nhập").fill("test.demo");
  await page.getByLabel("Mật khẩu", { exact: true }).fill("test-only-password");
  await page.getByRole("button", { name: "Đăng nhập", exact: true }).click();
  await openSection(page, "Đợt lao động");
  await page.clock.setFixedTime(new Date("2029-12-31T17:15:00Z"));
  await page.getByRole("button", { name: "Lịch tuần" }).click();
  await expect(page.locator(".week-summary")).toContainText("đăng ký 3 đợt");
  return posts;
}

test("Weekly view merges pages, supports mobile overflow and never confirms a failed registration", async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 800 });
  const posts = await openWeek(page);
  const morning = page.getByRole("group", { name: "Sáng 01/01/2030" });
  await expect(morning.locator(".week-event")).toHaveCount(2);
  await expect(morning).toContainText("Đã đăng ký");
  await expect(morning).toContainText("Trùng lịch");
  await expect(page.getByRole("group", { name: "Chiều 01/01/2030" }).locator(".week-event")).toHaveCount(2);
  await expect(page.locator(".week-credits")).toContainText("Mục tiêu 12 buổi");
  await morning.getByText("+1 đợt khác").click();
  await expect(page.getByRole("dialog").locator(".week-option")).toHaveCount(3);
  await page.keyboard.press("Escape");
  await expect(page.getByRole("dialog")).toHaveCount(0);
  await morning.getByText("+1 đợt khác").click();
  await page.getByRole("dialog").getByText("Đợt DEMO 10").click();
  await expect(page.locator(".week-selected h3")).toHaveText("Đợt DEMO 10");
  const register = page.getByRole("button", { name: "Đăng ký đợt này" });
  let prompt = "";
  page.once("dialog", async dialog => { prompt = dialog.message(); await dialog.dismiss(); });
  await register.click();
  expect(prompt).toContain("không thể tự hủy");
  expect(posts).toEqual([]);
  page.once("dialog", dialog => dialog.accept());
  await register.click();
  await expect(page.locator(".activity-week").getByRole("alert")).toContainText("Đợt đã hết chỗ DEMO.");
  await expect(morning.locator(".week-event")).toHaveCount(2);
  expect(posts).toEqual(["activities/demo-10/registrations"]);
  await expect(page.locator(".activity-week .success")).toHaveCount(0);
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBeTruthy();
});

test("Weekly filters, date navigation, detail return and list mode", async ({ page }) => {
  await openWeek(page);
  await page.getByRole("button", { name: "Tuần sau" }).click();
  await expect(page.locator(".week-toolbar")).toContainText("08/01/2030");
  await expect(page.getByText("Không có đợt phù hợp trong 7 ngày này.")).toBeVisible();
  await page.getByRole("button", { name: "Hôm nay" }).click();
  await page.getByLabel("Tìm tên đợt").fill("DEMO 13");
  await page.getByRole("button", { name: "Tìm kiếm" }).click();
  await expect(page.locator(".week-event")).toHaveCount(1);
  await page.locator(".week-selected").getByText("Xem chi tiết").click();
  await page.getByRole("link", { name: "Về lịch tuần" }).click();
  await expect(page.getByLabel("Tìm tên đợt")).toHaveValue("DEMO 13");
  await expect(page.locator(".week-event")).toHaveCount(1);
  await page.getByLabel("Trạng thái", { exact: true }).selectOption("Closed");
  await expect(page.locator(".week-event")).toHaveCount(0);
  await page.getByRole("button", { name: "Danh sách", exact: true }).click();
  await expect(page.locator(".activity-week")).toHaveCount(0);
  await expect(page.getByLabel("Trạng thái", { exact: true })).toHaveValue("Closed");
});
