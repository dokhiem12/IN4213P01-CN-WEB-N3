import { expect, test } from "@playwright/test";

test("Khách xem hướng dẫn và hỏi đáp mà không gọi API riêng tư", async ({ page }) => {
  const apiRequests: string[] = [];
  page.on("request", request => {
    const path = new URL(request.url()).pathname;
    // auth/me only asks whether this browser is already signed in; general notices are public.
    if (path.startsWith("/api/") && !["/api/auth/me", "/api/notices"].includes(path)) apiRequests.push(path);
  });
  await page.goto("/");
  await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
  for (const width of [320, 390, 768, 845, 1280]) {
    await page.setViewportSize({ width, height: 844 });
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy();
  }
  await page.getByRole("link", { name: "Hỏi đáp", exact: true }).click();
  await expect(page.locator('.welcome-head nav a[aria-current="location"]')).toHaveCount(1);
  await page.getByText("Tôi có thể hủy đăng ký khi nào?").click();
  await expect(page.locator("#hoi-dap").getByText(/ít nhất 24 giờ/)).toBeVisible();
  await page.locator(".welcome-head .campus-brand").click();
  await expect.poll(() => page.evaluate(() => window.scrollY)).toBeLessThan(10);
  expect(apiRequests).toEqual([]);
});

for (const role of ["Student", "Admin"]) {
  test("Mở tiện ích từ trang khách và chuyển đúng quyền " + role, async ({ page }) => {
    await page.route("**/api/**", route => {
      const path = new URL(route.request().url()).pathname;
      if (path === "/api/auth/login") return route.fulfill({ json: {
        account: { id: "test", username: "test", role }, accessToken: "test", expiresAt: "2030-01-01",
      } });
      if (path === "/api/students/me/registrations") return route.fulfill({ json: { items: [], hasMore: false } });
      if (path === "/api/admin/dashboard") return route.fulfill({ json: {
        studentCount: 0, registrationCount: 0, activityCount: 0, completedCount: 0, recentActivities: [],
      } });
      return route.fulfill({ status: 403 });
    });
    await page.goto("/");
    await page.getByRole("link", { name: /Lịch tham gia/ }).click();
    await expect(page).toHaveURL(/login\?next=registrations/);
    await page.getByLabel("Tên đăng nhập").fill("test");
    await page.getByLabel("Mật khẩu", { exact: true }).fill("test-only-password");
    await page.getByRole("button", { name: "Đăng nhập" }).click();
    await expect(page).toHaveURL(role === "Student" ? /student\/registrations$/ : /admin\/dashboard$/);
    await expect(page.getByRole("heading", { level: 1 })).toHaveText(role === "Student" ? "Lao động của tôi" : "Tổng quan");
  });
}

test("Chân trang dẫn đến hướng dẫn và về đầu trang trên điện thoại", async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await page.emulateMedia({ reducedMotion: "reduce" });
  await page.goto("/");
  const footer = page.getByRole("contentinfo");
  await footer.getByRole("link", { name: "Hướng dẫn đăng ký" }).click();
  await expect(page.locator("#huong-dan h2")).toBeInViewport();
  await footer.getByRole("link", { name: "Về đầu trang" }).click();
  await expect.poll(() => page.evaluate(() => window.scrollY)).toBe(0);
  await expect(page.locator(".paper-plane")).toHaveCSS("animation-name", "none");
  await footer.getByRole("link", { name: "Đăng nhập hệ thống" }).click();
  await expect(page).toHaveURL(/\/login$/);
  await expect(page.getByRole("contentinfo").getByRole("link", { name: "Hỗ trợ" })).toBeVisible();
});

test("Hướng dẫn nhanh hỗ trợ bàn phím và dẫn tới đăng nhập để tìm đợt", async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 680 });
  await page.goto("/");
  const open = page.getByRole("button", { name: "Hướng dẫn nhanh" });
  const guide = page.getByRole("dialog", { name: "Hướng dẫn tham gia" });
  const next = guide.getByRole("button", { name: "Tiếp theo" });
  const previous = guide.getByRole("button", { name: "Quay lại" });
  await open.click();
  await expect(previous).toBeDisabled();
  await next.click();
  await expect(guide.getByRole("heading")).toHaveText("Xác nhận đăng ký");
  await previous.click();
  await expect(guide.getByRole("heading")).toHaveText("Chọn đợt phù hợp");
  await next.click();
  await page.keyboard.press("Escape");
  await expect(open).toBeFocused();
  await open.click();
  await expect(previous).toBeDisabled();
  await next.click();
  await next.click();
  await expect(guide.getByRole("heading")).toHaveText("Tham gia và xem kết quả");
  expect(await guide.evaluate(el => el.scrollWidth <= el.clientWidth)).toBeTruthy();
  await guide.getByRole("link", { name: "Xem các đợt" }).click();
  await expect(page).toHaveURL(/login\?next=activities$/);
});

