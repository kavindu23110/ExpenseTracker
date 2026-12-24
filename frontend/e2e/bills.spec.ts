import { expect, test, type Page } from "@playwright/test";
import { addManualBill, openBill } from "./helpers";

test.describe.configure({ mode: "serial" });

const itemCategories = (page: Page) => page.locator('select[id^="e-cat-"]');

test("a hand-entered bill saves each item's own category", async ({ page }) => {
  await addManualBill(page, {
    shop: "Green Mart",
    newCategory: "Cleaning",
    category: "Groceries",
    lines: [{ name: "Rice", qty: 2, price: 150 }, { name: "Soap", price: 200, category: "Cleaning" }],
  });

  await openBill(page, "Green Mart");
  await page.getByRole("button", { name: "Edit", exact: true }).click();
  await expect(itemCategories(page).nth(0)).toHaveValue("Groceries");
  await expect(itemCategories(page).nth(1)).toHaveValue("Cleaning");
});

test("an item set back to the bill's category follows the bill when it moves", async ({ page }) => {
  await page.goto("/");
  await openBill(page, "Green Mart");
  await page.getByRole("button", { name: "Edit", exact: true }).click();
  await itemCategories(page).nth(1).selectOption("Groceries");
  await page.getByRole("button", { name: "Save changes" }).click();
  await expect(page.getByRole("heading", { name: "Edit bill" })).toHaveCount(0);

  await page.getByRole("region", { name: "Bill details" }).getByLabel("Category", { exact: true }).selectOption("Dining");
  await expect(page.getByRole("region", { name: "Bill details" }).getByLabel("Category", { exact: true })).toHaveValue("Dining");

  await page.getByRole("button", { name: "Edit", exact: true }).click();
  await expect(itemCategories(page).nth(0)).toHaveValue("Dining");
  await expect(itemCategories(page).nth(1)).toHaveValue("Dining");
});

test("a duplicate bill is refused", async ({ page }) => {
  const enterBread = async () => {
    await page.getByRole("button", { name: "Enter a bill by hand" }).click();
    await page.locator("#m-shop").fill("Corner Shop");
    await page.locator("#m-name-0").fill("Bread");
    await page.locator("#m-price-0").fill("120");
    await page.getByRole("button", { name: "Save bill" }).click();
  };
  await page.goto("/");
  await enterBread();
  await expect(page.getByText("at Corner Shop under")).toBeVisible();
  await enterBread();
  await expect(page.getByRole("alert").filter({ hasText: "already saved" })).toBeVisible();
});

test("an earlier shop can be searched for and picked", async ({ page }) => {
  await page.goto("/");
  await page.getByRole("button", { name: "Enter a bill by hand" }).click();
  const shop = page.getByRole("combobox", { name: "Shop", exact: true }).and(page.locator("#m-shop"));
  const options = page.getByRole("listbox", { name: "Your shops" }).getByRole("option");
  await shop.click();
  await expect(options).toHaveText(["Corner Shop", "Green Mart"]);
  await shop.fill("green");
  await expect(options).toHaveText(["Green Mart"]);
  await options.first().click();
  await expect(shop).toHaveValue("Green Mart");
  await expect(options).toHaveCount(0);

  await shop.fill("corn");
  await shop.press("ArrowDown");
  await shop.press("Enter");
  await expect(shop).toHaveValue("Corner Shop");

  await shop.fill("Brand New");
  await expect(page.getByText("It will be saved as a new shop.")).toBeVisible();
});

test("shops can be merged, catch later bills, and be separated again", async ({ page }) => {
  await addManualBill(page, { shop: "Tea House", category: "Dining", lines: [{ name: "Bun", price: 60 }] });
  await addManualBill(page, { shop: "Tea House Kandy", category: "Groceries", lines: [{ name: "Tea", price: 75 }] });
  const filter = page.locator("#flt-shop");
  await filter.selectOption("Tea House Kandy");
  const dialog = page.getByRole("dialog", { name: "Merge shops" });
  await page.getByRole("button", { name: "Merge shops" }).click();
  await expect(dialog.getByRole("button", { name: "Merge shops" })).toBeDisabled();
  await dialog.getByRole("checkbox", { name: /^Tea House Kandy/ }).check();
  await dialog.getByRole("checkbox", { name: /^Tea House 1 bill/ }).check();
  await dialog.getByLabel("Name to keep").selectOption("Tea House");
  await dialog.getByRole("button", { name: "Merge 2 shops" }).click();
  await expect(dialog).toHaveCount(0);
  // The shop filter follows the merge.
  await expect(filter).toHaveValue("Tea House");
  await expect(filter.locator("option", { hasText: "Tea House Kandy" })).toHaveCount(0);
  await expect(page.getByText("Showing 2 of")).toBeVisible();

  // A new bill under the merged name goes to the kept shop.
  await addManualBill(page, { shop: "tea house kandy", category: "Groceries", lines: [{ name: "Jam", price: 333 }] });
  await filter.selectOption("Tea House");
  await expect(page.getByText("Showing 3 of")).toBeVisible();

  await page.getByRole("button", { name: "Merge shops" }).click();
  await dialog.getByRole("button", { name: "Separate Tea House Kandy" }).click();
  await expect(dialog.getByRole("checkbox", { name: /^Tea House Kandy/ })).toBeVisible();
  // Separated shops are not suggested again.
  await expect(dialog.getByRole("region", { name: "Suggestions" })).toHaveCount(0);
  await dialog.getByRole("button", { name: "Close" }).click();
  await expect(page.getByText("Showing 1 of")).toBeVisible();
  await expect(filter.locator("option", { hasText: "Tea House Kandy" })).toHaveCount(1);
});

