import { expect, test, type Browser, type Page } from "@playwright/test";
import { OWNER, OWNER_SESSION, openBill, openTab } from "./helpers";
import { startMailServer } from "./mail";

// Runs after the other files, using the bills they saved.
const MEMBER = { name: "Limited Member", password: "limited-pass" };
const PNG = Buffer.from("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==", "base64");

let memberId = 0;
test.beforeAll(async ({ browser }) => {
  const page = await (await browser.newContext({ storageState: OWNER_SESSION })).newPage();
  const added = await page.request.post("/api/auth/members", { data: MEMBER });
  memberId = (await added.json()).id;
  await page.context().close();
});
test.afterAll(async ({ browser }) => {
  const page = await (await browser.newContext({ storageState: OWNER_SESSION })).newPage();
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
  await expect(member.getByRole("heading", { name: "Members", exact: true })).toBeVisible();
  await member.context().close();

  const owner = (await (await page.request.get("/api/auth/session")).json()).user.id;
  expect((await page.request.put(`/api/auth/members/${owner}/access`, { data: { expenses: 0, budgets: 0, shopping: 0 } })).status()).toBe(422);
});

test("the owner turns single features off and on for a member", async ({ page, browser }) => {
  await page.request.put(`/api/auth/members/${memberId}/access`, { data: { expenses: 2, budgets: 2, shopping: 2 } });
  await page.goto("/#members");
  const turn = async (feature: string, on: boolean) => {
    const toggle = page.getByRole("switch", { name: `${MEMBER.name}: ${feature}` });
    await Promise.all([page.waitForResponse((r) => r.url().endsWith("/features") && r.status() === 204), toggle.click()]);
    await expect(toggle).toBeChecked({ checked: on });
    await expect(toggle).toBeEnabled();
  };
  for (const feature of ["Scan bills", "Delete bills", "Export bills", "Statistics", "Prices", "Who owes whom", "Pantry", "Reminders"]) await turn(feature, false);

  const member = await asMember(browser);
  await member.goto("/");
  const menu = member.getByRole("navigation", { name: "Main" }).first();
  await expect(menu.getByRole("button", { name: "Budgets & bills" })).toBeVisible();
  for (const hidden of ["Statistics", "Prices", "Pantry"]) await expect(menu.getByRole("button", { name: hidden })).toHaveCount(0);
  await expect(member.getByRole("button", { name: "Enter a bill by hand" })).toBeVisible();
  await expect(member.getByText("Upload a bill")).toHaveCount(0);
  await expect(member.getByRole("button", { name: "Export" })).toHaveCount(0);
  const refused = [["get", "statistics"], ["get", "charts"], ["post", "superset/guest-token"], ["get", "prices"], ["get", "balances"], ["post", "settlements"], ["get", "bills/export"], ["post", "scan"], ["delete", "bills/1"], ["post", "pantry"], ["put", "pantry/categories"]];
  for (const [method, route] of refused) expect((await member.request.fetch(`/api/${route}`, { method, data: method === "get" || method === "delete" ? undefined : {} })).status(), `${method} ${route}`).toBe(403);
  const home = await (await member.request.get("/api/pantry")).json();
  expect(home.pantry).toEqual([]);
  expect(await (await member.request.get("/api/alerts")).json()).toEqual([]);
  expect((await member.request.get("/api/shopping/known")).status()).toBe(200);
  expect((await member.request.put(`/api/auth/members/${memberId}/features`, { data: { off: [] } })).status()).toBe(403);
  expect((await page.request.put(`/api/auth/members/${memberId}/features`, { data: { off: ["nonsense"] } })).status()).toBe(422);

  await turn("Statistics", true);
  await member.reload();
  await expect(menu.getByRole("button", { name: "Statistics" })).toBeVisible();
  expect((await member.request.get("/api/statistics")).status()).toBe(200);
  await member.context().close();
  await page.request.put(`/api/auth/members/${memberId}/features`, { data: { off: [] } });
});