test("Đăng nhập ngay trên trang chủ và đóng khung bằng Esc, nền hoặc nút đóng", async ({ page }) => {
  await page.goto("/");
  const open = page.getByRole("link", { name: "Đăng nhập", exact: true });
  const modal = page.getByRole("dialog", { name: "Đăng nhập", exact: true });
  const username = modal.getByLabel("Tên đăng nhập");
  const password = modal.getByLabel("Mật khẩu", { exact: true });
  await open.click();
  await expect(username).toBeFocused();
  await expect(page.locator(".campus-hero")).toBeVisible();
  await username.fill("test");
  await password.fill("demo-only");
  await modal.getByRole("button", { name: "Hiện mật khẩu" }).click();
  await expect(password).toHaveAttribute("type", "text");
  await page.keyboard.press("Escape");
  await expect(modal).toHaveCount(0);
  await expect(open).toBeFocused();
  await open.click();
  await expect(password).toHaveValue("");
  await expect(password).toHaveAttribute("type", "password");
  await page.mouse.click(5, 5);
  await expect(modal).toHaveCount(0);
  await open.click();
  await modal.getByRole("button", { name: "Đóng hộp thoại" }).click();
  await expect(page).toHaveURL(/\/$/);
  await expect(modal).toHaveCount(0);
});

test("Thông báo chung lỗi hoặc trả dữ liệu lạ không làm hỏng trang chủ", async ({ page }) => {
  const answers = [{ status: 500, json: {} }, { json: { unexpected: true } }, { json: { items: [], pageNumber: 1, hasMore: false } }];
  const texts = ["Chưa tải được thông báo", "Chưa tải được thông báo", "Hiện chưa có thông báo nào."];
  for (const [index, answer] of answers.entries()) {
    await page.route("**/api/notices?*", route => route.fulfill(answer));
    await page.goto("/login");
    await expect(page.locator("#thong-bao")).toContainText(texts[index]);
    await expect(page.getByLabel("Tên đăng nhập")).toBeEditable();
    await page.unroute("**/api/notices?*");
  }
});

test("Nút trái phải lật từng thông báo và dừng ở hai đầu", async ({ page }) => {
  const items = [1, 2, 3, 4, 5].map(n => ({ id: String(n), title: "Tin DEMO " + n, content: "Nội dung DEMO", isPinned: n === 1,
    publishedAt: "2027-01-01T00:00:00Z", expiresOn: "2027-01-20" }));
  let shown = items;
  await page.route("**/api/notices?*", route => route.fulfill({ json: { items: shown, pageNumber: 1, hasMore: false } }));
  const section = page.locator("#thong-bao");
  const card = (n: number) => section.getByRole("listitem").filter({ hasText: "Tin DEMO " + n });
  const previous = section.getByRole("button", { name: "Thông báo trước" });
  const next = section.getByRole("button", { name: "Thông báo tiếp theo" });
  for (const [width, visible] of [[1280, 3], [800, 2], [320, 1]]) {
    await page.setViewportSize({ width, height: 844 });
    await page.goto("/");
    await expect(previous).toHaveAttribute("aria-disabled", "true");
    await section.scrollIntoViewIfNeeded();
    for (let first = 1; first + visible <= items.length; first++) {
      await next.click();
      await expect(card(first + visible)).toBeInViewport({ ratio: 0.95 });
      await expect(card(first)).not.toBeInViewport();
    }
    await expect(next).toHaveAttribute("aria-disabled", "true");
    await previous.click();
    await expect(next).toHaveAttribute("aria-disabled", "false");
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBeTruthy();
  }
  shown = items.slice(0, 1);
  await page.reload();
  await expect(card(1)).toBeVisible();
  await expect(next).toHaveCount(0);
});

test("Đăng nhập sai vẫn ở trong khung, cho nhập lại trên điện thoại", async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 568 });
  await page.route("**/api/auth/login", route => route.fulfill({ status: 401, json: { message: "Thông tin đăng nhập không đúng." } }));
  await page.goto("/login");
  const modal = page.getByRole("dialog", { name: "Đăng nhập", exact: true });
  await modal.getByLabel("Tên đăng nhập").fill("test");
  await modal.getByLabel("Mật khẩu", { exact: true }).fill("demo-only");
  await modal.getByRole("button", { name: "Đăng nhập", exact: true }).click();
  await expect(modal.getByRole("alert")).toHaveText("Thông tin đăng nhập không đúng.");
  await expect(modal.getByRole("button", { name: "Đăng nhập", exact: true })).toBeEnabled();
  expect(await modal.evaluate(el => el.scrollWidth <= el.clientWidth)).toBeTruthy();
  await page.keyboard.press("Escape");
  await expect(page).toHaveURL(/\/$/);
  await expect(modal).toHaveCount(0);
});
