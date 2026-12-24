import { expect, test, type Browser, type Page } from "@playwright/test";
import { OWNER } from "./helpers";
import { startMailServer } from "./mail";

const NOBODY = { storageState: { cookies: [], origins: [] } };
const PNG = Buffer.from("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==", "base64");

// The same person, shop, item and category in every organization, with different amounts.
const SHARED = { name: "Sam", password: "same-password" };
const TRADERS = "Perera Traders";
const CLUB = "Book Club";

const visitor = async (browser: Browser) => (await browser.newContext(NOBODY)).newPage();

async function signedIn(browser: Browser, organization: string) {
  const page = await visitor(browser);
  expect((await page.request.post("/api/auth/login", { data: { organization, ...SHARED } })).status()).toBe(200);
  return page;
}

async function addBill(page: Page, amount: number, day: number, item = "Same item") {
  const bill = {
    lang: "en", merchant: "Same Shop", date: `2026-12-${String(day).padStart(2, "0")}`, amount, category: "Same category", suggestedCategory: "Same category",
    items: [{ name: item, qty: 1, price: amount, amount }], charges: [], manual: true, paidBy: SHARED.name,
  };
  const saved = await page.request.post("/api/bills", { multipart: { bill: JSON.stringify(bill) } });
  expect(saved.status(), await saved.text()).toBe(201);
  return (await saved.json()).id as number;
}

test("anyone registers an organization and signs in to it by name", async ({ browser }) => {
  const page = await visitor(browser);
  await page.goto("/");
  await page.getByRole("button", { name: "Register an organization" }).click();
  await page.getByLabel("Organization name").fill("home");
  await page.getByLabel("Your name").fill(SHARED.name);
  await page.getByLabel("Password", { exact: true }).fill(SHARED.password);
  await page.getByLabel("Repeat password").fill(SHARED.password);
  // Checked while typing, whatever the capitals; every word gets a capital.
  await expect(page.getByLabel("Organization name")).toHaveValue("Home");
  await expect(page.getByText("Another organization already uses that name.")).toBeVisible();
  await expect(page.getByRole("button", { name: "Create organization" })).toBeDisabled();
  await page.getByLabel("Organization name").fill("");
  await page.getByLabel("Organization name").pressSequentially("perera trders");
  await expect(page.getByLabel("Organization name")).toHaveValue("Perera Trders");
  // The cursor stays put while correcting the middle of a name.
  for (let i = 0; i < 4; i++) await page.keyboard.press("ArrowLeft");
  await page.keyboard.type("a");
  await expect(page.getByLabel("Organization name")).toHaveValue(TRADERS);
  await expect(page.getByText("That name is free.")).toBeVisible();
  await page.getByRole("button", { name: "Create organization" }).click();
  await expect(page).toHaveTitle(`Expenses · ${TRADERS}`, { timeout: 30_000 });
  expect((await (await page.request.get("/api/dashboard")).json()).allCount).toBe(0);

  await page.getByRole("navigation", { name: "Main" }).first().getByRole("button", { name: "Sign out" }).click();
  await expect(page.getByLabel("Organization")).toHaveValue(TRADERS);
  const wrong = async (organization: string, password: string) => {
    await page.getByLabel("Organization").fill(organization);
    await page.getByLabel("Name", { exact: true }).fill(SHARED.name);
    await page.getByLabel("Password").fill(password);
    await page.getByRole("button", { name: "Sign in" }).click();
    await expect(page.getByText("That organization, name or password is not right.")).toBeVisible();
  };
  await wrong("Nobody Ltd", SHARED.password);
  await wrong(TRADERS, "not-the-password");
  // A blank organization is the first one, which does not know this person.
  await wrong("", SHARED.password);
  await page.getByLabel("Organization").fill(TRADERS.toLowerCase());
  await page.getByLabel("Password").fill(SHARED.password);
  await page.getByRole("button", { name: "Sign in" }).click();
  await expect(page).toHaveTitle(`Expenses · ${TRADERS}`);
  await page.context().close();
});

