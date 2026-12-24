import { execFileSync } from "node:child_process";
import { createHash } from "node:crypto";
import { expect, test, type Browser, type Page } from "@playwright/test";

const NOBODY = { storageState: { cookies: [], origins: [] } };
const FIRM = "Galle Crafts";
const OTHER = "Kandy Teas";
const PASSWORD = "plans-password-1";
const PNG = Buffer.from("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==", "base64");
const FREE = 1;
const BUSINESS = 2;
const PROFESSIONAL = 3;
const WAITING = "Pay for Business";

const day = (days = 0) => {
  const d = new Date();
  d.setDate(d.getDate() + days);
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
};
const between = (from: string, until: string) => Math.round((Date.parse(until) - Date.parse(from)) / 86_400_000);
/** Moves an organization's plan in time, in the tests' own database. */
const plan = (firm: string, set: string) => execFileSync("sqlcmd", ["-S", "localhost", "-E", "-C", "-b", "-d", `ExpenseTracker_E2E${process.env.E2E_GROUP ?? ""}`, "-Q",
  `UPDATE p SET ${set} FROM directory.OrganizationPlans p JOIN directory.Organizations o ON o.Id = p.OrganizationId WHERE o.Name = N'${firm}'; IF @@ROWCOUNT <> 1 THROW 50000, 'No plan', 1`]);

async function as(browser: Browser, organization: string, name = "Olga") {
  const page = await (await browser.newContext(NOBODY)).newPage();
  expect((await page.request.post("/api/auth/login", { data: { organization, name, password: PASSWORD } })).status()).toBe(200);
  return page;
}
async function register(browser: Browser, organization: string) {
  const page = await (await browser.newContext(NOBODY)).newPage();
  const response = await page.request.post("/api/organizations", { data: { organization, name: "Olga", password: PASSWORD } });
  expect(response.status(), await response.text()).toBeLessThan(300);
  return page;
}
const json = async (page: Page, path: string) => {
  const response = await page.request.get(`/api/${path}`);
  expect(response.status(), path).toBe(200);
  return response.json();
};
type Method = "get" | "post" | "put" | "delete";
async function gives(page: Page, status: number, method: Method, path: string, data?: object) {
  const response = await page.request[method](`/api/${path}`, { data });
  const text = await response.text();
  expect(response.status(), `${method} ${path}: ${text}`).toBe(status);
  return text;
}
const slip = (page: Page, planId: number, isYearly = false, file: { name: string; mimeType: string; buffer: Buffer } = { name: "slip.png", mimeType: "image/png", buffer: PNG }) =>
  page.request.post("/api/plan/slips", { multipart: { planId: String(planId), isYearly: String(isYearly), file } });
const settings = async (page: Page) => {
  await page.goto("/#settings/plan");
  const card = page.getByRole("region", { name: "Plan and payment" });
  await expect(card).toBeVisible();
  return card;
};
const md5 = (text: string) => createHash("md5").update(text).digest("hex").toUpperCase();
/** A message as the card company sends it. */
function message(order: string, amount: string, status = "2", secret = "e2e-secret", currency = "LKR") {
  const start = `e2e-merchant${order}${amount}${currency}${status}`;
  return { merchant_id: "e2e-merchant", order_id: order, payment_id: "320", payhere_amount: amount, payhere_currency: currency, status_code: status, md5sig: md5(start + md5(secret)) };
}

test.describe.configure({ mode: "serial" });

test("a new organization tries the highest plan, and no plan can be bought before it has a price", async ({ browser }) => {
  const olga = await register(browser, FIRM);
  const page = await json(olga, "plan");
  expect([page.planId, page.isTrial, page.until, page.members]).toEqual([PROFESSIONAL, true, day(29), 1]);
  expect(page.plans.map((p: { monthlyPrice: number | null; yearlyPrice: number | null }) => [p.monthlyPrice, p.yearlyPrice])).toEqual([[null, null], [null, null], [null, null]]);
  const card = await settings(olga);
  await expect(card.getByText(/You are trying Professional until/)).toBeVisible();
  await expect(card.getByText("Can't be bought yet.")).toHaveCount(2);
  expect((await slip(olga, BUSINESS)).status()).toBe(422);
  await gives(olga, 422, "post", "plan/card", { planId: BUSINESS, isYearly: false, payer: { firstName: "O", lastName: "P", email: "olga@example.com", phone: "1", address: "2", city: "3" } });
  await gives(olga, 204, "put", "organization/parts", { on: ["pettyCash", "supplierBills", "projects", "bankMatching"] });
  await olga.context().close();
});

