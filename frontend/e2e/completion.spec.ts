import { expect, test, type Page } from "@playwright/test";

// Test-only API fixtures for the completion flow of the current process (DEMO data, no real backend).
const certificate = {
  id: "cert-1", number: "DEMO-LD-20300105-SV001", totalSessions: 18, requiredSessions: 18,
  issuedAt: "2030-01-05T07:00:00Z", pickupFrom: "2030-01-05T17:00:00Z", collectedAt: null,
};
const row = {
  studentId: "student-1", studentCode: "SV001", fullName: "Sinh viên DEMO", className: "DEMO", faculty: "DEMO",
  totalSessions: 18, requiredSessions: 18, isReduced: false, certificate: null,
};

test("Student dashboard shows progress and the certificate pickup step", async ({ page }) => {
  const errors: string[] = [];
  page.on("pageerror", error => errors.push(error.message));
  await mock(page, "Student", async (path, method) => {
    if (path === "students/me/completion" && method === "GET") return {
      totalRecognizedSessions: 18, completedCount: 6, requiredSessions: 18, remainingSessions: 0,
      standardRequiredSessions: 18, isReduced: false, status: "ReadyForPickup", certificate, reduction: null,
    };
    if (path === "students/me/dashboard") return {
      totalRecognizedSessions: 18, completedCount: 6, registrationCount: 6, upcomingCount: 0, upcoming: [],
      cancelledActivities: [],
    };
  });
  await login(page);
  const card = page.locator("section").filter({ has: page.getByRole("heading", { name: "Tiến độ lao động" }) });
  await expect(card).toContainText("18/18 buổi");
  await expect(card).toContainText("Đã cấp giấy, chờ nhận");
  await expect(card).toContainText("DEMO-LD-20300105-SV001");
  expect(errors).toEqual([]);
});

test("Admin issues a certificate from the eligible list and records the pickup", async ({ page }) => {
  const errors: string[] = [];
  const calls: string[] = [];
  let issued = false;
  page.on("pageerror", error => errors.push(error.message));
  await mock(page, "Admin", async (path, method) => {
    calls.push(method + " " + path);
    if (path === "admin/dashboard") return { studentCount: 1, activityCount: 0, registrationCount: 0, completedCount: 0, recentActivities: [] };
    if (path === "admin/students/student-1/certificate" && method === "POST") { issued = true; return certificate; }
    if (path === "admin/certificates/cert-1/collect" && method === "POST") return { ...certificate, collectedAt: "2030-01-06T01:00:00Z" };
    if (path === "admin/certificates") return { items: issued ? [] : [row], pageNumber: 1, hasMore: false };
  }, (url) => url.searchParams.get("filter") === "ReadyForPickup"
    ? { items: [{ ...row, certificate }], pageNumber: 1, hasMore: false } : undefined);
  await login(page);
  await page.getByRole("link", { name: "Giấy xác nhận" }).click();
  await expect(page.getByRole("heading", { name: "Giấy xác nhận hoàn thành" })).toBeVisible();
  page.on("dialog", dialog => dialog.accept());
  await page.getByRole("button", { name: "Cấp giấy", exact: true }).click();
  await expect(page.getByRole("status").filter({ hasText: "Đã cấp giấy xác nhận cho Sinh viên DEMO." })).toBeVisible();
  await expect(page.getByText("Không có sinh viên nào trong mục này.")).toBeVisible();

  await page.getByRole("tab", { name: "Đã cấp, chờ nhận" }).click();
  await expect(page.getByText("DEMO-LD-20300105-SV001")).toBeVisible();
  await page.getByRole("button", { name: "Đã nhận giấy" }).click();
  await expect(page.getByRole("status").filter({ hasText: "Đã ghi nhận Sinh viên DEMO nhận giấy." })).toBeVisible();
  expect(calls).toContain("POST admin/students/student-1/certificate");
  expect(calls).toContain("POST admin/certificates/cert-1/collect");
  expect(errors).toEqual([]);
});

