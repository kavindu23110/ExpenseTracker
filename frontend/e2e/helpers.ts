import { expect, type Page } from "@playwright/test";

export const OWNER = { name: "E2E Owner", password: "e2e-password-123" };

/** Where the signed-in owner is kept for the other tests. */
export const OWNER_SESSION = `e2e/.auth/owner${process.env.E2E_GROUP ?? ""}.json`;

/** Opens a page from the main menu. */
export async function openTab(page: Page, name: string) {
  await page.getByRole("navigation", { name: "Main" }).first().getByRole("button", { name, exact: true }).click();
}

export type Line = { name: string; qty?: number; price: number; category?: string };

/** Files a bill through the "Enter a bill by hand" form. */
export async function addManualBill(page: Page, bill: { shop: string; category: string; lines: Line[]; newCategory?: string; date?: string }) {
  await page.goto("/");
  await page.getByRole("button", { name: "Enter a bill by hand" }).click();
  if (bill.newCategory) {
    await page.getByRole("button", { name: "New category" }).click();
    await page.getByLabel("New category").fill(bill.newCategory);
    await page.getByRole("button", { name: "Add category" }).click();
    await expect(page.locator("#m-category")).toHaveValue(bill.newCategory);
  }
  await page.locator("#m-shop").fill(bill.shop);
  if (bill.date) await page.locator("#m-date").fill(bill.date);
  await page.locator("#m-category").selectOption(bill.category);
  for (const [i, line] of bill.lines.entries()) {
    if (i > 0) await page.getByRole("button", { name: "Add another item" }).click();
    await page.locator(`#m-name-${i}`).fill(line.name);
    await page.locator(`#m-qty-${i}`).fill(String(line.qty ?? 1));
    await page.locator(`#m-price-${i}`).fill(String(line.price));
    if (line.category) await page.locator(`#m-cat-${i}`).selectOption(line.category);
  }
  await page.getByRole("button", { name: "Save bill" }).click();
  await expect(page.getByText(`at ${bill.shop} under ${bill.category}`)).toBeVisible();
}

/** Expands a bill in Recent bills, unless it is already open (a just-saved bill opens by itself). */
export async function openBill(page: Page, shop: string) {
  const expanded = page.getByRole("button", { name: `Collapse bill from ${shop}` }).first();
  const collapsed = page.getByRole("button", { name: `Expand bill from ${shop}` }).first();
  await expect(expanded.or(collapsed)).toBeVisible();
  if (await collapsed.isVisible()) await collapsed.click();
  await expect(page.getByRole("heading", { name: shop })).toBeVisible();
}
