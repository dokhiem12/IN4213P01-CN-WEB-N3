import { expect, test, type Page } from "@playwright/test";

// Exact, distinct API contracts. These test-only fixtures never call a real AI provider.
for (const role of ["Student", "Admin"] as const) {
  for (const populated of [false, true]) {
    test(`${role} dashboard renders its own ${populated ? "populated" : "empty"} API contract without runtime errors`, async ({ page }) => {
      const errors: string[] = [];
      const requests: string[] = [];
      page.on("pageerror", error => errors.push(error.message));
      await page.setViewportSize({ width: 390, height: 844 });
      await mockDashboard(page, role, populated, requests);
      await login(page);
      await expect(page.getByRole("heading", { name: "Tổng quan", exact: true })).toBeVisible();
      const expected = role === "Student" ? "students/me/dashboard" : "admin/dashboard";
      await expect.poll(() => requests.includes(expected)).toBeTruthy();
      await expect(page.getByRole("status").filter({ hasText: "Đang tải dữ liệu" })).toHaveCount(0);
      const scanButton = page.getByRole("button", { name: "Quét QR điểm danh" });
      if (role === "Student") {
        await scanButton.click();
        const scanner = page.getByRole("dialog", { name: "Quét QR điểm danh" });
        await expect(scanner).toBeVisible();
        await scanner.getByText("Đóng", { exact: true }).click();
        await expect(scanner).toHaveCount(0);
        await expect(page.locator(".garden-intro h2")).toHaveText(populated
          ? "Bạn đã tích lũy 3 buổi lao động" : "Chưa có buổi lao động được công nhận");
        await expect(page.locator(".stat").filter({ hasText: "Buổi đã công nhận" }).locator("strong")).toHaveText(populated ? "3" : "0");
        await expect(page.getByRole("heading", { name: "Lịch sắp tới", exact: true })).toBeVisible();
        if (populated) await expect(page.locator(".upcoming-list")).toContainText("STUDENT DEMO ACTIVITY");
        else await expect(page.locator(".upcoming-list")).toHaveCount(0);
        expect(requests).not.toContain("admin/dashboard");
        await expect(page.getByRole("heading", { name: "Đợt được tạo gần đây", exact: true })).toHaveCount(0);
      } else {
        await expect(scanButton).toHaveCount(0);
        await expect(page.locator(".stat").filter({ hasText: "Sinh viên" }).locator("strong")).toHaveText(populated ? "2" : "0");
        await expect(page.getByRole("heading", { name: "Đợt được tạo gần đây", exact: true })).toBeVisible();
        if (populated) await expect(page.locator(".recent-list")).toContainText("ADMIN DEMO ACTIVITY");
        else await expect(page.getByText("Chưa có đợt lao động nào được tạo.", { exact: true })).toBeVisible();
        expect(requests).not.toContain("students/me/dashboard");
      }
      expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth + 1)).toBeTruthy();
      await page.setViewportSize({ width: 320, height: 760 });
      await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth + 1)).toBeTruthy();
      expect(errors).toEqual([]);
    });
  }
  test(`${role} dashboard shows an API error without invented statistics`, async ({ page }) => {
    const errors: string[] = [];
    page.on("pageerror", error => errors.push(error.message));
    await mockDashboard(page, role, false, [], true);
    await login(page);
    await expect(page.getByRole("alert").filter({ hasText: "Không thể tải dashboard TEST DEMO." })).toBeVisible();
    await expect(page.locator(".stat")).toHaveCount(0);
    expect(errors).toEqual([]);
  });
}

async function login(page: Page) {
  await page.goto("/login");
  await page.getByLabel("Tên đăng nhập").fill("test.demo");
  await page.getByLabel("Mật khẩu", { exact: true }).fill("test-only-password");
  await page.getByRole("button", { name: "Đăng nhập", exact: true }).click();
}

async function mockDashboard(page: Page, role: "Student" | "Admin", populated: boolean, requests: string[], fail = false) {
  await page.route("**/api/**", async route => {
    const path = new URL(route.request().url()).pathname.replace("/api/", "");
    if (path === "auth/login") return route.fulfill({ json: {
      accessToken: "test-only-token", expiresAt: "2030-01-01T00:00:00Z",
      account: { id: "test-" + role, username: "TEST DEMO", role },
    } });
    if (path.endsWith("/dashboard")) {
      requests.push(path);
      if (fail) return route.fulfill({ status: 503, json: { code: "TEST_UNAVAILABLE", message: "Không thể tải dashboard TEST DEMO." } });
      return route.fulfill({ json: role === "Student" ? {
        totalRecognizedSessions: populated ? 3 : 0, completedCount: populated ? 1 : 0,
        registrationCount: populated ? 2 : 0, upcomingCount: populated ? 1 : 0,
        upcoming: populated ? [{ id: "registration-demo", activityId: "student-activity-demo", title: "STUDENT DEMO ACTIVITY",
          location: "Khu A DEMO", startAt: "2030-01-02T01:00:00Z", endAt: "2030-01-02T03:00:00Z",
          registeredAt: "2030-01-01T01:00:00Z", status: "Registered", attendance: null, recognizedSessions: null }] : [],
      } : {
        studentCount: populated ? 2 : 0, activityCount: populated ? 1 : 0,
        registrationCount: populated ? 1 : 0, completedCount: 0,
        recentActivities: populated ? [{ id: "admin-activity-demo", title: "ADMIN DEMO ACTIVITY", description: "DEMO", location: "Khu B DEMO",
          startAt: "2030-01-02T01:00:00Z", endAt: "2030-01-02T03:00:00Z", creditSessions: 2,
          capacity: 2, registeredCount: 1, remainingSlots: 1, status: "Open", registrationBlockCode: null }] : [],
      } });
    }
    return route.fulfill({ status: 404, json: { message: "Unexpected TEST route: " + path } });
  });
}