test("the household has its own branding, and each member their own theme", async ({ page, browser }) => {
  await page.goto("/#settings/branding");
  const branding = page.getByRole("region", { name: "Organization branding" });
  await branding.getByLabel("Organization name").fill("Perera Home");
  await branding.getByRole("button", { name: "Ocean" }).click();
  await branding.getByRole("button", { name: "Save branding" }).click();
  await expect(branding.getByText("Branding saved.")).toBeVisible();
  await branding.locator("input[type=file]").setInputFiles({ name: "logo.png", mimeType: "image/png", buffer: PNG });
  await expect(branding.getByAltText("Current logo")).toBeVisible();
  await expect.poll(() => mainColour(page)).toBe("#123f5c");
  await expect(page).toHaveTitle("Settings · Perera Home");
  expect((await page.request.put("/api/branding/logo", { data: "<svg xmlns='http://www.w3.org/2000/svg'/>" })).status()).toBe(422);

  const visitor = await (await browser.newContext({ storageState: { cookies: [], origins: [] } })).newPage();
  await visitor.goto("/");
  await expect(visitor.getByText("Expense tracker")).toBeVisible();
  await expect.poll(() => mainColour(visitor)).toBe("#43184c");
  expect((await visitor.request.get("/api/branding/logo")).status()).toBe(401);
  // A device that has signed in opens the sign-in page as that organization's.
  expect((await visitor.request.post("/api/auth/login", { data: { ...MEMBER, organization: "PERERA HOME" } })).status()).toBe(200);
  await visitor.reload();
  await expect(visitor).toHaveTitle("Expenses · Perera Home");
  await visitor.getByRole("navigation", { name: "Main" }).first().getByRole("button", { name: "Sign out" }).click();
  await expect(visitor.getByText("Perera Home")).toBeVisible();
  await expect(visitor.getByLabel("Organization")).toHaveValue("Perera Home");
  await expect.poll(() => mainColour(visitor)).toBe("#123f5c");
  await visitor.context().close();

  const member = await asMember(browser);
  // The owner's sections are closed to members, also by their address.
  await member.goto("/#settings/branding");
  await expect(member.getByRole("region", { name: "Your profile" })).toBeVisible();
  await expect(member.getByRole("region", { name: "Organization branding" })).toHaveCount(0);
  await expect(member.getByRole("navigation", { name: "Settings" }).getByRole("link")).toHaveText(["Your profile", "Your theme"].map((t) => new RegExp(t)));
  await member.getByRole("link", { name: "Your theme" }).click();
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
  await expect(theme.getByRole("button", { name: "Use the organization's theme" })).toBeVisible();
  await member.reload();
  await expect.poll(() => mainColour(member)).toBe("#14452f");
  await page.reload();
  await expect.poll(() => mainColour(page)).toBe("#123f5c");

  await theme.getByRole("button", { name: "Use the organization's theme" }).click();
  await expect.poll(() => mainColour(member)).toBe("#123f5c");
  await member.context().close();
});