test("only the owner of the app sets prices and bank details", async ({ page, browser }) => {
  await page.goto("/#app");
  await expect(page.getByRole("heading", { name: "App administration" })).toBeVisible();
  for (const [name, month] of [["Business", "3000"], ["Professional", "6000"]]) {
    await page.getByRole("button", { name: `Edit ${name}` }).click();
    await page.getByLabel("Price for a month (Rs)").fill(month);
    await page.getByLabel("Price for a year (Rs)").fill(`${month}0`);
    await page.getByRole("button", { name: "Save plan" }).click();
    await expect(page.getByText(`Rs ${Number(month).toLocaleString("en-US")}.00 a month`, { exact: false })).toBeVisible();
  }
  await page.getByLabel("Bank details").fill("Test Bank, Galle\nAccount 000111");
  await page.getByRole("button", { name: "Save bank details" }).click();
  await expect(page.getByText("Bank details saved.")).toBeVisible();
  const admin = await json(page, "admin");
  expect(admin.bankDetails).toBe("Test Bank, Galle\nAccount 000111");
  const row = admin.organizations.find((o: { name: string }) => o.name === FIRM);
  expect([row.plan, row.isTrial, row.members]).toEqual(["Professional", true, 1]);
  // The household itself has no plan, not even for its owner.
  await gives(page, 403, "get", "plan");
  expect(admin.organizations.some((o: { id: number }) => o.id === 1)).toBe(false);
  await gives(page, 422, "put", "admin/plans/2", { name: "Professional", monthlyPrice: 3000, yearlyPrice: 30000, maxMembers: 15, dailyScans: 30, parts: [] });

  // An organization's owner is not the owner of the app, and nobody signed out is either.
  const olga = await as(browser, FIRM);
  const visitor = await (await browser.newContext(NOBODY)).newPage();
  for (const [method, path] of [["get", "admin"], ["get", "admin/waiting"], ["put", "admin/plans/2"], ["put", "admin/bank-details"], ["get", "admin/payments/1/slip"], ["post", "admin/payments/1/approve"], ["post", "admin/payments/1/refuse"]] as const) {
    await gives(olga, 403, method, path, method === "get" ? undefined : {});
    await gives(visitor, 401, method, path, method === "get" ? undefined : {});
  }
  await olga.goto("/#app");
  await expect(olga.getByRole("button", { name: "App administration" })).toHaveCount(0);
  await Promise.all([olga, visitor].map((p) => p.context().close()));
});

