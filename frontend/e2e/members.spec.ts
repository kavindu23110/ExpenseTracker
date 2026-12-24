import { expect, test, type Browser, type Page } from "@playwright/test";
import { openBill, openTab } from "./helpers";

// Runs after the other files, using the bills they saved.
const MEMBER = { name: "Limited Member", password: "limited-pass" };
const PNG = Buffer.from("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==", "base64");

let memberId = 0;
test.beforeAll(async ({ browser }) => {
  const page = await (await browser.newContext({ storageState: "e2e/.auth/owner.json" })).newPage();
  const added = await page.request.post("/api/auth/members", { data: MEMBER });
  memberId = (await added.json()).id;
  await page.context().close();
});
test.afterAll(async ({ browser }) => {
  const page = await (await browser.newContext({ storageState: "e2e/.auth/owner.json" })).newPage();
  await page.request.delete(`/api/auth/members/${memberId}`);
  await page.request.delete("/api/branding/logo");
  await page.request.put("/api/branding", { data: {} });
  await page.request.put("/api/auth/theme", { data: {} });
  await page.context().close();
});

let signedIn: Awaited<ReturnType<Awaited<ReturnType<Browser["newContext"]>>["storageState"]>> | undefined;
/** A page signed in as the member; signs in once, as sign-ins are limited. */
async function asMember(browser: Browser) {
  const context = await browser.newContext({ storageState: signedIn ?? { cookies: [], origins: [] } });
  const page = await context.newPage();
  if (!signedIn) {
    expect((await page.request.post("/api/auth/login", { data: MEMBER })).status()).toBe(200);
    signedIn = await context.storageState();
  }
  return page;
}

const mainColour = (page: Page) => page.evaluate(() => getComputedStyle(document.documentElement).getPropertyValue("--color-brand").trim());

test("the owner limits what a member can see and change", async ({ page, browser }) => {
  const member = await asMember(browser);
  await member.goto("/");
  const menu = member.getByRole("navigation", { name: "Main" }).first();
  await expect(menu.getByRole("button", { name: "Add a bill" })).toBeVisible();

  await page.goto("/#members");
  const saved = () => page.waitForResponse((r) => r.url().endsWith("/access") && r.status() === 204);
  await Promise.all([saved(), page.getByLabel(`${MEMBER.name}: Expenses`).selectOption("View only")]);
  await expect(page.getByLabel(`${MEMBER.name}: Expenses`)).toHaveValue("1");
  await Promise.all([saved(), page.getByLabel(`${MEMBER.name}: Budgets`).selectOption("No access")]);
  await expect(page.getByLabel(`${MEMBER.name}: Budgets`)).toHaveValue("0");

  await member.reload();
  await expect(menu.getByRole("button", { name: "Statistics" })).toBeVisible();
  await expect(menu.getByRole("button", { name: "Add a bill" })).toHaveCount(0);
  await expect(menu.getByRole("button", { name: "Budgets & bills" })).toHaveCount(0);
  await expect(member.getByRole("button", { name: "Enter a bill by hand" })).toHaveCount(0);
  const shop = (await (await member.request.get("/api/dashboard")).json()).bills[0].merchant;
  await openBill(member, shop);
  await expect(member.getByRole("button", { name: "Close bill details" })).toBeVisible();
  await expect(member.getByRole("button", { name: "Edit", exact: true })).toHaveCount(0);
  await expect(member.getByRole("button", { name: "Delete", exact: true })).toHaveCount(0);
  expect((await member.request.delete("/api/bills/1")).status()).toBe(403);
  expect((await member.request.get("/api/planning")).status()).toBe(403);

  // Shopping is still theirs to change.
  await openTab(member, "Pantry");
  await expect(member.getByRole("button", { name: "Add item" })).toBeVisible();

  // Without the first page, the app opens on one they may see.
  await page.request.put(`/api/auth/members/${memberId}/access`, { data: { expenses: 0, budgets: 0, shopping: 1 } });
  await member.goto("/#expenses");
  await member.reload();
  await expect(member.getByRole("heading", { name: "To buy", exact: true })).toBeVisible();
  await expect(member.getByRole("button", { name: "Add", exact: true })).toHaveCount(0);
  await member.setViewportSize({ width: 390, height: 844 });
  const phone = member.getByRole("navigation", { name: "Main" });
  await expect(phone.getByRole("button", { name: /^To buy/ })).toBeVisible();
  await expect(phone.getByRole("button", { name: "Add a bill" })).toHaveCount(0);
  await member.context().close();
});