test("organizations never see each other's data", async ({ page: home, browser }) => {
  const other = await visitor(browser);
  expect((await other.request.post("/api/organizations", { data: { organization: CLUB, ...SHARED } })).status()).toBe(200);
  expect((await home.request.post("/api/auth/members", { data: SHARED })).status()).toBe(200);
  const traders = await signedIn(browser, TRADERS);
  const all = [home, traders, other];

  // Ids differ between the organizations, so a mixed-up name would show.
  await home.request.post("/api/categories", { data: { name: "Only at home" } });
  await addBill(await prepare(home), 1, 20, "Only at home item");
  for (const page of [traders, other]) await prepare(page);

  // All at once, so anything shared between requests would be caught.
  await Promise.all(Array.from({ length: 8 }, (_, i) => [addBill(home, 10, i + 1), addBill(traders, 200, i + 1), addBill(other, 3000, i + 1)]).flat());
  const expected = [81, 1600, 24000];
  for (const [i, page] of all.entries()) {
    const board = await (await page.request.get("/api/dashboard?period=all")).json();
    const rows = await Promise.all(Array.from({ length: 3 }, async () => (await page.request.get("/api/bills/export")).text()));
    for (const csv of rows) {
      const amounts = csv.split("\n").filter((l) => l.includes("Same Shop"));
      expect(amounts.length).toBe(i === 0 ? 9 : 8);
    }
    expect(board.shops).toEqual(["Same Shop"]);
    expect(board.allCount).toBe(i === 0 ? 9 : 8);
    const statistics = await (await page.request.get("/api/statistics")).json();
    expect(statistics.months.reduce((sum: number, m: { total: number }) => sum + m.total, 0)).toBe(expected[i]);
    const balances = await (await page.request.get("/api/balances")).json();
    expect(balances.members.find((m: { member: string }) => m.member === SHARED.name).paid).toBe(expected[i]);
  }

  // Put something only the first organization has behind every kind of read.
  await home.request.post("/api/pantry", { data: { name: "Secret rice", qty: 1, unit: "kg" } });
  await home.request.post("/api/shopping", { data: { name: "Secret soap" } });
  await home.request.post("/api/goals", { data: { name: "Secret goal", target: 100, dueDate: "2027-12-01" } });
  await home.request.post("/api/recurring", { data: { name: "Secret rent", amount: 5, dayOfMonth: 1, category: "Only at home" } });
  await home.request.post("/api/charts", { data: { title: "Secret chart", measure: "amount", groupBy: "category", period: "all", chartType: "bar", top: 5 } });
  const secret = /secret (rice|soap|goal|rent|chart)|only at home|E2E Owner/i;
  const routes = ["dashboard?period=all", "bills/export", "shops", "statistics", "prices", "planning", "pantry", "shopping/suggestions", "shopping/last-month", "shopping/known", "balances", "charts", "alerts", "auth/session", "auth/members", "auth/requests", "auth/invites", "branding", "settings/email", "settings/whatsapp", "superset"];
  let found = "";
  for (const route of routes) {
    found += await (await home.request.get(`/api/${route}`)).text();
    for (const page of [traders, other]) {
      const response = await page.request.get(`/api/${route}`);
      expect(response.status(), route).toBe(200);
      expect(await response.text(), route).not.toMatch(secret);
    }
  }
  for (const word of ["Secret rice", "Secret soap", "Secret goal", "Secret rent", "Secret chart", "Only at home item"]) expect(found).toContain(word);

  // Ids that exist in the first organization only, or mean something else there.
  const members = await (await home.request.get("/api/auth/members")).json() as { id: number; name: string }[];
  const homeBills = (await (await home.request.get("/api/dashboard?period=all")).json()).bills as { id: number }[];
  const highest = Math.max(...homeBills.map((b) => b.id));
  expect((await home.request.get(`/api/bills/${highest}`)).status()).toBe(200);
  expect((await traders.request.get(`/api/bills/${highest}`)).status()).toBe(404);
  expect((await traders.request.delete(`/api/bills/${highest}`)).status()).toBe(404);
  const last = Math.max(...members.map((m) => m.id));
  expect((await traders.request.delete(`/api/auth/members/${last}`)).status()).toBe(404);

  // Pictures stay with their organization, even at the same address.
  expect((await home.request.put("/api/auth/profile/photo", { data: PNG })).status()).toBe(204);
  expect((await home.request.put("/api/branding/logo", { data: PNG })).status()).toBe(204);
  const owner = members.find((m) => m.name === OWNER.name)!.id;
  expect((await home.request.get(`/api/auth/members/${owner}/photo`)).status()).toBe(200);
  expect((await traders.request.get(`/api/auth/members/${owner}/photo`)).status()).toBe(404);
  expect((await home.request.get("/api/branding/logo")).status()).toBe(200);
  expect((await traders.request.get("/api/branding/logo")).status()).toBe(404);
  await home.request.delete("/api/branding/logo");

  // WhatsApp reaches each one at its own address.
  const path = async (page: Page) => (await (await page.request.get("/api/settings/whatsapp")).json()).webhookPath as string;
  expect(await path(home)).toBe("/api/whatsapp/webhook");
  expect(await path(traders)).toMatch(/^\/api\/whatsapp\/webhook\/\d+$/);
  const whatsApp = { verifyToken: "traders-token", appSecret: "s", accessToken: "a", phoneNumberId: "1" };
  expect((await traders.request.put("/api/settings/whatsapp", { data: whatsApp })).status()).toBe(204);
  const verify = "?hub.mode=subscribe&hub.verify_token=traders-token&hub.challenge=yes";
  expect(await (await other.request.get(`${await path(traders)}${verify}`)).text()).toBe("yes");
  expect((await other.request.get(`${await path(home)}${verify}`)).status()).toBe(403);
  expect((await other.request.get(`${await path(other)}${verify}`)).status()).toBe(403);
  await traders.context().close();
  await other.context().close();
});