test("after the trial the free plan leaves everything readable and refuses changes", async ({ browser }) => {
  const olga = await as(browser, FIRM);
  const box = JSON.parse(await gives(olga, 200, "post", "cash/boxes", { name: "Till", holder: "Olga", fixedAmount: 1000, approvalLimit: null, lowAt: null })).id;
  await gives(olga, 204, "post", `cash/boxes/${box}/money`, { kind: "opening", amount: 1000, date: day() });
  await gives(olga, 200, "post", "projects", { name: "Shop Front", budget: null, isMonthly: false, isHidden: false });
  // Reminders reach the owner in the app.
  plan(FIRM, `PaidUntil = '${day(5)}'`);
  expect((await json(olga, "alerts")).find((a: { kind: string }) => a.kind === "plan").text).toContain(`trial ends on ${day(5)}`);

  plan(FIRM, `PaidUntil = '${day(-1)}'`);
  expect((await json(olga, "plan")).planId).toBe(FREE);
  const session = await json(olga, "auth/session");
  expect([session.parts, session.viewOnly.length]).toEqual([[], 4]);
  // Seeing and exporting still work, with the owner's switch still on; changing does not.
  await gives(olga, 200, "get", "cash");
  await gives(olga, 200, "get", `cash/boxes/${box}/report/export`);
  await gives(olga, 200, "get", "unpaid");
  await gives(olga, 200, "get", "bank");
  expect(await json(olga, "reports")).toContain("project");
  for (const [method, path] of [["post", "cash/boxes"], ["post", `cash/boxes/${box}/money`], ["post", `cash/boxes/${box}/advances`], ["post", "bills/1/payments"], ["post", "bills/1/credits"], ["post", "projects"], ["post", "bank/lines"]] as const)
    expect(await gives(olga, 403, method, path, {}), path).toMatch(/It is included in (Business|Professional)\./);
  // Parts that are off can't be turned on either.
  expect(await gives(olga, 422, "put", "organization/parts", { on: ["pettyCash", "taxAndSuppliers"] })).toContain("included in Business");
  for (const [method, path] of [["get", "suppliers"], ["put", "suppliers"], ["get", "accounts"], ["put", "accounts"], ["get", "subscriptions"], ["post", "subscriptions"], ["post", "bills/1/files"], ["post", "months/2020-01/close"]] as const)
    await gives(olga, 403, method, path, method === "get" ? undefined : {});

  await olga.goto("/#cash");
  await expect(olga.getByRole("region", { name: "View only" })).toContainText("Petty cash: included in Business");
  await expect(olga.getByText("Till").first()).toBeVisible();
  for (const name of ["New cash box", "Money in or out", "Count cash", "Give an advance"]) await expect(olga.getByRole("button", { name })).toHaveCount(0);
  await olga.goto("/#projects");
  await expect(olga.getByText("Shop Front")).toBeVisible();
  await expect(olga.getByRole("button", { name: "Edit Shop Front" })).toHaveCount(0);
  await olga.getByRole("button", { name: "Change plan" }).click();
  await expect(olga.getByRole("heading", { name: "Plan & payment: Free" })).toBeInViewport();
  await olga.getByRole("link", { name: "Features & approval" }).click();
  await expect(olga.getByRole("region", { name: "Organization features" }).getByText("Included in Professional.").first()).toBeVisible();
  await olga.context().close();
});

test("the free plan has room for three members, and nobody loses access", async ({ browser }) => {
  const olga = await as(browser, FIRM);
  for (const name of ["Ann", "Ben"]) await gives(olga, 200, "post", "auth/members", { name, password: PASSWORD });
  expect(await gives(olga, 422, "post", "auth/members", { name: "Cat", password: PASSWORD })).toContain("up to 3 members");
  const cat = await (await browser.newContext(NOBODY)).newPage();
  expect((await cat.request.post("/api/auth/register", { data: { organization: FIRM, name: "Cat", password: PASSWORD } })).ok()).toBe(true);
  const [request] = await json(olga, "auth/requests");
  await gives(olga, 422, "post", `auth/requests/${request.id}/approve`);
  expect(await json(olga, "auth/requests")).toHaveLength(1);

  // With the trial running there is room, and the fourth member stays when it ends.
  plan(FIRM, `PaidUntil = '${day()}'`);
  await gives(olga, 204, "post", `auth/requests/${request.id}/approve`);
  plan(FIRM, `PaidUntil = '${day(-1)}'`);
  const back = await as(browser, FIRM, "Cat");
  await gives(back, 200, "get", "dashboard");
  await gives(back, 403, "get", "plan");
  await gives(back, 403, "post", "plan/next", { planId: FREE });
  await Promise.all([olga, cat, back].map((p) => p.context().close()));
});