test("a member with no access is refused everywhere", async ({ page, browser }) => {
  const set = (access: object) => page.request.put(`/api/auth/members/${memberId}/access`, { data: access });
  expect((await set({ expenses: 0, budgets: 0, shopping: 0 })).status()).toBe(204);
  expect((await set({ expenses: 9, budgets: 0, shopping: 0 })).status()).toBe(422);
  const member = await asMember(browser);
  const refused = {
    get: ["dashboard", "bills/1", "bills/1/file", "bills/export", "shops", "statistics", "prices", "balances", "charts", "superset", "planning", "pantry", "shopping/suggestions", "shopping/last-month", "shopping/known"],
    post: ["bills", "scan", "item-mappings", "shops/merge", "shops/different", "shops/separate", "settlements", "charts", "charts/preview", "superset/guest-token", "categories", "goals", "goals/1/savings", "recurring", "recurring/1/pay", "pantry", "pantry/1/adjust", "pantry/1/use-up", "shopping"],
    put: ["bills/1", "bills/1/category", "charts/1", "budgets", "recurring/1", "pantry/categories", "pantry/1/details", "pantry/1/qty", "shopping/1", "shopping/1/amount", `auth/members/${memberId}/access`, "branding", "branding/logo"],
    delete: ["bills/1", "settlements/1", "charts/1", "categories/Food", "goals/1", "recurring/1", "pantry/1", "shopping/1", "branding/logo"],
  };
  for (const [method, routes] of Object.entries(refused)) {
    for (const route of routes) {
      const response = await member.request.fetch(`/api/${route}`, { method, data: method === "get" || method === "delete" ? undefined : {} });
      expect(response.status(), `${method} ${route}`).toBe(403);
    }
  }
  expect(await (await member.request.get("/api/alerts")).json()).toEqual([]);
  await member.goto("/");
  await expect(member.getByRole("heading", { name: "Household", exact: true })).toBeVisible();
  await member.context().close();

  const owner = (await (await page.request.get("/api/auth/session")).json()).user.id;
  expect((await page.request.put(`/api/auth/members/${owner}/access`, { data: { expenses: 0, budgets: 0, shopping: 0 } })).status()).toBe(422);
});

test("the household has its own branding, and each member their own theme", async ({ page, browser }) => {
  await page.goto("/#settings");
  const branding = page.getByRole("region", { name: "Household branding" });
  await branding.getByLabel("Household name").fill("Perera home");
  await branding.getByRole("button", { name: "Ocean" }).click();
  await branding.getByRole("button", { name: "Save branding" }).click();
  await expect(branding.getByText("Branding saved.")).toBeVisible();
  await branding.locator("input[type=file]").setInputFiles({ name: "logo.png", mimeType: "image/png", buffer: PNG });
  await expect(branding.getByAltText("Current logo")).toBeVisible();
  await expect.poll(() => mainColour(page)).toBe("#123f5c");
  await expect(page).toHaveTitle("Settings · Perera home");
  expect((await page.request.put("/api/branding/logo", { data: "<svg xmlns='http://www.w3.org/2000/svg'/>" })).status()).toBe(422);

  const visitor = await (await browser.newContext({ storageState: { cookies: [], origins: [] } })).newPage();
  await visitor.goto("/");
  await expect(visitor.getByText("Perera home")).toBeVisible();
  await expect.poll(() => mainColour(visitor)).toBe("#123f5c");
  await visitor.context().close();

  const member = await asMember(browser);
  await member.goto("/#settings");
  await expect(member.getByRole("region", { name: "Household branding" })).toHaveCount(0);
  const theme = member.getByRole("region", { name: "Your theme" });
  await theme.getByRole("button", { name: "Forest" }).click();
  await expect.poll(() => mainColour(member)).toBe("#14452f");
  await theme.getByRole("button", { name: "Undo" }).click();
  await expect.poll(() => mainColour(member)).toBe("#123f5c");

  // A pale main colour is darkened, so the white text on it can be read.
  await theme.getByLabel("Main colour").fill("#ffee88");
  await expect(theme.getByText("Shown a little darker or lighter")).toBeVisible();
  await theme.getByRole("button", { name: "Forest" }).click();
  await theme.getByRole("button", { name: "Save theme" }).click();
  await expect(theme.getByRole("button", { name: "Use the household's theme" })).toBeVisible();
  await member.reload();
  await expect.poll(() => mainColour(member)).toBe("#14452f");
  await page.reload();
  await expect.poll(() => mainColour(page)).toBe("#123f5c");

  await theme.getByRole("button", { name: "Use the household's theme" }).click();
  await expect.poll(() => mainColour(member)).toBe("#123f5c");
  await member.context().close();
});
