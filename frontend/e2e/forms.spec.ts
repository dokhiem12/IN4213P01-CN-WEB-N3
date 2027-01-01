import { fillDateTime } from "./date-time";
import { expect, test, type Page, type Route } from "@playwright/test";
import { openSection } from "./open-section";
import { mockSession } from "./mock-session";

// UI regression tests with explicitly mocked APIs. No real records are created.
async function loginAdmin(page: Page, handle: (route: Route, path: string) => Promise<boolean>) {
  await page.route("**/api/**", async (route) => {
    const path = new URL(route.request().url()).pathname.replace("/api/", "");
    if (await handle(route, path)) return;
    let data: unknown = { items: [], pageNumber: 1, hasMore: false };
    const account = { id: "test-admin", username: "TEST DEMO", role: "Admin" };
    if (path === "auth/login")
      data = { accessToken: "test-only-token", expiresAt: "2030-01-01T00:00:00Z", account };
    if (path === "admin/dashboard")
      data = { studentCount: 0, activityCount: 0, registrationCount: 0, completedCount: 0, recentActivities: [] };
    if (path === "admin/catalog/faculties")
      data = [
        { id: "fac-1", name: "DEMO", isActive: true, createdAt: "2030-01-01T00:00:00Z" },
        { id: "fac-2", name: "Khoa TEST DEMO", isActive: true, createdAt: "2030-01-01T00:00:00Z" },
      ];
    if (path === "admin/catalog/classes")
      data = [
        { id: "cls-1", facultyId: "fac-1", facultyName: "DEMO", name: "TEST", isActive: true, createdAt: "2030-01-01T00:00:00Z" },
        { id: "cls-2", facultyId: "fac-2", facultyName: "Khoa TEST DEMO", name: "TEST2", isActive: true, createdAt: "2030-01-01T00:00:00Z" },
      ];
    await route.fulfill({ json: data });
  });
  await mockSession(page);
  await page.goto("/login");
  await page.getByLabel("Tên đăng nhập").fill("test.demo");
  await page.getByLabel("Mật khẩu", { exact: true }).fill("test-only-password");
  await page.getByRole("button", { name: "Đăng nhập", exact: true }).click();
  await expect(page.getByRole("heading", { name: "Tổng quan", exact: true })).toBeVisible();
}

test("Student form shows field errors, preserves input and supports retry", async ({ page }) => {
  let attempts = 0;
  await loginAdmin(page, async (route, path) => {
    if (path !== "admin/students" || route.request().method() !== "POST") return false;
    attempts++;
    await route.fulfill(attempts === 1 ? {
      status: 400,
      json: { code: "VALIDATION_ERROR", message: "Vui lòng kiểm tra dữ liệu đã nhập.",
        fieldErrors: { faculty: ["Khoa không hợp lệ TEST DEMO."] } },
    } : { status: 201, json: { id: "test-only-student" } });
    return true;
  });
  await openSection(page, "Sinh viên");
  await page.getByRole("link", { name: "Thêm sinh viên", exact: true }).click();
  await expect(page.getByLabel("Mã sinh viên")).toHaveAttribute("maxlength", "40");
  await expect(page.getByLabel("Tên đăng nhập")).toHaveAttribute("maxlength", "100");
  await expect(page.getByLabel("Mật khẩu ban đầu")).toHaveAttribute("maxlength", "256");
  for (const [name, value] of Object.entries({ studentCode: "TESTDEMO", username: "test.demo",
    initialPassword: "test-only-password", fullName: "Sinh viên TEST DEMO" }))
    await page.locator("#" + name).fill(value);
  await page.locator("#faculty").selectOption("DEMO");
  await page.locator("#className").selectOption("TEST");
  await page.getByRole("button", { name: "Lưu thông tin", exact: true }).click();
  await expect(page.locator("#faculty")).toHaveAttribute("aria-invalid", "true");
  await expect(page.locator("#faculty")).toHaveAttribute("aria-describedby", "faculty-error");
  await expect(page.locator("#faculty-error")).toHaveText("Khoa không hợp lệ TEST DEMO.");
  await expect(page.locator("#fullName")).toHaveValue("Sinh viên TEST DEMO");
  await expect(page.getByRole("button", { name: "Lưu thông tin", exact: true })).toBeEnabled();
  await page.locator("#faculty").selectOption("Khoa TEST DEMO");
  await page.locator("#className").selectOption("TEST2");
  await page.getByRole("button", { name: "Lưu thông tin", exact: true }).click();
  await expect(page).toHaveURL(/\/admin\/students$/);
  expect(attempts).toBe(2);
});