test("a bank slip is refused with a reason or approved, and only its own organization sees it", async ({ page, browser }) => {
  const olga = await as(browser, FIRM);
  const card = await settings(olga);
  await card.getByRole("button", { name: WAITING }).click();
  await olga.getByLabel("Pay by").selectOption("transfer");
  await expect(olga.getByText("Account 000111")).toBeVisible();
  await olga.getByLabel("Slip").setInputFiles({ name: "slip.png", mimeType: "image/png", buffer: PNG });
  await olga.getByRole("button", { name: "Send slip" }).click();
  await expect(card.getByText("Waiting for approval")).toBeVisible();
  // Sending it gives nothing yet, and a second one has to wait.
  expect((await json(olga, "plan")).planId).toBe(FREE);
  expect((await slip(olga, BUSINESS)).status()).toBe(422);
  const [sent] = (await json(olga, "plan")).payments;

  const other = await register(browser, OTHER);
  await gives(other, 404, "get", `plan/slips/${sent.id}`);
  await gives(other, 404, "delete", `plan/slips/${sent.id}`);
  await gives(olga, 200, "get", `plan/slips/${sent.id}`);
  expect((await json(other, "plan")).payments).toEqual([]);
  expect((await slip(other, BUSINESS, false, { name: "slip.png", mimeType: "image/png", buffer: Buffer.from("<script>") })).status()).toBe(422);

  await page.goto("/#app");
  await expect(page.getByRole("navigation", { name: "Main" }).first().getByLabel("1 slips to approve")).toBeVisible();
  await page.getByRole("button", { name: `Refuse the slip from ${FIRM}` }).click();
  await page.getByLabel("Reason").fill("The amount is different");
  await page.getByRole("dialog").getByRole("button", { name: "Refuse" }).click();
  await expect(page.getByText("Reason: The amount is different")).toBeVisible();
  await gives(page, 422, "post", `admin/payments/${sent.id}/approve`);
  expect((await json(olga, "plan")).planId).toBe(FREE);

  expect((await slip(olga, BUSINESS)).status()).toBe(204);
  await page.reload();
  page.on("dialog", (d) => d.accept());
  await page.getByRole("button", { name: `Approve the slip from ${FIRM}` }).click();
  await expect(page.getByRole("region", { name: "Payments for plans" }).getByText("Paid", { exact: true })).toBeVisible();
  const paid = await json(olga, "plan");
  expect([paid.planId, paid.isTrial, paid.payments[0].from, paid.payments[0].until]).toEqual([BUSINESS, false, day(), paid.until]);
  expect(between(day(), paid.until)).toBeGreaterThanOrEqual(27);
  // Business has petty cash again, and still no projects.
  await gives(olga, 200, "post", "cash/boxes", { name: "Second", holder: "Olga", fixedAmount: 10, approvalLimit: null, lowAt: null });
  expect(await gives(olga, 403, "post", "projects", { name: "X" })).toContain("included in Professional");

  // The receipt comes from whoever runs the app.
  await olga.reload();
  await olga.evaluate(() => { window.print = () => {}; });
  await olga.getByRole("button", { name: "Receipt" }).click();
  await expect(olga.locator(".print-sheet")).toContainText("Rs 3,000.00");
  await expect(olga.locator(".print-sheet")).toContainText(FIRM);
  await Promise.all([olga, other].map((p) => p.context().close()));
});

test("a forged, wrong or repeated card message changes nothing", async ({ browser }) => {
  const olga = await as(browser, FIRM);
  const before = await json(olga, "plan");
  const payer = { firstName: "Olga", lastName: "Perera", email: "olga@example.com", phone: "0771234567", address: "1 Fort", city: "Galle" };
  await gives(olga, 422, "post", "plan/card", { planId: PROFESSIONAL, isYearly: false, payer: { ...payer, city: " " } });
  const { fields } = JSON.parse(await gives(olga, 200, "post", "plan/card", { planId: PROFESSIONAL, isYearly: false, payer }));
  expect([fields.amount, fields.currency, fields.merchant_id]).toEqual(["6000.00", "LKR", "e2e-merchant"]);
  expect(fields.hash).toBe(md5(`e2e-merchant${fields.order_id}6000.00LKR${md5("e2e-secret")}`));
  expect(JSON.stringify(fields)).not.toContain("e2e-secret");

  const company = await (await browser.newContext(NOBODY)).newPage();
  const send = async (form: Record<string, string>) => (await company.request.post("/api/payments/payhere", { form })).status();
  const order = fields.order_id as string;
  expect(await send(message(order, "6000.00", "2", "guessed"))).toBe(400);
  expect(await send({ ...message(order, "6000.00"), md5sig: "" })).toBe(400);
  expect(await send(message(order, "1.00"))).toBe(400);
  expect(await send(message(order, "6000.00", "2", "e2e-secret", "USD"))).toBe(400);
  expect(await send(message("P2-UNKNOWN", "6000.00"))).toBe(400);
  // Signed as pending, then changed to paid on the way.
  expect(await send({ ...message(order, "6000.00", "0"), status_code: "2" })).toBe(400);
  expect(await send(message(order, "6000.00", "0"))).toBe(200);
  // Coming back from the company's page proves nothing.
  await olga.goto(`/?order_id=${order}#settings`);
  const same = await json(olga, "plan");
  expect([same.planId, same.until, same.payments.length]).toEqual([BUSINESS, before.until, before.payments.length]);

  // The real one, sent several times at once.
  expect(await Promise.all(Array.from({ length: 5 }, () => send(message(order, "6000.00"))))).toEqual([200, 200, 200, 200, 200]);
  const upgraded = await json(olga, "plan");
  expect(upgraded.planId).toBe(PROFESSIONAL);
  // About half of a month is left as credit, and it is counted once.
  expect(between(day(), upgraded.until)).toBeGreaterThan(38);
  expect(between(day(), upgraded.until)).toBeLessThan(50);
  expect(await send(message(order, "6000.00"))).toBe(200);
  expect(await send(message(order, "6000.00", "-2"))).toBe(200);
  expect((await json(olga, "plan")).until).toBe(upgraded.until);
  await Promise.all([olga, company].map((p) => p.context().close()));
});

