import type { Page } from "@playwright/test";

export async function fillDateTime(page: Page, name: string, value: string) {
  const date = page.locator("#" + name);
  await date.fill(value.slice(0, 10));
  const selects = page.locator(".date-time-pair").filter({ has: date }).getByRole("combobox");
  await selects.nth(0).selectOption(value.slice(11, 13));
  await selects.nth(1).selectOption(value.slice(14, 16));
}
