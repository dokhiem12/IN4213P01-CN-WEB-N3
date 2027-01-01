import { expect, test } from "@playwright/test";

test("Mobile recovery supports an existing admin backup code (N02), errors, confirmation and returning to sign in", async ({ page }) => {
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
  await page.getByRole("button", { name: "Tôi không truy cập được email trường" }).click();
  await page.getByRole("button", { name: "Tôi đã có mã của cán bộ" }).click();
  const modal = page.getByRole("dialog", { name: "Đặt lại mật khẩu" });
  await expect(modal).toBeVisible();
  expect(await modal.evaluate(node => node.scrollWidth <= node.clientWidth)).toBeTruthy();
  await modal.getByLabel("Mã sinh viên").fill("DEMO42");
  await modal.getByLabel("Mã khôi phục").fill("a".repeat(32));
  await modal.getByLabel("Mật khẩu mới", { exact: true }).fill("test-only-password");
  await modal.getByLabel("Nhập lại mật khẩu mới", { exact: true }).fill("test-only-mismatch");
  const send = modal.getByRole("button", { name: "Đặt lại mật khẩu" });
  await send.click();
  await expect(modal.getByText("Mật khẩu nhập lại chưa khớp.")).toBeVisible();
  expect(attempts).toBe(0);
  await modal.getByLabel("Nhập lại mật khẩu mới", { exact: true }).fill("test-only-password");
  await send.click();
  await expect(modal.getByRole("alert")).toContainText("hết hạn");
  await modal.getByLabel("Mã khôi phục").fill("b".repeat(32));
  await send.click();
  await expect(page.getByRole("status")).toHaveText("Đặt lại mật khẩu thành công");
  await page.getByRole("button", { name: "Đăng nhập ngay" }).click();
  await expect(page.getByLabel("Tên đăng nhập")).toHaveValue("demo.user");
  await expect(page.getByLabel("Mật khẩu", { exact: true })).toHaveValue("");
});

test("OTP12: Mobile 5-step email OTP preserves leading zero on paste, supports keyboard navigation and completes cleanly", async ({ page }) => {
  let verifiedPayload: Record<string, unknown> | null = null;
  let completedPayload: Record<string, unknown> | null = null;

  await page.route("**/api/auth/password-recovery/email/request", route =>
    route.fulfill({ status: 202, body: "" }),
  );
  await page.route("**/api/auth/password-recovery/email/verify", route => {
    verifiedPayload = route.request().postDataJSON();
    return route.fulfill({
      status: 200,
      json: { resetToken: "ephemeral-reset-token-demo", expiresAt: "2030-01-01T00:05:00Z" },
    });
  });
  await page.route("**/api/auth/password-recovery/email/complete", route => {
    completedPayload = route.request().postDataJSON();
    return route.fulfill({ status: 204, body: "" });
  });

  await page.setViewportSize({ width: 320, height: 568 });
  await page.goto("/login");
  await page.getByRole("button", { name: "Quên mật khẩu?" }).click();

  const modal = page.getByRole("dialog");
  await modal.getByLabel("Mã sinh viên").fill("DEMO001");
  await modal.getByRole("button", { name: "Gửi mã xác thực" }).click();

  // Step 3: 6-box OTP input responsive at 320px.
  await expect(modal.getByRole("heading", { name: "Xác thực tài khoản" })).toBeVisible();
  expect(await modal.evaluate(node => node.scrollWidth <= node.clientWidth)).toBeTruthy();

  // Paste code with leading zero and space ("048 216") into first box.
  const firstBox = modal.getByLabel("Chữ số thứ 1");
  await firstBox.focus();
  await firstBox.evaluate((el) => {
    const dt = new DataTransfer();
    dt.setData("text/plain", "048 216");
    el.dispatchEvent(new ClipboardEvent("paste", { clipboardData: dt, bubbles: true, cancelable: true }));
  });
  await expect(modal.getByLabel("Chữ số thứ 1")).toHaveValue("0");
  await expect(modal.getByLabel("Chữ số thứ 6")).toHaveValue("6");

  // Keyboard Backspace and re-type last digit.
  const lastBox = modal.getByLabel("Chữ số thứ 6");
  await lastBox.focus();
  await page.keyboard.press("Backspace");
  await expect(lastBox).toHaveValue("");
  await page.keyboard.type("6");
  await expect(lastBox).toHaveValue("6");

  await modal.getByRole("button", { name: "Xác nhận" }).click();
  expect(verifiedPayload).toEqual({ studentCode: "DEMO001", otp: "048216" });

  // Step 4: resetToken must NOT appear in URL or browser storage.
  await expect(modal.getByRole("heading", { name: "Tạo mật khẩu mới" })).toBeVisible();
  expect(page.url()).not.toContain("ephemeral-reset-token-demo");
  const leakedInStorage = await page.evaluate(() =>
    JSON.stringify(localStorage).includes("ephemeral-reset-token-demo") ||
    JSON.stringify(sessionStorage).includes("ephemeral-reset-token-demo"),
  );
  expect(leakedInStorage).toBe(false);

  await modal.getByLabel("Mật khẩu mới", { exact: true }).fill("abc987");
  await modal.getByLabel("Nhập lại mật khẩu mới", { exact: true }).fill("abc987");
  await modal.getByRole("button", { name: "Đặt lại mật khẩu" }).click();
  expect(completedPayload).toEqual({ resetToken: "ephemeral-reset-token-demo", newPassword: "abc987" });

  // Step 5: Done.
  await expect(page.getByRole("status")).toHaveText("Đặt lại mật khẩu thành công");
  await page.getByRole("button", { name: "Đăng nhập ngay" }).click();
  await expect(page.getByRole("heading", { name: "Đăng nhập" })).toBeVisible();
});