test("moving down and stopping wait for the end, and a late payment has seven days", async ({ browser }) => {
  const olga = await as(browser, FIRM);
  olga.on("dialog", (d) => d.accept());
  const card = await settings(olga);
  await card.getByRole("button", { name: "Move to Business" }).click();
  await expect(card.getByText(/, then Business\./)).toBeVisible();
  expect((await slip(olga, BUSINESS)).status()).toBe(422);
  await gives(olga, 200, "post", "projects", { name: "Still Here", budget: null, isMonthly: false, isHidden: false });

  plan(FIRM, `PaidUntil = '${day(-7)}'`);
  let now = await json(olga, "plan");
  expect([now.planId, now.isLate, now.worksUntil]).toEqual([BUSINESS, true, day()]);
  await gives(olga, 403, "post", "projects", { name: "Too Late" });
  expect((await json(olga, "alerts")).find((a: { kind: string }) => a.kind === "plan").text).toContain(`Pay by ${day()}`);
  plan(FIRM, `PaidUntil = '${day(-8)}'`);
  now = await json(olga, "plan");
  expect([now.planId, now.isLate]).toEqual([FREE, false]);
  expect((await json(olga, "projects")).map((p: { name: string }) => p.name)).toContain("Still Here");
  await olga.context().close();
});

test("a card payment on the company's page brings the plan, and a declined one does not", async ({ browser }) => {
  const kim = await as(browser, OTHER);
  const pay = async (answer: string) => {
    const card = await settings(kim);
    await card.getByRole("button", { name: WAITING }).click();
    await kim.getByLabel("Time").selectOption("year");
    for (const [label, value] of [["First name", "Kim"], ["Last name", "Silva"], ["Email", "kim@example.com"], ["Phone", "0771234567"], ["Address", "2 Lake Road"], ["City", "Kandy"]]) await kim.getByRole("dialog").getByLabel(label, { exact: true }).fill(value);
    await kim.getByRole("button", { name: "Continue to card payment" }).click();
    await expect(kim.getByRole("heading", { name: "Pretend card payment" })).toBeVisible();
    await expect(kim.getByText("LKR 30000.00")).toBeVisible();
    await kim.getByRole("button", { name: answer }).click();
    return kim.getByRole("region", { name: "Plan and payment" });
  };
  await expect((await pay("Decline")).getByText("Did not go through")).toBeVisible();
  expect((await json(kim, "plan")).isTrial).toBe(true);
  const card = await pay("Pay");
  await expect(card.getByText("Plan & payment: Business")).toBeVisible();
  const paid = await json(kim, "plan");
  // The rest of the trial is kept on top of the year.
  expect(between(day(), paid.until)).toBeGreaterThanOrEqual(365 + 28);
  await kim.context().close();
});
