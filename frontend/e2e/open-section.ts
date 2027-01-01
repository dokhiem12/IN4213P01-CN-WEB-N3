import type { Page } from "@playwright/test";

// On a narrow screen the sections live in a drawer, so open the menu first, as a user would.
export async function openSection(page: Page, name: string) {
  const link = page.getByRole("navigation").getByRole("link", { name, exact: true });
  const menu = page.getByRole("button", { name: "Mở menu điều hướng" });
  await link.or(menu).first().waitFor();
  if (await menu.isVisible()) await menu.click();
  await link.click();
}