test("similar shop names are suggested for merging", async ({ page }) => {
  for (const [i, shop] of ["Sunrise", "sunrise", "Sunrize", "Moonlight", "Moonlight Galle"].entries()) {
    await addManualBill(page, { shop, category: "Dining", lines: [{ name: "Cake", price: 20 + i }] });
  }
  const dialog = page.getByRole("dialog", { name: "Merge shops" });
  await page.getByRole("button", { name: "Merge shops 2 suggested" }).click();
  await dialog.getByRole("button", { name: "Merge into Sunrise" }).click();
  await expect(dialog.getByText("Merged: Sunrize")).toBeVisible();
  await dialog.getByRole("button", { name: "Moonlight, Moonlight Galle are different shops" }).click();
  await expect(dialog.getByRole("region", { name: "Suggestions" })).toHaveCount(0);

  await page.reload();
  await expect(page.getByRole("button", { name: "Merge shops", exact: true })).toBeVisible();
});

test("bills can be filtered by a custom date range", async ({ page }) => {
  for (const [day, price] of [["10", 41], ["20", 42]] as const) {
    await addManualBill(page, { shop: "Old Diary", date: `2025-03-${day}`, category: "Dining", lines: [{ name: "Pie", price }] });
  }
  await page.locator("#flt-period").selectOption("Custom dates");
  await expect(page.locator("#flt-from")).toHaveValue(/-01$/);
  await page.locator("#flt-from").fill("2025-03-10");
  await page.locator("#flt-to").fill("2025-03-20");
  await expect(page.getByText("Showing 2 of")).toContainText("10 Mar 2025 – 20 Mar 2025");
  await page.locator("#flt-to").fill("2025-03-19");
  await expect(page.getByText("Showing 1 of")).toBeVisible();
  await page.locator("#flt-from").fill("");
  await expect(page.getByText("Until 19 Mar 2025").first()).toBeVisible();

  await page.getByRole("button", { name: "Clear filters" }).click();
  await expect(page.locator("#flt-from")).toHaveCount(0);
  await expect(page.locator("#flt-period")).toHaveValue("all");
});

test("recent bills are split into pages, and a saved bill opens on its page", async ({ page }) => {
  await page.goto("/");
  const recent = page.getByRole("region", { name: "Recent bills" });
  const pager = recent.getByRole("navigation", { name: "Recent bills pages" });
  const oldest = recent.getByRole("button", { name: "Expand bill from Old Diary" });
  await expect(pager.getByText(/^1–10 of/)).toBeVisible();
  await expect(oldest).toHaveCount(0);
  await expect(pager.getByRole("button", { name: "Previous" })).toBeDisabled();
  await pager.getByRole("button", { name: "Next" }).click();
  await expect(pager.getByText(/^11–/)).toBeVisible();
  await expect(oldest).toHaveCount(2);
  await expect(pager.getByRole("button", { name: "Next" })).toBeDisabled();

  // Filtering starts again from the first page; a short list has no pager.
  await page.locator("#flt-shop").selectOption("Old Diary");
  await expect(oldest).toHaveCount(2);
  await expect(pager).toHaveCount(0);

  // A bill dated long ago lands on the last page, which opens by itself.
  await addManualBill(page, { shop: "Ancient Shop", date: "2024-01-05", category: "Dining", lines: [{ name: "Bun", price: 9 }] });
  await expect(pager.getByText(/^11–/)).toBeVisible();
  await expect(page.getByRole("heading", { name: "Ancient Shop" })).toBeVisible();
  await pager.getByRole("combobox", { name: "Page" }).selectOption("1");
  await expect(pager.getByText(/^1–10 of/)).toBeVisible();
});

test("a bill can be deleted", async ({ page }) => {
  await addManualBill(page, { shop: "Gone Store", category: "Groceries", lines: [{ name: "Milk", price: 90 }] });
  await openBill(page, "Gone Store");
  page.once("dialog", (d) => d.accept());
  await page.getByRole("region", { name: "Bill details" }).getByRole("button", { name: "Delete", exact: true }).click();
  await expect(page.getByRole("region", { name: "Bill details" })).toHaveCount(0);
  await expect(page.getByRole("button", { name: /bill from Gone Store/ })).toHaveCount(0);
});
