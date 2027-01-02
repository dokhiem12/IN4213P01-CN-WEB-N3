import { expect, test, type Page } from "@playwright/test";
import { mockSession } from "./mock-session";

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
    if (path === "students/me/registrations") return {
      items: Array.from({ length: 6 }, (_, i) => ({
        id: "reg-" + i, activityId: "activity-" + i, title: "Chăm sóc cây DEMO " + i,
        startAt: `2029-12-1${i}T01:00:00Z`, recognizedSessions: 3,
      })),
    };
  });
  await login(page);
  await expect(page.locator(".garden-intro")).toContainText("06/01/2030");
  await expect(page.locator(".garden-intro h2")).toHaveText("Bạn đã tích lũy 18 buổi lao động");
  const journal = page.getByRole("region", { name: "Nhật ký lao động" });
  await expect(journal.getByRole("link", { name: /Chăm sóc cây DEMO/ })).toHaveCount(6);
  await expect(journal.locator('.activity-cover[data-topic="gardening"]')).toHaveCount(6);
  const entries = journal.getByRole("listitem");
  await expect(entries).toHaveCount(6);
  await expect(entries.getByText("3 buổi", { exact: true })).toHaveCount(6);
  await expect(entries.first()).toContainText("10/12");
  for (const width of [1536, 390]) {
    await page.setViewportSize({ width, height: 844 });
    const rows = await entries.evaluateAll(items => items.map(item => item.getBoundingClientRect().toJSON()));
    for (const [i, row] of rows.entries()) {
      expect(row.left).toBe(rows[0].left);
      if (i > 0) expect(row.top).toBeGreaterThanOrEqual(rows[i - 1].bottom);
    }
  }
  await expect(journal.getByRole("link", { name: "Chăm sóc cây DEMO 5" })).toHaveAttribute("href", "/student/activities/activity-5");
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy();
  const card = page.locator("section").filter({ has: page.getByRole("heading", { name: "Tiến độ lao động" }) });
  await expect(card).toContainText("18/18 buổi");
  await expect(card).toContainText("Đã cấp giấy, chờ nhận");
  await expect(card).toContainText("DEMO-LD-20300105-SV001");
  expect(errors).toEqual([]);
});

test("Journal matches activity names, then location, with a campus fallback", async ({ page }) => {
  const examples = [
    ["Vệ sinh khu vực chung", "Khu A", "cleaning"],
    ["Vệ sinh sân trường", "Khu B", "courtyard"],
    ["Chăm sóc vườn cây", "Khu C", "gardening"],
    ["Vệ sinh thư viện", "Khu D", "library"],
    ["Dọn khu sinh hoạt chung", "Khu E", "lounge"],
    ["VE SINH GIANG-ĐUONG", "Khu F", "classroom"],
    ["Chuẩn bị sân khấu", "Khu G", "event"],
    ["Vận chuyển bàn ghế", "Khu H", "moving"],
    ["Thu gom rác sân trường", "Khu I", "recycling"],
    ["Hỗ trợ khoa", "THU VIEN", "library"],
    ["Hỗ trợ khoa", "Khu K", "campus"],
  ];
  for (const batch of [examples.slice(0, 6), examples.slice(6)]) {
    const items = batch.map(([title, location], i) => ({
      id: "reg-" + i, activityId: "activity-" + i, title: title + " (DEMO)", location,
      startAt: `2029-12-1${i}T01:00:00Z`, recognizedSessions: i === 0 ? 0.5 : 1,
    }));
    await mock(page, "Student", async path => {
      if (path === "students/me/dashboard") return {
        totalRecognizedSessions: items.length - 0.5, completedCount: items.length,
        registrationCount: items.length, upcomingCount: 0, upcoming: [],
      };
      if (path === "students/me/registrations") return { items };
    });
    const imageResponse = page.waitForResponse(response => response.url().endsWith("/activity-journal.webp"));
    await login(page);
    expect((await imageResponse).ok()).toBeTruthy();
    const journal = page.getByRole("region", { name: "Nhật ký lao động" });
    await expect(journal.locator(".activity-cover")).toHaveCount(batch.length);
    await expect(journal).toContainText("0,5 buổi");
    for (const [index, [, , topic]] of batch.entries()) {
      const cover = journal.locator(".activity-cover").nth(index);
      await expect(cover).toHaveAttribute("data-topic", topic);
      await expect(cover).toBeVisible();
      const image = await cover.evaluate(el => getComputedStyle(el, el.dataset.topic === "campus" ? null : "::before").backgroundImage);
      expect(image).toContain(topic === "campus" ? "garden-campus.webp" : "activity-journal.webp");
    }
    await page.unrouteAll();
  }
});

