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

test("a bill can be deleted", async ({ page }) => {
  await addManualBill(page, { shop: "Gone Store", category: "Groceries", lines: [{ name: "Milk", price: 90 }] });
  await openBill(page, "Gone Store");
  page.once("dialog", (d) => d.accept());
  await page.getByRole("region", { name: "Bill details" }).getByRole("button", { name: "Delete", exact: true }).click();
  await expect(page.getByRole("region", { name: "Bill details" })).toHaveCount(0);
  await expect(page.getByRole("button", { name: /bill from Gone Store/ })).toHaveCount(0);
});
