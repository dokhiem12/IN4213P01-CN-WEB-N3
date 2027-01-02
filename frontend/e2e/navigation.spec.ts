import { expect, test, type Page } from "@playwright/test";

// DEMO fixtures. Start with a restored cookie session so reload and Back exercise the real router.
async function openDashboard(page: Page, role: "Admin" | "Student") {
  let ended = false;
  let attempts = 0;
  const student = { id: "sv1", schoolEmail: "demo.long.school.email.for.mobile@example.test", studentCode: "DEMO001", fullName: "Sinh viên DEMO", className: "DEMO", faculty: "DEMO" };
  const activity = { id: "a1", title: "Đợt nháp DEMO", location: "DEMO", status: "Draft", capacity: 5, remainingSlots: 5,
    startAt: "2030-01-01T00:00:00Z", endAt: "2030-01-01T02:00:00Z" };
  const progress = { totalRecognizedSessions: 0, requiredSessions: 18, remainingSessions: 18, status: "InProgress" };
  await page.route("**/api/**", async route => {
    const url = new URL(route.request().url());
    const path = url.pathname.slice(5);
    const list = (items: unknown[]) => route.fulfill({ json: { items, pageNumber: 1, hasMore: false } });
    if (path === "auth/me") return ended ? route.fulfill({ status: 401, json: {} })
      : route.fulfill({ json: { id: "demo", username: "DEMO", role } });
    if (path === "auth/logout") {
      if (++attempts === 1) return route.fulfill({ status: 429, json: { message: "DEMO" } });
      ended = true;
      return route.fulfill({ status: 204 });
    }
    if (path === "admin/dashboard") return route.fulfill({ json: { studentCount: 1, activityCount: 1,
      registrationCount: 0, completedCount: 0, recentActivities: [activity] } });
    if (path === "students/me/dashboard") return route.fulfill({ json: { ...progress,
      registrationCount: 0, completedCount: 0, upcomingCount: 0, upcoming: [] } });
    if (path.endsWith("/completion")) return route.fulfill({ json: progress });
    if (path === "admin/students") return list([student]);
    if (path === "admin/catalog/faculties" || path === "admin/catalog/classes") return route.fulfill({ json: [] });
    if (path === "admin/students/sv1" || path === "students/me") return route.fulfill({ json: student });
    const participant = { studentId: student.id, studentCode: student.studentCode, fullName: student.fullName };
    if (path === "admin/activities/a2") return route.fulfill({ json: { ...activity, id: "a2", status: "Completed" } });
    if (path === "admin/activities/a2/registrations") return list([{
      ...participant, id: "registration-1", status: "Completed", registeredAt: activity.startAt, recognizedSessions: 1,
    }]);
    if (path === "admin/feedback") return list([{
      ...participant, id: "feedback-1", submittedAt: activity.startAt, message: "Góp ý DEMO",
    }]);
    if (path === "admin/reports/labor") return route.fulfill({ json: {
      year: 2030, byFaculty: [], byClass: [], byCohort: [],
      monthly: Array.from({ length: 12 }, (_, index) => ({ month: index + 1, participatedCount: index === 11 ? 1 : 0 })),
      summary: { totalStudents: 1, completedStudents: 0, incompleteStudents: 1, noPolicyStudents: 0 },
      outcomes: { completed: 1, absent: 0, cancelled: 0, pending: 0, finalized: 1, completionRate: 100,
        absenceRate: 0, cancellationRate: 0 },
      options: { faculties: [], classes: [], cohorts: [] },
      students: { items: [{ ...participant, className: "DEMO", faculty: "DEMO", totalSessions: 1,
        requiredSessions: 18, missingSessions: 17 }], pageNumber: 1, hasMore: false },
    } });
    if (path === "notices") return list([1, 2, 3].map(id => ({ id: "n" + id, title: "Tin DEMO " + id,
      content: "Nội dung " + id, publishedAt: "2030-01-01", expiresOn: "2030-02-01" })));
    if (path === "notifications/unread-count") return route.fulfill({ json: { unreadCount: 1 } });
    if (path === "notifications") return route.fulfill({ json: { unreadCount: 1, items: [{
      id: "notice", title: "Thông báo DEMO", message: "Nội dung", createdAt: "2030-01-01T00:00:00Z", isRead: false,
    }] } });
    return list([]);
  });
  await page.goto("/" + role.toLowerCase() + "/dashboard");
  await expect(page.locator("a.stat")).toHaveCount(4);
}