test("Student garden separates partial credit and planned sessions", async ({ page }) => {
  await mock(page, "Student", async path => {
    if (path === "students/me/completion") return {
      totalRecognizedSessions: 1.5, completedCount: 1, requiredSessions: 12, remainingSessions: 10.5,
      standardRequiredSessions: 18, isReduced: true, status: "InProgress", certificate: null,
    };
    if (path === "students/me/dashboard") return {
      totalRecognizedSessions: 1.5, completedCount: 1, registrationCount: 2, upcomingCount: 1,
      upcoming: [{ id: "reg-1", activityId: "activity-1", title: "Đợt DEMO", location: "Khu A DEMO",
        startAt: "2030-02-01T01:00:00Z", endAt: "2030-02-01T04:00:00Z", creditSessions: 3 }],
    };
  });
  await login(page);
  await expect(page.locator(".garden-tree-grown")).toHaveCount(1);
  await expect(page.locator(".garden-tree-young")).toHaveCount(1);
  await expect(page.locator(".garden-tree-planned")).toHaveCount(3);
  await expect(page.locator(".garden-tree-empty")).toHaveCount(7);
  await expect(page.locator(".garden-stats")).toContainText("1,5");
  await expect(page.locator(".garden-intro h2")).toHaveText("Bạn đã tích lũy 1,5 buổi lao động");
  await expect(page.locator(".garden-intro p")).toContainText("cần thêm 10,5 buổi");
  await expect(page.locator(".progress-summary")).toContainText("1,5/12 buổi");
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
      studentCode: "SV001", fullName: "Sinh viên DEMO", className: "DEMO", faculty: "DEMO", isReduced: false, gender: "Male",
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
  await expect(sheet.getByRole("heading", { name: "BẢN XÁC NHẬN HOÀN THÀNH LAO ĐỘNG" })).toBeVisible();
  await expect(sheet).toContainText("Phòng Thiết bị và XDCB");
  await expect(sheet).toContainText("Tổ Quản trị và Môi trường");
  await expect(sheet).toContainText("CỘNG HÒA XÃ HỘI CHỦ NGHĨA VIỆT NAM");
  await expect(sheet).toContainText("Sinh viên DEMO");
  await expect(sheet.getByTestId("certificate-male-count")).toHaveText("01");
  await expect(sheet).toContainText("18 buổi");
  await expect(sheet).toContainText("Đồng Tháp, ngày 05 tháng 01 năm 2030");
  await expect(sheet).toContainText("Đại diện ký tên");
  await expect(sheet).toContainText("Người xác nhận");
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

test("Certificate print template renders reduced target, blank gender when unset, and revoked status", async ({ page }) => {
  await mock(page, "Admin", async (path) => {
    if (path === "admin/dashboard") return { studentCount: 1, activityCount: 0, registrationCount: 0, completedCount: 0, recentActivities: [] };
    if (path === "admin/certificates/cert-reduced") return {
      certificate: {
        ...certificate,
        id: "cert-reduced",
        number: "DEMO-LD-20300105-SV002-01",
        totalSessions: 10.5,
        requiredSessions: 10,
        revokedAt: "2030-01-05T09:30:00Z",
        revocationReason: "Cấp nhầm lớp DEMO",
      },
      studentCode: "SV002",
      fullName: "Nguyễn Trần Minh Phương Anh DEMO Tên Rất Dài Để Kiểm Tra Xuống Dòng",
      className: "CNTT-K24",
      faculty: "Công nghệ thông tin",
      isReduced: true,
      gender: null,
    };
  });
  await login(page);
  await page.goto("/admin/certificates/cert-reduced");
  const sheet = page.getByRole("article");
  await expect(sheet.getByRole("heading", { name: "BẢN XÁC NHẬN HOÀN THÀNH LAO ĐỘNG" })).toBeVisible();
  await expect(sheet.getByRole("alert")).toContainText("ĐÃ THU HỒI");
  await expect(sheet.getByRole("alert")).toContainText("Cấp nhầm lớp DEMO");
  await expect(sheet.getByTestId("certificate-male-count")).toHaveText("");
  await expect(sheet).toContainText("10,5 buổi");
  await expect(sheet).toContainText("10 buổi (áp dụng mức giảm lao động)");
  for (const width of [320, 390]) {
    await page.setViewportSize({ width, height: 760 });
    const name = sheet.locator(".certificate-fullname");
    await expect(name).toBeVisible();
    expect((await name.boundingBox())!.width).toBeGreaterThan(200);
    expect(await sheet.evaluate(element => element.scrollWidth <= element.clientWidth)).toBe(true);
  }
  await page.emulateMedia({ media: "print" });
  await expect(sheet.locator(".certificate-fields")).toHaveCSS("display", "grid");
  await expect(sheet).toContainText("DEMO – không có giá trị pháp lý.");
});

async function login(page: Page) {
  await mockSession(page);
  await page.goto("/login");
  await page.getByLabel("Tên đăng nhập").fill("test.demo");
  await page.getByLabel("Mật khẩu", { exact: true }).fill("test-only-password");
  await page.getByRole("button", { name: "Đăng nhập", exact: true }).click();
  await expect(page.getByRole("heading", { name: "Tổng quan", exact: true })).toBeVisible();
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