test("a member manages their own profile", async ({ page, browser }) => {
  const paid = await page.request.post("/api/settlements", { data: { from: MEMBER.name, to: OWNER.name, amount: 321 } });
  expect(paid.ok()).toBe(true);
  const member = await asMember(browser);
  const otherDevice = await asMember(browser);
  await member.goto("/#settings");
  const profile = member.getByRole("region", { name: "Your profile" });

  await profile.getByLabel("Your name").fill(OWNER.name.toUpperCase());
  await profile.getByRole("button", { name: "Save profile" }).click();
  await expect(profile.getByText("That name is already used.")).toBeVisible();
  await profile.getByLabel("Your name").fill("Renamed Member");
  await profile.getByLabel("Your WhatsApp number").fill("0771234599");
  await profile.getByRole("button", { name: "Save profile" }).click();
  await expect(profile.getByText("Profile saved.")).toBeVisible();
  await expect(member.getByRole("button", { name: "Renamed Member" })).toBeVisible();

  // What they paid follows the new name, and a chart they make is theirs.
  const settlements = (await (await page.request.get("/api/balances")).json()).settlements as { id: number; from: string; amount: number }[];
  const settlement = settlements.find((s) => s.amount === 321)!;
  expect(settlement.from).toBe("Renamed Member");
  const chart = await member.request.post("/api/charts", { data: { title: "Mine", measure: "amount", groupBy: "category", period: "all", chartType: "bar", top: 5 } });
  expect(chart.status(), await chart.text()).toBe(200);
  const charts = (await (await page.request.get("/api/charts")).json()) as { id: number; title: string; createdBy: string }[];
  expect(charts.find((c) => c.title === "Mine")!.createdBy).toBe("Renamed Member");

  await profile.getByLabel("Current password").fill("not-the-password");
  await profile.getByLabel("New password", { exact: true }).fill("a-new-password");
  await profile.getByLabel("Repeat new password").fill("a-new-password");
  await profile.getByRole("button", { name: "Change password" }).click();
  await expect(profile.getByText("The current password is not right.")).toBeVisible();
  await profile.getByLabel("Current password").fill(MEMBER.password);
  await profile.getByRole("button", { name: "Change password" }).click();
  await expect(profile.getByText("Password changed.")).toBeVisible();

  // This device stays signed in; the other one does not.
  expect((await member.request.get("/api/dashboard")).status()).toBe(200);
  expect((await otherDevice.request.get("/api/dashboard")).status()).toBe(401);
  expect((await otherDevice.request.post("/api/auth/login", { data: { name: "Renamed Member", password: MEMBER.password } })).status()).toBe(401);
  expect((await otherDevice.request.post("/api/auth/login", { data: { name: "Renamed Member", password: "a-new-password" } })).status()).toBe(200);

  await page.request.delete(`/api/settlements/${settlement.id}`);
  await page.request.delete(`/api/charts/${charts.find((c) => c.title === "Mine")!.id}`);
  await member.context().close();
  await otherDevice.context().close();
  signedIn = undefined;
});