test("Admin metrics, draft and student profile preserve the searched list", async ({ page }) => {
  await openDashboard(page, "Admin");
  await expect(page.locator(".recent-list")).not.toContainText("Điểm danh");
  await expect(page.locator(".recent-list .btn")).toHaveAttribute("href", "/admin/activities/a1");
  await expect(page.locator("a.stat").nth(1)).toHaveAttribute("href", "/admin/activities");
  for (const completed of [true, false]) {
    const request = page.waitForRequest(r => r.url().includes("admin/dashboard/registrations?completedOnly=" + completed));
    await page.locator("a.stat").nth(completed ? 3 : 2).click();
    await request;
    await expect(page.locator("h1")).toHaveText(completed ? "Lượt hoàn thành" : "Lượt đăng ký");
    await page.goBack();
  }
  await page.locator("a.stat").first().click();
  const search = page.getByRole("searchbox");
  await search.fill("DEMO001");
  await expect(page).toHaveURL(/students\?search=DEMO001$/);
  await page.getByRole("link", { name: "DEMO001", exact: true }).click();
  await expect(page.locator("h1")).toHaveText("Sinh viên DEMO");
  for (const width of [320, 390]) {
    await page.setViewportSize({ width, height: 760 });
    const email = page.locator(".profile-email dd");
    await expect(email).toBeVisible();
    expect(await email.evaluate(el => el.scrollWidth <= el.clientWidth)).toBe(true);
    const tabs = page.getByRole("tablist");
    await expect(tabs.getByRole("tab")).toHaveCount(6);
    expect(await tabs.evaluate(el => el.scrollWidth <= el.clientWidth)).toBe(true);
  }
  await page.goBack();
  await expect(search).toHaveValue("DEMO001");
});

test("Attendance, report and feedback open the student profile using the student ID", async ({ page }) => {
  await openDashboard(page, "Admin");
  for (const section of ["activities/a2/registrations", "labor-report", "feedback"]) {
    await page.goto("/admin/" + section);
    const link = page.locator("main").getByRole("link", { name: /DEMO001/ });
    await expect(link).toHaveAttribute("href", "/admin/students/sv1");
    if (section === "labor-report") {
      await expect(page.getByRole("link", { name: "Sinh viên DEMO" })).toHaveAttribute("href", "/admin/students/sv1");
    }
    await link.click();
    await expect(page).toHaveURL(/\/admin\/students\/sv1$/);
    await expect(page.locator("main h1")).toHaveText("Sinh viên DEMO");
  }
});

test("Student metrics and available activities open the matching filter and notices focus the selected item", async ({ page }) => {
  await openDashboard(page, "Student");
  for (const [index, view] of ["Credited", "Participations", "Completed", "Upcoming"].entries()) {
    const request = page.waitForRequest(r => r.url().includes("students/me/registrations?") && new URL(r.url()).searchParams.get("view") === view);
    await page.locator("a.stat").nth(index).click();
    await request;
    await expect(page.getByRole("combobox")).toHaveValue(view);
    await page.goBack();
  }
  const available = page.waitForRequest(r => r.url().includes("activities?search=") && r.url().includes("availableOnly=true"));
  await page.locator(".open-activities .panel-link").click();
  await available;
  await expect(page.getByLabel("Trạng thái")).toHaveValue("Available");
  await page.goBack();
  await page.getByRole("link", { name: "Tin DEMO 3" }).click();
  await expect(page.locator('.notice-cards li[aria-current="true"]')).toBeFocused();
  await expect(page.locator('.notice-cards li[aria-current="true"]')).toContainText("Nội dung 3");
});

for (const role of ["Admin", "Student"] as const) {
  test(role + " mobile drawer keeps focus, bell fits and avatar opens profile", async ({ page }) => {
    await page.setViewportSize({ width: 390, height: 760 });
    await openDashboard(page, role);
    const menu = page.locator(".mobile-menu-btn");
    await menu.press("Enter");
    await expect(page.locator(".mobile-menu-close")).toBeFocused();
    for (const key of ["Shift+Tab", "Tab", "Tab", "Tab"]) {
      await page.keyboard.press(key);
      await expect(page.locator(".portal-sidebar :focus")).toHaveCount(1);
    }
    await page.keyboard.press("Escape");
    await expect(menu).toBeFocused();
    await page.locator(".notification-trigger").click();
    const panel = page.locator(".notification-popover");
    await expect(panel.locator(".notification-item")).toBeVisible();
    for (const width of [320, 360, 390, 430, 768, 1366]) {
      await page.setViewportSize({ width, height: 640 });
      const box = (await panel.boundingBox())!;
      expect(box.x).toBeGreaterThanOrEqual(0);
      expect(box.x + box.width).toBeLessThanOrEqual(width);
      expect(box.y + box.height).toBeLessThanOrEqual(640);
    }
    await page.keyboard.press("Escape");
    await page.locator("header a.user").click();
    await expect(page.locator("h1")).toHaveText(role === "Admin" ? "Tài khoản cán bộ" : "Hồ sơ sinh viên");
  });
}

test("Failed logout keeps the session visible until retry succeeds, even after reload", async ({ page }) => {
  await openDashboard(page, "Admin");
  const logout = page.getByRole("button", { name: "Đăng xuất" });
  await logout.click();
  await expect(page.locator(".logout-error")).toContainText("Chưa xác nhận");
  await expect(page).toHaveURL(/admin\/dashboard$/);
  await logout.click();
  await expect(page).toHaveURL(/login$/);
  await page.reload();
  await expect(page.getByLabel("Tên đăng nhập")).toBeVisible();
});

