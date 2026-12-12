import { expect, test } from "@playwright/test";

test("Mobile student signup validates passwords, handles conflicts and returns to login", async ({ page }) => {
  let attempts = 0;
  await page.route("**/api/auth/register", route => {
    const data = route.request().postDataJSON();
    expect(Object.keys(data).sort()).toEqual(["className", "email", "faculty", "fullName", "password", "studentCode"]);
    attempts++;
    return attempts === 1
      ? route.fulfill({ status: 409, json: { message: "MSSV đã có yêu cầu chờ duyệt." } })
      : route.fulfill({ status: 202, body: "" });
  });
  await page.setViewportSize({ width: 320, height: 568 });
  await page.goto("/");
  await page.getByRole("link", { name: "Đăng nhập", exact: true }).click();
  await page.getByRole("button", { name: "Đăng ký ngay" }).click();
  const signup = page.getByRole("dialog", { name: "Đăng ký tài khoản" });
  await expect(signup).toBeVisible();
  expect(await signup.evaluate(node => node.scrollWidth <= node.clientWidth)).toBeTruthy();
  await signup.getByLabel("Mã sinh viên (MSSV)").fill("DEMO42");
  await signup.getByLabel("Họ và tên").fill("Sinh viên DEMO");
  await signup.getByLabel("Email trường").fill("test@example.edu");
  await signup.getByLabel("Lớp", { exact: true }).fill("DEMO");
  await signup.getByLabel("Khoa", { exact: true }).fill("DEMO");
  await signup.getByLabel("Mật khẩu", { exact: true }).fill("test-only-password");
  await signup.getByLabel("Nhập lại mật khẩu", { exact: true }).fill("test-only-mismatch");
  const send = signup.getByRole("button", { name: "Gửi đăng ký" });
  await send.click();
  await expect(signup.getByText("Mật khẩu nhập lại chưa khớp.")).toBeVisible();
  expect(attempts).toBe(0);
  await signup.getByLabel("Nhập lại mật khẩu", { exact: true }).fill("test-only-password");
  await send.click();
  await expect(signup.getByRole("alert")).toContainText("chờ duyệt");
  await signup.getByLabel("Mã sinh viên (MSSV)").fill("DEMO43");
  await send.click();
  await expect(page.getByRole("status")).toHaveText("Đã gửi yêu cầu đăng ký");
  await page.getByRole("button", { name: "Về đăng nhập" }).click();
  await expect(page.getByLabel("Tên đăng nhập")).toHaveValue("DEMO43");
  await expect(page.getByLabel("Mật khẩu", { exact: true })).toHaveValue("");
});