/** Makes sure the category every bill uses exists. */
async function prepare(page: Page) {
  expect((await page.request.post("/api/categories", { data: { name: "Same category" } })).status()).toBe(204);
  return page;
}

test("each organization has its own branding, and names stay unique", async ({ page: home, browser }) => {
  const traders = await signedIn(browser, TRADERS);
  const save = (page: Page, name: string, main: string) => page.request.put("/api/branding", { data: { name, theme: { main, highlight: null } } });
  expect((await save(traders, "BOOK CLUB", "#14452f")).status()).toBe(422);
  expect((await save(traders, "", "#14452f")).status()).toBe(422);
  expect((await save(traders, "Perera & Sons", "#14452f")).status()).toBe(204);
  await traders.goto("/");
  await expect(traders).toHaveTitle("Expenses · Perera & Sons");
  await expect.poll(() => traders.evaluate(() => getComputedStyle(document.documentElement).getPropertyValue("--color-brand").trim())).toBe("#14452f");
  await home.goto("/");
  await expect(home).toHaveTitle("Expenses · Expense tracker");

  // The new name signs in from now on, and the old one is free again.
  const page = await visitor(browser);
  const signIn = (organization: string) => page.request.post("/api/auth/login", { data: { organization, ...SHARED } });
  expect((await signIn(TRADERS)).status()).toBe(401);
  expect((await signIn("perera & sons")).status()).toBe(200);
  expect((await save(traders, TRADERS, "#14452f")).status()).toBe(204);
  await page.context().close();
  await traders.context().close();
});

test("invitations and password links open their own organization only", async ({ browser }) => {
  const mail = await startMailServer();
  try {
    const traders = await signedIn(browser, TRADERS);
    const site = new URL((await traders.goto("/"))!.url()).origin;
    expect((await traders.request.put("/api/settings/email", { data: { host: "localhost", port: mail.port, address: "traders@example.com", password: "p", site } })).status()).toBe(204);
    expect((await traders.request.post("/api/auth/invites", { data: { email: "guest@example.com" } })).status()).toBe(204);
    expect(mail.messages.at(-1)!.text).toContain(TRADERS);
    const [link, id, token] = mail.messages.at(-1)!.text.match(/http:\/\/\S+#join=(\d+)\.([0-9a-f]{64})/)!;
    const guest = await visitor(browser);
    for (const wrong of [`1.${token}`, `${Number(id) + 1}.${token}`, `999.${token}`, token, `x.${token}`])
      expect((await guest.request.post("/api/auth/invites/accept", { data: { token: wrong, name: "Guest", password: "guest-password" } })).status(), wrong).toBe(422);
    await guest.goto(link);
    await guest.getByLabel("Name").fill("Guest");
    await guest.getByLabel("Password", { exact: true }).fill("guest-password");
    await guest.getByLabel("Repeat password").fill("guest-password");
    await guest.getByRole("button", { name: "Create account" }).click();
    await expect(guest).toHaveTitle(`Expenses · ${TRADERS}`);

    // The same address in another organization gets nothing.
    const before = mail.messages.length;
    await guest.request.post("/api/auth/forgot", { data: { organization: CLUB, email: "guest@example.com" } });
    await guest.request.post("/api/auth/forgot", { data: { organization: "Nobody Ltd", email: "guest@example.com" } });
    await guest.request.post("/api/auth/forgot", { data: { organization: TRADERS, email: "guest@example.com" } });
    await expect.poll(() => mail.messages.length).toBe(before + 1);
    const reset = mail.messages.at(-1)!.text.match(/#reset=(\d+)\.([0-9a-f]{64})/)!;
    expect(reset[1]).toBe(id);
    expect((await guest.request.post("/api/auth/reset", { data: { token: `1.${reset[2]}`, password: "changed-password" } })).status()).toBe(422);
    expect((await guest.request.post("/api/auth/reset", { data: { token: `${id}.${reset[2]}`, password: "changed-password" } })).status()).toBe(204);
    await guest.context().close();
    await traders.context().close();
  } finally {
    mail.close();
  }
});

test("failed registrations leave nothing behind, and there is a limit", async ({ browser }) => {
  const page = await visitor(browser);
  const register = (organization: string, more: object = {}) => page.request.post("/api/organizations", { data: { organization, ...SHARED, ...more } });
  expect((await register("Last One", { password: "short" })).status()).toBe(422);
  expect((await register("Last One", { name: "" })).status()).toBe(422);
  expect((await register("")).status()).toBe(422);
  expect((await register("x".repeat(41))).status()).toBe(422);
  // Two people wanting the same name at the same moment: one gets it.
  const both = await Promise.all([register("Last One"), register("last one")]);
  expect(both.map((r) => r.status()).sort()).toEqual([200, 422]);
  const full = await register("One Too Many");
  expect(full.status()).toBe(422);
  expect((await full.json()).detail).toContain("No more organizations");
  await page.context().close();
});