test("Activity form converts Vietnam time and displays backend validation", async ({ page }) => {
  let submitted: Record<string, unknown> | undefined;
  await loginAdmin(page, async (route, path) => {
    if (path !== "admin/activities" || route.request().method() !== "POST") return false;
    submitted = route.request().postDataJSON();
    await route.fulfill({ status: 400,
      json: { code: "VALIDATION_ERROR", message: "Vui lòng kiểm tra dữ liệu đã nhập.",
        fieldErrors: { creditSessions: ["Kiểm tra số buổi công nhận TEST DEMO."] } } });
    return true;
  });
  await openSection(page, "Đợt lao động");
  await page.getByRole("link", { name: "Tạo đợt lao động", exact: true }).click();
  await fillDateTime(page, "registrationDeadline", "2029-12-31T23:59");
  await expect(page.locator('[name="registrationDeadline"]')).toHaveValue("2029-12-31T23:59");
  await page.getByRole("button", { name: "Xóa hạn" }).click();
  await expect(page.locator('[name="registrationDeadline"]')).toHaveValue("");
  await expect(page.locator("#capacity")).toHaveAttribute("min", "1");
  await expect(page.locator("#capacity")).toHaveAttribute("step", "1");
  for (const [name, value] of Object.entries({ title: "TEST DEMO", description: "Công việc TEST DEMO",
    location: "Địa điểm DEMO", startAt: "2030-01-01T08:00", endAt: "2030-01-01T10:00", capacity: "2", creditSessions: "3" })) {
    if (name === "startAt" || name === "endAt") await fillDateTime(page, name, value);
    else await page.locator("#" + name).fill(value);
  }
  await page.getByRole("button", { name: "Lưu thông tin", exact: true }).click();
  await expect(page.locator("#creditSessions-error")).toHaveText("Kiểm tra số buổi công nhận TEST DEMO.");
  expect(submitted).toMatchObject({ startAt: "2030-01-01T01:00:00.000Z", endAt: "2030-01-01T03:00:00.000Z",
    capacity: 2, creditSessions: 3 });
  await expect(page.locator("#creditSessions")).toHaveAttribute("aria-invalid", "true");
  await expect(page.locator("#title")).toHaveValue("TEST DEMO");
});

test("API 401 clears the session and returns the user to login", async ({ page }) => {
  await loginAdmin(page, async (route, path) => {
    if (path !== "admin/students") return false;
    await route.fulfill({ status: 401, json: { code: "UNAUTHENTICATED", message: "Phiên đăng nhập hết hạn TEST DEMO." } });
    return true;
  });
  await openSection(page, "Sinh viên");
  await expect(page).toHaveURL(/\/login$/);
  await expect(page.getByRole("button", { name: "Đăng nhập", exact: true })).toBeVisible();
  await expect(page.getByRole("navigation")).toHaveCount(0);
});

test("Cả thanh tiêu đề mở trang tạo đợt trên máy tính và điện thoại", async ({ page }) => {
  await loginAdmin(page, async () => false);
  await openSection(page, "Đợt lao động");
  const banner = page.getByRole("link", { name: "Tạo đợt lao động", exact: true });
  for (const width of [1440, 768, 320]) {
    await page.setViewportSize({ width, height: 800 });
    await expect(banner.getByRole("heading", { name: "Đợt lao động" })).toBeVisible();
    const bounds = (await banner.boundingBox())!;
    const filter = (await page.locator(".filter-card").boundingBox())!;
    expect(Math.abs(bounds.width - filter.width)).toBeLessThan(1);
    expect(bounds.y + bounds.height).toBeLessThan(filter.y);
    expect(await banner.evaluate(el => el.scrollWidth <= el.clientWidth)).toBe(true);
  }
  await banner.getByRole("heading").click();
  await expect(page).toHaveURL(/\/admin\/activities\/new$/);
  await page.goBack();
  await page.setViewportSize({ width: 1440, height: 800 });
  await banner.click();
  await expect(page).toHaveURL(/\/admin\/activities\/new$/);
});

test("Bộ lọc đợt hiển thị màu theo trạng thái và giữ từ khóa tìm kiếm", async ({ page }) => {
  const queries: URLSearchParams[] = [];
  await loginAdmin(page, async (route, path) => {
    if (path === "admin/activities") queries.push(new URL(route.request().url()).searchParams);
    return false;
  });
  await openSection(page, "Đợt lao động");
  const filter = page.getByRole("combobox", { name: "Trạng thái" });
  await expect(filter).toHaveValue("");
  await expect(page.getByRole("link", { name: "Tạo đợt lao động", exact: true })).toHaveAttribute("href", "/admin/activities/new");
  await page.getByRole("searchbox", { name: "Tìm tên đợt" }).fill("thư viện");
  await page.getByRole("button", { name: "Tìm kiếm" }).click();
  await expect.poll(() => queries.at(-1)?.get("search")).toBe("thư viện");
  const colors = new Set<string>();
  for (const status of ["Draft", "Open", "Closed", "Completed", "Cancelled", ""]) {
    await filter.selectOption(status);
    await expect.poll(() => queries.at(-1)?.get("status")).toBe(status || null);
    expect(queries.at(-1)?.get("search")).toBe("thư viện");
    expect(queries.at(-1)?.get("page")).toBe("1");
    const color = await filter.evaluate(el => getComputedStyle(el).color);
    await expect(filter.locator("option:checked")).toHaveCSS("color", color);
    colors.add(color);
  }
  expect(colors.size).toBe(6);
});

test("Cancelling the Excel picker leaves the import dialog open until Escape", async ({ page }) => {
  await loginAdmin(page, async () => false);
  await page.locator("a.stat").filter({ hasText: "Sinh viên" }).click();
  await page.getByRole("button", { name: "Nhập từ Excel", exact: true }).click();
  const input = page.locator("#student-import-file");
  await input.evaluate(element => element.dispatchEvent(new Event("cancel", { bubbles: true })));
  await expect(input).toBeVisible();
  await page.keyboard.press("Escape");
  await expect(input).toHaveCount(0);
});
