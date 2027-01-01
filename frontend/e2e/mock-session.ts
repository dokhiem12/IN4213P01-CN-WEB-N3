import type { Page } from "@playwright/test";

// The app asks auth/me on every load. Like the real API, answer 401 until the mocked login succeeds,
// then return the signed-in account. Call this after the test's own page.route.
export async function mockSession(page: Page) {
  let account: unknown = null;
  page.on("response", async response => {
    if (response.ok() && new URL(response.url()).pathname === "/api/auth/login")
      account = (await response.json()).account;
  });
  await page.route("**/api/auth/me", route => account
    ? route.fulfill({ json: account })
    : route.fulfill({ status: 401, json: { code: "UNAUTHENTICATED", message: "Vui lòng đăng nhập." } }));
}