test("Student profile balances cards, stacks on mobile and opens history", async ({ page }) => {
  await openDashboard(page, "Student");
  await page.locator("header a.user").click();
  await expect(page.getByRole("progressbar")).toHaveAttribute("max", "18");
  for (const width of [1440, 1024, 390, 320]) {
    await page.setViewportSize({ width, height: 850 });
    const cards = await page.locator(".profile-layout > section").evaluateAll(elements =>
      elements.map(el => el.getBoundingClientRect().toJSON()));
    const tops = await page.locator(".password-form input").evaluateAll(elements =>
      elements.map(el => el.getBoundingClientRect().top));
    expect(tops).toHaveLength(3);
    expect(new Set(tops).size).toBe(width > 960 ? 1 : 3);
    if (width > 960) {
      expect(cards[0].bottom).toBe(cards[1].bottom);
    } else {
      expect(cards[0].bottom).toBeLessThan(cards[1].top);
    }
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  }
  await page.getByRole("link", { name: "Xem lịch sử lao động" }).click();
  await expect(page).toHaveURL(/student\/registrations$/);
});

test("Invalid student routes never mount staff tools", async ({ page }) => {
  await openDashboard(page, "Student");
  const staffRequests: string[] = [];
  page.on("request", request => {
    if (request.url().includes("/api/admin/")) staffRequests.push(request.url());
  });
  for (const path of ["students/new", "activities/new", "activities/a1/edit", "activities/a1/registrations"]) {
    await page.goto("/student/" + path);
    await expect(page.locator("main h1")).toHaveText("Trang không khả dụng");
  }
  expect(staffRequests).toEqual([]);
  await page.getByRole("link", { name: "Về tổng quan" }).click();
  await expect(page.locator("a.stat")).toHaveCount(4);
});

test("Activity list keeps search, filter and page on the detail return link", async ({ page }) => {
  await openDashboard(page, "Student");
  const activity = { id: "demo", title: "Đợt DEMO", description: "DEMO", location: "DEMO", status: "Open",
    startAt: "2030-01-01T00:00:00Z", endAt: "2030-01-01T02:00:00Z", capacity: 5, remainingSlots: 4, creditSessions: 1 };
  await page.route("**/api/activities?*", route => route.fulfill({ json: { items: [activity], hasMore: true } }));
  await page.route("**/api/activities/demo", route => route.fulfill({ json: activity }));
  await page.goto("/student/activities?search=DEMO&status=Open");
  await page.getByRole("button", { name: "Trang sau" }).click();
  await expect(page.locator(".pagination")).toContainText("Trang 2");
  await page.getByRole("link", { name: "Xem chi tiết" }).click();
  await page.getByRole("link", { name: "Về danh sách đợt lao động" }).click();
  await expect(page.getByRole("searchbox")).toHaveValue("DEMO");
  await expect(page.getByRole("combobox")).toHaveValue("Open");
  await expect(page.locator(".pagination")).toContainText("Trang 2");
});

test("Mobile labor report shows all months and the shortfall without horizontal scrolling", async ({ page }) => {
  await openDashboard(page, "Admin");
  await page.goto("/admin/labor-report");
  await expect(page.locator(".monthly-chart strong")).toHaveCount(12);
  await expect(page.locator(".monthly-chart strong").last()).toHaveText("1");
  await expect(page.locator('[data-label="Còn thiếu"]')).toHaveText("17");
  for (const width of [320, 390, 768]) {
    await page.setViewportSize({ width, height: 800 });
    expect(await page.locator(".report-list, .monthly-chart").evaluateAll(elements =>
      elements.every(el => el.scrollWidth <= el.clientWidth + 1))).toBe(true);
  }
});

test("A stale draft refreshes after a conflict and no longer offers deletion", async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 760 });
  await openDashboard(page, "Admin");
  let published = false;
  await page.route("**/api/admin/activities/a1", async route => {
    if (route.request().method() === "DELETE") {
      published = true;
      return route.fulfill({ status: 409, json: {
        code: "ACTIVITY_NOT_DRAFT", message: "Chỉ có thể xóa đợt lao động còn ở trạng thái nháp.",
      } });
    }
    return route.fulfill({ json: {
      id: "a1", title: "Đợt nháp DEMO", status: published ? "Open" : "Draft", location: "DEMO",
      startAt: "2030-01-01T00:00:00Z", endAt: "2030-01-01T02:00:00Z", capacity: 4, remainingSlots: 4, creditSessions: 2,
    } });
  });
  await page.goto("/admin/activities/a1");
  const remove = page.getByRole("button", { name: "Xóa đợt nháp" });
  await expect(remove).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  page.once("dialog", dialog => dialog.accept());
  await remove.click();
  await expect(page.getByRole("main").getByRole("alert")).toContainText("Chỉ có thể xóa");
  await expect(remove).toHaveCount(0);
  await expect(page.getByRole("button", { name: "Đóng đăng ký" })).toBeVisible();
  await expect(page).toHaveURL(/activities\/a1$/);
});