test("Admin revokes a mistaken certificate with a reason and opens the DEMO print view", async ({ page }) => {
  const errors: string[] = [];
  const bodies: Record<string, unknown> = {};
  let revoked = false;
  page.on("pageerror", error => errors.push(error.message));
  await mock(page, "Admin", async (path, method) => {
    if (path === "admin/dashboard") return { studentCount: 1, activityCount: 0, registrationCount: 0, completedCount: 0,
      recentActivities: [], awaitingCertificateCount: revoked ? 1 : 0 };
    if (path === "admin/certificates/cert-1/revoke" && method === "POST") {
      revoked = true;
      return { ...certificate, revokedAt: "2030-01-05T08:00:00Z", revocationReason: "Sai họ tên DEMO" };
    }
    if (path === "admin/certificates/cert-1" && method === "GET") return {
      certificate: revoked ? { ...certificate, revokedAt: "2030-01-05T08:00:00Z", revocationReason: "Sai họ tên DEMO" } : certificate,
      studentCode: "SV001", fullName: "Sinh viên DEMO", className: "DEMO", faculty: "DEMO", isReduced: false,
    };
    if (path === "admin/certificates") return { items: revoked ? [] : [{ ...row, certificate }], pageNumber: 1, hasMore: false };
  });
  await page.route("**/api/admin/certificates/cert-1/revoke", async route => {
    bodies.revoke = route.request().postDataJSON();
    await route.fallback();
  });
  await login(page);
  await expect(page.getByRole("heading", { name: "Tổng quan", exact: true })).toBeVisible();
  await page.getByRole("link", { name: "Giấy xác nhận" }).click();
  await page.getByRole("tab", { name: "Đã cấp, chờ nhận" }).click();
  await page.getByRole("link", { name: "DEMO-LD-20300105-SV001" }).click();
  const sheet = page.getByRole("article");
  await expect(sheet.getByRole("heading", { name: "Giấy xác nhận hoàn thành lao động" })).toBeVisible();
  await expect(sheet).toContainText("Sinh viên DEMO");
  await expect(sheet).toContainText("DEMO – không có giá trị pháp lý.");
  await expect(page.getByRole("button", { name: "In giấy" })).toBeVisible();
  await page.getByRole("link", { name: "Về danh sách giấy xác nhận" }).click();
  await page.getByRole("tab", { name: "Đã cấp, chờ nhận" }).click();
  page.once("dialog", dialog => dialog.accept("Sai họ tên DEMO"));
  await page.getByRole("button", { name: "Thu hồi", exact: true }).click();
  await expect(page.getByRole("status").filter({ hasText: "Đã thu hồi giấy số DEMO-LD-20300105-SV001." })).toBeVisible();
  expect(bodies.revoke).toEqual({ reason: "Sai họ tên DEMO" });

  await page.getByRole("link", { name: "Tổng quan" }).click();
  await expect(page.getByText("1 sinh viên đã đủ buổi, đang chờ cấp giấy xác nhận.")).toBeVisible();
  expect(errors).toEqual([]);
});

async function login(page: Page) {
  await page.goto("/login");
  await page.getByLabel("Tên đăng nhập").fill("test.demo");
  await page.getByLabel("Mật khẩu", { exact: true }).fill("test-only-password");
  await page.getByRole("button", { name: "Đăng nhập", exact: true }).click();
}

async function mock(page: Page, role: "Student" | "Admin",
  respond: (path: string, method: string) => Promise<unknown>, byQuery?: (url: URL) => unknown) {
  await page.route("**/api/**", async route => {
    const url = new URL(route.request().url());
    const path = url.pathname.replace("/api/", "");
    const method = route.request().method();
    if (path === "auth/login") return route.fulfill({ json: {
      accessToken: "test-only-token", expiresAt: "2030-01-01T00:00:00Z",
      account: { id: "test-" + role, username: "TEST DEMO", role },
    } });
    const special = byQuery?.(url);
    const body = special ?? await respond(path, method);
    return body === undefined
      ? route.fulfill({ status: 404, json: { code: "NOT_FOUND", message: "Không có dữ liệu TEST DEMO." } })
      : route.fulfill({ json: body });
  });
}
