import { expect, test } from "@playwright/test";

test("Mobile recovery supports an existing code, errors, confirmation and returning to sign in", async ({ page }) => {
  let attempts = 0;
  await page.route("**/api/auth/reset-password", route => {
    const body = route.request().postDataJSON();
    expect(Object.keys(body).sort()).toEqual(["code", "newPassword", "studentCode"]);
    attempts++;
    return attempts === 1
      ? route.fulfill({ status: 400, json: { message: "Mã khôi phục đã hết hạn." } })
      : route.fulfill({ status: 204, body: "" });
  });
  await page.setViewportSize({ width: 320, height: 568 });
  await page.goto("/login");
  await page.getByLabel("Tên đăng nhập").fill("demo.user");
  await page.getByRole("button", { name: "Quên mật khẩu?" }).click();
  await page.getByRole("button", { name: "Tôi đã có mã" }).click();
  const modal = page.getByRole("dialog", { name: "Đặt lại mật khẩu" });
  await expect(modal).toBeVisible();
  expect(await modal.evaluate(node => node.scrollWidth <= node.clientWidth)).toBeTruthy();
  await modal.getByLabel("Mã sinh viên").fill("DEMO42");
  await modal.getByLabel("Mã khôi phục").fill("a".repeat(32));
  await modal.getByLabel("Mật khẩu mới", { exact: true }).fill("test-only-password");
  await modal.getByLabel("Nhập lại mật khẩu mới").fill("test-only-mismatch");
  const send = modal.getByRole("button", { name: "Đặt lại mật khẩu" });
  await send.click();
  await expect(modal.getByText("Mật khẩu nhập lại chưa khớp.")).toBeVisible();
  expect(attempts).toBe(0);
  await modal.getByLabel("Nhập lại mật khẩu mới").fill("test-only-password");
  await send.click();
  await expect(modal.getByRole("alert")).toContainText("hết hạn");
  await modal.getByLabel("Mã khôi phục").fill("b".repeat(32));
  await send.click();
  await expect(page.getByRole("status")).toHaveText("Đã đặt lại mật khẩu");
  await page.getByRole("button", { name: "Về đăng nhập" }).click();
  await expect(page.getByLabel("Tên đăng nhập")).toHaveValue("demo.user");
  await expect(page.getByLabel("Mật khẩu", { exact: true })).toHaveValue("");
});
