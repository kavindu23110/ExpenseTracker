import { expect, test } from "@playwright/test";
import { OWNER, openTab } from "./helpers";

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

test("long pantry and to buy lists have pages, and show an item just added", async ({ page }) => {
  for (let i = 10; i < 22; i++) {
    expect((await page.request.post("/api/pantry", { data: { name: `Jar ${i}`, qty: 1, unit: "" } })).ok()).toBe(true);
    expect((await page.request.post("/api/shopping", { data: { name: `Jar ${i}` } })).ok()).toBe(true);
  }
  await page.goto("/");
  // One name sorts first and the other last, so at least one is not on the page already open.
  for (const name of ["Aaa Spice", "Zzz Spice"]) {
    await openTab(page, "Pantry");
    const pantry = page.getByRole("region", { name: "Pantry", exact: true });
    await expect(pantry.getByRole("navigation", { name: "Pantry pages" })).toBeVisible();
    await pantry.getByLabel("Item", { exact: true }).fill(name);
    await pantry.getByRole("button", { name: "Add item" }).click();
    await expect(pantry.getByText(name, { exact: true })).toBeVisible();

    // The button also shows how many are left to buy.
    await page.getByRole("navigation", { name: "Main" }).first().getByRole("button", { name: /^To buy/ }).click();
    const list = page.getByRole("region", { name: "To buy list" });
    await expect(list.getByRole("navigation", { name: "Still to buy pages" })).toBeVisible();
    await list.getByRole("combobox", { name: "Add item" }).fill(name);
    await list.getByRole("button", { name: "Add", exact: true }).click();
    await expect(list.getByText(name, { exact: true })).toBeVisible();
  }
});

test("a monthly budget can be set", async ({ page }) => {
  await page.goto("/");
  await openTab(page, "Budgets & bills");
  await page.getByRole("button", { name: "Set budget for Groceries" }).click();
  await page.getByLabel("Monthly budget for Groceries").fill("5000");
  await page.getByRole("button", { name: "Save", exact: true }).click();
  await expect(page.getByRole("button", { name: "Set budget for Groceries" })).toHaveText("Change");
});

test("a recurring bill can be edited for chosen months", async ({ page }) => {
  await page.goto("/");
  await openTab(page, "Budgets & bills");
  const card = page.getByRole("region", { name: "Recurring bills" });
  await card.getByLabel("Bill", { exact: true }).fill("Fibre");
  await card.getByLabel("Usual amount").fill("1000");
  await card.getByLabel("Due day").fill("15");
  await card.getByRole("button", { name: "Add bill" }).click();
  await card.getByRole("button", { name: "Mark paid" }).click();
  await expect(card.getByText("Rs 1,000 usual")).toBeVisible();

  // From next month for two months: this month and its payment stay as they are.
  const form = card.getByRole("form", { name: "Edit Fibre" });
  await card.getByRole("button", { name: "Edit Fibre" }).click();
  await form.getByLabel("Usual amount").fill("1500");
  await form.getByLabel("From").selectOption({ index: (await form.getByLabel("From").evaluate((s: HTMLSelectElement) => s.selectedIndex)) + 1 });
  await form.getByLabel("Until").selectOption({ index: 2 });
  await expect(form.getByText("already logged")).toHaveCount(0);
  await form.getByRole("button", { name: "Save changes" }).click();
  await expect(form).toHaveCount(0);
  await expect(card.getByText("Rs 1,000 usual")).toBeVisible();
  await expect(card.getByText(/^From .*: Rs 1,500, due day 15/)).toBeVisible();
  await expect(card.getByText(/^From .*: Rs 1,000, due day 15/)).toBeVisible();

  // From this month on, correcting the payment already logged too.
  await card.getByRole("button", { name: "Edit Fibre" }).click();
  await form.getByLabel("Usual amount").fill("1200");
  await expect(form.getByText("1 payment already logged")).toBeVisible();
  await form.getByLabel(/Change the amount/).check();
  await form.getByRole("button", { name: "Save changes" }).click();
  await expect(card.getByText("Rs 1,200 usual")).toBeVisible();
  await expect(card.getByText(/^From .*: Rs/)).toHaveCount(0);
  await openTab(page, "Expenses");
  await expect(page.getByRole("region", { name: "Recent bills" }).getByRole("listitem").filter({ hasText: "Fibre" }).filter({ hasText: "Rs 1,200" })).toBeVisible();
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

test("a removed member keeps their name on what they paid", async ({ page }) => {
  await page.goto("/");
  const api = page.request;
  const nimal = { name: "Nimal", password: "nimal-password-1" };
  const members = async () => (await (await api.get("/api/auth/members")).json()) as { id: number; name: string }[];
  const add = async () => {
    expect((await api.post("/api/auth/members", { data: nimal })).ok()).toBe(true);
    return (await members()).find((m) => m.name === nimal.name)!.id;
  };
  const payer = async () => (await (await api.get("/api/balances")).json()).settlements[0].from;

  const first = await add();
  expect((await api.post("/api/settlements", { data: { from: nimal.name, to: OWNER.name, amount: 500 } })).ok()).toBe(true);
  expect((await api.delete(`/api/auth/members/${first}`)).ok()).toBe(true);
  expect((await members()).some((m) => m.name === nimal.name)).toBe(false);
  expect(await payer()).toBe(nimal.name);

  // The name is free again, for a new member with their own Id.
  const second = await add();
  expect(second).not.toBe(first);
  expect(await payer()).toBe(nimal.name);
  expect((await api.delete(`/api/auth/members/${second}`)).ok()).toBe(true);
});

test("each page has its own address, kept on refresh and by the back button", async ({ page }) => {
  await page.goto("/");
  await openTab(page, "Pantry");
  await page.reload();
  await expect(page.getByRole("heading", { name: "Pantry", exact: true })).toBeVisible();
  await openTab(page, "Prices");
  await page.getByRole("button", { name: "Price watch" }).click();
  await expect(page.getByRole("region", { name: "Price watch" })).toBeVisible();
  await page.goBack();
  await expect(page.getByRole("heading", { name: "Pantry", exact: true })).toBeVisible();
  await page.getByRole("button", { name: "Add a bill" }).first().click();
  await expect(page.getByRole("region", { name: "Scan a bill" })).toBeInViewport();
});

test("choosing a category in the spending panel filters the bills", async ({ page }) => {
  await page.goto("/");
  const dining = page.getByRole("region", { name: "Summary" }).getByRole("button", { name: /^Dining/ });
  await dining.click();
  await expect(page.locator("#flt-category")).toHaveValue("Dining");
  await expect(page.getByRole("region", { name: "Recent bills" }).getByText(/^Groceries, /)).toHaveCount(0);
  await dining.click();
  await expect(page.locator("#flt-category")).toHaveValue("");
});
