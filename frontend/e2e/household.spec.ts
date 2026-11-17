import { expect, test } from "@playwright/test";
import { openTab } from "./helpers";

// Runs after bills.spec.ts, using the bills it saved.
test.describe.configure({ mode: "serial" });

test("grocery items from a saved bill go into the pantry", async ({ page }) => {
  await page.goto("/");
  await openTab(page, "Pantry");
  const categories = page.getByRole("region", { name: "Pantry categories" });
  await expect(categories.getByRole("button", { name: "Groceries" })).toHaveAttribute("aria-pressed", "true");
  const atHome = page.getByRole("region", { name: "Pantry", exact: true });
  await expect(atHome.getByText("Rice")).toBeVisible();
  await expect(atHome.getByText("Soap")).toHaveCount(0);
});

test("a category can be chosen to fill the pantry", async ({ page }) => {
  await page.goto("/");
  await openTab(page, "Pantry");
  const cleaning = () => page.getByRole("region", { name: "Pantry categories" }).getByRole("button", { name: "Cleaning" });
  await expect(cleaning()).toHaveAttribute("aria-pressed", "false");
  await cleaning().click();
  await expect(cleaning()).toHaveAttribute("aria-pressed", "true");
  await page.reload();
  await openTab(page, "Pantry");
  await expect(cleaning()).toHaveAttribute("aria-pressed", "true");
});

test("a monthly budget can be set", async ({ page }) => {
  await page.goto("/");
  await openTab(page, "Budgets & bills");
  await page.getByRole("button", { name: "Set budget for Groceries" }).click();
  await page.getByLabel("Monthly budget for Groceries").fill("5000");
  await page.getByRole("button", { name: "Save", exact: true }).click();
  await expect(page.getByRole("button", { name: "Set budget for Groceries" })).toHaveText("Change");
});

test("a member can build, save and delete a custom chart", async ({ page }) => {
  await page.goto("/");
  await openTab(page, "Statistics");
  const card = page.getByRole("region", { name: "My charts" });
  await card.getByRole("button", { name: "New chart" }).click();
  await card.getByLabel("Title").fill("Spend by shop");
  await card.getByLabel("Group by").selectOption("shop");
  await card.getByLabel("Period").selectOption("all");
  await card.getByRole("combobox", { name: /^Chart/ }).selectOption("table");
  await expect(card.getByRole("cell", { name: "Green Mart" })).toBeVisible();
  await card.getByRole("button", { name: "Save chart" }).click();

  const saved = page.getByRole("region", { name: "Spend by shop" });
  await expect(saved.getByRole("cell", { name: "Corner Shop" })).toBeVisible();

  page.once("dialog", (d) => d.accept());
  await saved.getByRole("button", { name: "Delete Spend by shop" }).click();
  await expect(saved).toHaveCount(0);
});
