import { expect, test } from "@playwright/test";
import { readFileSync } from "node:fs";
import { resolve } from "node:path";

const secretPath = resolve(process.cwd(), "../.local/demo-secrets.json");
const password: string = process.env.DEMO_PASSWORD ??
  JSON.parse(readFileSync(secretPath, "utf8").replace(/^\uFEFF/, "")).DemoPassword;

test("Admin usage screen renders the actual API report from stored provider logs", async ({ page }) => {
  await page.goto("/login");
  await page.getByLabel("Tên đăng nhập").fill("admin");
  await page.getByLabel("Mật khẩu", { exact: true }).fill(password);
  await page.getByRole("button", { name: "Đăng nhập", exact: true }).click();
  const pending = page.waitForResponse(response => response.url().includes("/api/admin/ai/usage?") && response.request().method() === "GET");
  await page.getByRole("navigation").getByRole("link", { name: "Thống kê AI", exact: true }).click();
  const response = await pending;
  expect(response.ok()).toBeTruthy();
  const report = await response.json();
  await expect(page.getByRole("heading", { name: "Thống kê AI", exact: true, level: 1 })).toBeVisible();
  await expect(page.locator(".stat").filter({ hasText: "Lượt gọi đã ghi nhận" }).locator("strong"))
    .toHaveText(report.totals.requestCount.toLocaleString("vi-VN"));
  expect(report.totals.requestCount).toBe(report.totals.successfulRequests + report.totals.failedRequests);
  expect(report.totals.requestCount).toBe(report.groups.reduce((sum: number, group: { metrics: { requestCount: number } }) => sum + group.metrics.requestCount, 0));
  if (report.groups.length) {
    await expect(page.getByRole("table").getByRole("row")).toHaveCount(report.groups.length + 1);
  } else {
    await expect(page.getByText("Chưa có lượt gọi AI được ghi nhận trong khoảng ngày này.", { exact: true })).toBeVisible();
  }
});

test("Student portal remains usable at mobile viewport without page overflow", async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto("/login");
  await page.getByLabel("Tên đăng nhập").fill("sinhvien1");
  await page.getByLabel("Mật khẩu", { exact: true }).fill(password);
  await page.getByRole("button", { name: "Đăng nhập", exact: true }).click();
  await expect(page.getByRole("navigation").getByRole("link", { name: "Thống kê AI", exact: true })).toHaveCount(0);
  await expect(page.getByRole("heading", { name: "Tổng quan", exact: true })).toBeVisible();
  for (const [name, heading] of [["Đợt lao động", "Đợt lao động"], ["Lao động của tôi", "Lao động của tôi"], ["Hồ sơ", "Hồ sơ sinh viên"]]) {
    await page.getByRole("navigation").getByRole("link", { name, exact: true }).click();
    await expect(page.getByRole("heading", { level: 1, name: heading, exact: true })).toBeVisible();
    await expect(page.getByRole("status").filter({ hasText: "Đang tải dữ liệu" })).toHaveCount(0);
    await expect(page.locator(".error[role=alert]")).toHaveCount(0);
    await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth + 1)).toBeTruthy();
  }
});

test("Student login, navigation, profile and logout", async ({ page }) => {
  await page.goto("/login");
  await page.getByLabel("Tên đăng nhập").fill("sinhvien1");
  await page.getByLabel("Mật khẩu", { exact: true }).fill(password);
  await page.getByRole("button", { name: "Đăng nhập", exact: true }).click();
  await expect(page.getByRole("heading", { name: "Tổng quan", exact: true })).toBeVisible();
  await page.getByRole("navigation").getByRole("link", { name: "Hồ sơ", exact: true }).click();
  await expect(page.getByRole("heading", { name: "Hồ sơ sinh viên" })).toBeVisible();
  await expect(page.getByText("DEMO001", {exact:true})).toBeVisible();
  await expect(page.getByRole("heading", { name: "Sinh viên A", exact: true })).toBeVisible();
  await expect(page.locator("header.topbar")).toContainText("sinhvien1");
  await expect(page.locator(".side-note, .workspace-footer").filter({hasText:"DEMO"})).toHaveCount(0);
  await page.getByRole("navigation").getByRole("link", {name:"Đợt lao động",exact:true}).click();
  await expect(page.getByRole("heading",{name:"Đợt lao động",exact:true})).toBeVisible();
  await expect(page.getByRole("heading",{name:"Vệ sinh khuôn viên trường"})).toBeVisible();
  await expect(page.locator(".activity-card").filter({hasText:/\[DEMO GK\]|Cơ sở DEMO/})).toHaveCount(0);
  await page.getByRole("button",{name:"Đăng xuất",exact:true}).click();
  await expect(page.getByRole("button",{name:"Đăng nhập",exact:true})).toBeVisible();
  await page.goBack();
  await expect(page.getByRole("button",{name:"Đăng nhập",exact:true})).toBeVisible();
});

test("Admin dashboard and student management",async ({page})=>{
  await page.goto("/login");
  await page.getByLabel("Tên đăng nhập").fill("admin");
  await page.getByLabel("Mật khẩu",{exact:true}).fill(password);
  await page.getByRole("button",{name:"Đăng nhập",exact:true}).click();
  await expect(page.getByText("Đợt lao động",{exact:true}).first()).toBeVisible();
  await page.getByRole("navigation").getByRole("link",{name:"Sinh viên",exact:true}).click();
  await expect(page.getByRole("cell",{name:"DEMO001",exact:true})).toBeVisible();
});

test("Liên kết trực tiếp trở về lịch gợi ý sau khi sinh viên đăng nhập", async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 780 });
  await page.goto("/student/recommendations");
  await page.getByLabel("Tên đăng nhập").fill("sinhvien1");
  await page.getByLabel("Mật khẩu", { exact: true }).fill(password);
  await page.getByRole("button", { name: "Đăng nhập", exact: true }).click();
  await expect(page.getByRole("heading", { name: "Gợi ý phù hợp" })).toBeVisible();
  await page.getByRole("button", { name: "Cuối tuần" }).click();
  const start = await page.locator("#availableFrom").inputValue();
  const end = await page.locator("#availableTo").inputValue();
  expect(new Date(start).getUTCDay()).toBe(6);
  expect(Date.parse(end) - Date.parse(start)).toBe(86400000);
  await expect(page.locator("#availableFrom + span")).toHaveText(start.split("-").reverse().join("/"));
  await expect(page.getByRole("button", {name: /Buổi sáng/})).toHaveCount(0);
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBeTruthy();
});