test("a member has a photo, resets a forgotten password by email, and leaves", async ({ page, browser }) => {
  const mail = await startMailServer();
  const LEAVER = { name: "Leaving Member", password: "leaving-pass" };
  const nobody = { storageState: { cookies: [], origins: [] } };
  try {
    const site = new URL((await page.goto("/"))!.url()).origin;
    const { id } = await (await page.request.post("/api/auth/members", { data: LEAVER })).json();
    expect((await page.request.post("/api/settlements", { data: { from: LEAVER.name, to: OWNER.name, amount: 654 } })).ok()).toBe(true);
    const settings = { host: "localhost", port: mail.port, address: "home@example.com", password: "mail-password" };
    expect((await page.request.put("/api/settings/email", { data: { ...settings, site: "javascript:alert(1)" } })).status()).toBe(422);
    expect((await page.request.put("/api/settings/email", { data: { ...settings, site: `${site}/anything` } })).status()).toBe(204);

    const member = await (await browser.newContext(nobody)).newPage();
    expect((await member.request.post("/api/auth/login", { data: LEAVER })).status()).toBe(200);
    await member.goto("/#settings");
    const profile = member.getByRole("region", { name: "Your profile" });

    // The photo is shown to the household, and only pictures are taken.
    await profile.locator("input[type=file]").setInputFiles({ name: "me.png", mimeType: "image/png", buffer: PNG });
    await expect(profile.getByRole("button", { name: "Remove photo" })).toBeVisible();
    expect((await member.request.put("/api/auth/profile/photo", { data: "<svg xmlns='http://www.w3.org/2000/svg'/>" })).status()).toBe(422);
    const photo = `/api/auth/members/${id}/photo`;
    const seen = await page.request.get(photo);
    expect(seen.headers()["content-type"]).toBe("image/jpeg");
    await page.goto("/#members");
    await expect(page.locator(`img[src^="${photo}"]`).first()).toBeVisible();
    const visitor = await (await browser.newContext(nobody)).newPage();
    expect((await visitor.request.get(photo)).status()).toBe(401);

    // A new email needs the right password, and only its member sees it.
    await profile.getByLabel("Your email").fill("leaver@example.com");
    await profile.getByLabel("Confirm with your password").fill("not-the-password");
    await profile.getByRole("button", { name: "Save profile" }).click();
    await expect(profile.getByText("Enter your current password to change your email.")).toBeVisible();
    await profile.getByLabel("Confirm with your password").fill(LEAVER.password);
    await profile.getByRole("button", { name: "Save profile" }).click();
    await expect(profile.getByText("Profile saved.")).toBeVisible();
    expect(await (await page.request.get("/api/auth/members")).text()).not.toContain("leaver@example.com");

    // Asking says the same for an address nobody uses, and sends nothing.
    await visitor.goto("/");
    for (const address of ["nobody@example.com", "leaver@example.com"]) {
      await visitor.getByRole("button", { name: "Forgot password?" }).click();
      await visitor.getByLabel("Email").fill(address);
      await visitor.getByRole("button", { name: "Send link" }).click();
      await expect(visitor.getByText(`If a member uses ${address}, a link is on its way.`)).toBeVisible();
      await visitor.getByRole("button", { name: "Back to sign in" }).click();
    }
    await expect.poll(() => mail.messages.length).toBe(1);
    expect(mail.messages[0].to).toBe("leaver@example.com");
    const link = mail.messages[0].text.match(/http:\/\/\S+#reset=1\.[0-9a-f]{64}/)![0];
    expect(link.startsWith(`${site}/#`)).toBe(true);

    await visitor.goto(link);
    await visitor.reload();
    await expect(visitor.getByRole("heading", { name: "Choose a new password" })).toBeVisible();
    await visitor.getByLabel("Password", { exact: true }).fill("brand-new-pass");
    await visitor.getByLabel("Repeat password").fill("brand-new-pass");
    await visitor.getByRole("button", { name: "Save password" }).click();
    await expect(visitor.getByRole("navigation", { name: "Main" }).first()).toBeVisible();
    expect(visitor.url()).not.toContain("reset=");
    expect((await member.request.get("/api/dashboard")).status()).toBe(401);
    expect((await page.request.post("/api/auth/reset", { data: { token: link.split("#reset=")[1], password: "another-pass" } })).status()).toBe(422);

    await visitor.goto("/#settings");
    const own = visitor.getByRole("region", { name: "Your profile" });
    await own.getByRole("button", { name: "Leave organization" }).click();
    await own.getByLabel("Your password").fill("wrong-password");
    await own.getByRole("button", { name: "Leave", exact: true }).click();
    await expect(own.getByText("The password is not right.")).toBeVisible();
    await own.getByLabel("Your password").fill("brand-new-pass");
    await own.getByRole("button", { name: "Leave", exact: true }).click();
    await expect(visitor.getByRole("heading", { name: "Sign in" })).toBeVisible();
    expect((await page.request.get(photo)).status()).toBe(404);
    const { settlements } = await (await page.request.get("/api/balances")).json() as { settlements: { id: number; from: string; amount: number }[] };
    const kept = settlements.find((s) => s.amount === 654)!;
    expect(kept.from).toBe(LEAVER.name);
    await page.request.delete(`/api/settlements/${kept.id}`);
    expect((await page.request.post("/api/auth/leave", { data: { password: OWNER.password } })).status()).toBe(422);
    await member.context().close();
    await visitor.context().close();
  } finally {
    await page.request.delete("/api/settings/email");
    mail.close();
  }
});
