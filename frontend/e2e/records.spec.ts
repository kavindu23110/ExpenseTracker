import { expect, test, type Browser, type Page } from "@playwright/test";
import { openBill } from "./helpers";
import { startMailServer } from "./mail";

const NOBODY = { storageState: { cookies: [], origins: [] } };
const FIRM = "Silva Stores";
const PASSWORD = "records-password";
const LIMIT = 1000;

async function as(browser: Browser, name: string) {
  const page = await (await browser.newContext(NOBODY)).newPage();
  expect((await page.request.post("/api/auth/login", { data: { organization: FIRM, name, password: PASSWORD } })).status()).toBe(200);
  return page;
}

type Extra = { paidBy?: string; paidFrom?: string; category?: string };
const body = (shop: string, date: string, amount: number, extra: Extra = {}) => ({
  lang: "en", merchant: shop, date, amount, category: "Groceries", suggestedCategory: "Groceries",
  items: [{ name: "Thing", qty: 1, price: amount, amount }], charges: [], manual: true, ...extra,
});
async function save(page: Page, shop: string, date: string, amount: number, extra?: Extra) {
  const response = await page.request.post("/api/bills", { multipart: { bill: JSON.stringify(body(shop, date, amount, extra)) } });
  expect(response.status(), await response.text()).toBe(201);
  return (await response.json()).id as number;
}
const json = async (page: Page, path: string) => (await page.request.get(`/api/${path}`)).json();
const bill = (page: Page, id: number) => json(page, `bills/${id}`);
const total = async (page: Page) => (await json(page, "dashboard?period=all")).summary.total as number;
const actions = async (page: Page, id: number) => ((await json(page, `bills/${id}/history`)) as { action: string }[]).map((c) => c.action);

test("the owner sets up approvals", async ({ browser }) => {
  const visitor = await (await browser.newContext(NOBODY)).newPage();
  expect((await visitor.request.post("/api/organizations", { data: { organization: FIRM, name: "Olga", password: PASSWORD } })).status()).toBe(200);
  for (const name of ["Ann", "Ben", "Cara"]) expect((await visitor.request.post("/api/auth/members", { data: { name, password: PASSWORD } })).status()).toBe(200);

  // On a phone the sections come first, and each has a way back.
  await visitor.setViewportSize({ width: 390, height: 844 });
  await visitor.goto("/#settings");
  await expect(visitor.getByRole("region", { name: "Your profile" })).toBeHidden();
  await visitor.getByRole("link", { name: "Name & details" }).click();
  const details = visitor.getByRole("region", { name: "Contact and tax details" });
  await details.getByLabel("Tax number").fill("TIN 123");
  await details.getByRole("button", { name: "Save details" }).click();
  await expect(details.getByText("Details saved.")).toBeVisible();
  await visitor.getByRole("link", { name: "All settings" }).click();
  await visitor.getByRole("link", { name: "Features & approval" }).click();
  await visitor.setViewportSize({ width: 1280, height: 720 });
  const card = visitor.getByRole("region", { name: "Approval" });
  await card.getByLabel("Bills above this need approval (Rs)").fill(String(LIMIT));
  await card.getByRole("button", { name: "Save limit" }).click();
  await expect(card.getByText("Limit saved.")).toBeVisible();
  await visitor.goto("/#members");
  await visitor.getByLabel("Ann: Role").selectOption("approver");
  await expect.poll(async () => (await json(visitor, "auth/members")).find((m: { name: string }) => m.name === "Ann").role).toBe("approver");
  await visitor.getByLabel("Cara: Role").selectOption("accountant");
  await expect(visitor.getByLabel("Cara: Expenses")).toBeDisabled();
  expect(await json(visitor, "organization/settings")).toMatchObject({ approvalLimit: LIMIT, taxNumber: "TIN 123", on: [] });
  await visitor.context().close();
});

test("a bill above the limit counts once somebody else approves it", async ({ browser }) => {
  const [owner, ann, ben, cara] = await Promise.all(["Olga", "Ann", "Ben", "Cara"].map((n) => as(browser, n)));
  const small = await save(ben, "Corner Shop", "2026-12-01", LIMIT);
  const large = await save(ben, "Furniture House", "2026-12-02", 5000, { paidBy: "Ben" });
  expect((await bill(ben, small)).record).toMatchObject({ status: "counted", enteredBy: "Ben", canDecide: false });
  expect((await bill(ben, large)).record).toMatchObject({ status: "waiting", canDecide: false });

  // Not in any total while it waits, but in the list.
  expect(await total(owner)).toBe(LIMIT);
  expect((await json(owner, "dashboard?period=all")).allCount).toBe(2);
  expect((await json(owner, "statistics")).months.reduce((sum: number, m: { total: number }) => sum + m.total, 0)).toBe(LIMIT);
  expect(await (await owner.request.get("/api/bills/export")).text()).not.toContain("Furniture House");
  expect((await json(owner, "balances")).members.every((m: { paid: number }) => m.paid === 0)).toBe(true);
  expect((await json(owner, "planning")).budgets.reduce((sum: number, b: { spent: number }) => sum + b.spent, 0)).toBe(LIMIT);
  // Entering it again is still refused as a duplicate.
  expect((await ben.request.post("/api/bills", { multipart: { bill: JSON.stringify(body("Furniture House", "2026-12-02", 5000)) } })).status()).toBe(422);

  const approve = (page: Page, id: number, amount: number) => page.request.post(`/api/bills/${id}/approve`, { data: { amount } });
  for (const page of [ben, cara]) {
    expect((await approve(page, large, 5000)).status()).toBe(403);
    expect((await page.request.get("/api/bills/waiting")).status()).toBe(403);
  }
  // An approver decides on nobody's own bill, not even as the payer.
  const annsOwn = await save(ann, "Own Shop", "2026-12-03", 2000);
  expect((await approve(ann, annsOwn, 2000)).status()).toBe(422);
  const paidByAnn = await save(ben, "Paid Shop", "2026-12-03", 2100, { paidBy: "Ann" });
  expect((await approve(ann, paidByAnn, 2100)).status()).toBe(422);
  expect((await approve(owner, annsOwn, 2000)).status()).toBe(204);
  expect((await approve(owner, paidByAnn, 2100)).status()).toBe(204);
  // The amount has to be the one the approver saw.
  expect((await approve(ann, large, 50)).status()).toBe(422);

  await ann.goto("/");
  const waiting = ann.getByRole("region", { name: "Waiting for approval" });
  await expect(waiting.getByText("entered by Ben")).toBeVisible();
  await waiting.getByRole("button", { name: "Approve the bill from Furniture House" }).click();
  await expect(waiting).toBeHidden();
  expect(await total(owner)).toBe(LIMIT + 5000 + 2000 + 2100);
  expect((await approve(ann, large, 5000)).status()).toBe(422);
  expect((await bill(ben, large)).record).toMatchObject({ status: "counted", decidedBy: "Ann" });

  // The owner's own bills never wait.
  expect((await bill(owner, await save(owner, "Owner Shop", "2026-12-04", 9000))).record.status).toBe("counted");

  // The accountant sees everything and changes nothing.
  expect((await cara.request.get(`/api/bills/${large}`)).status()).toBe(200);
  expect((await cara.request.get("/api/bills/export")).status()).toBe(200);
  expect((await cara.request.post("/api/bills", { multipart: { bill: JSON.stringify(body("Cara Shop", "2026-12-04", 1)) } })).status()).toBe(403);
  expect((await cara.request.delete(`/api/bills/${large}`)).status()).toBe(403);
  await cara.goto("/");
  await expect(cara.getByRole("heading", { name: "Recent bills" })).toBeVisible();
  await expect(cara.getByRole("button", { name: "Add a bill" })).toHaveCount(0);
  for (const page of [owner, ann, ben, cara]) await page.context().close();
});

test("rejecting, changing and the history of a bill", async ({ browser }) => {
  const [owner, ann, ben] = await Promise.all(["Olga", "Ann", "Ben"].map((n) => as(browser, n)));
  const before = await total(owner);
  const id = await save(ben, "Lamp Shop", "2026-12-05", 3000);
  await ann.goto("/");
  await openBill(ann, "Lamp Shop");
  const details = ann.getByRole("region", { name: "Bill details" });
  await details.getByRole("button", { name: "Reject the bill from Lamp Shop" }).click();
  await details.getByLabel("Reason for rejecting").fill("No receipt");
  await details.getByRole("button", { name: "Reject bill" }).click();
  await expect(details.getByText("Rejected by Ann:")).toBeVisible();
  expect(await total(owner)).toBe(before);

  const edit = (page: Page, amount: number, extra: object = {}) => page.request.put(`/api/bills/${id}`, { data: { ...body("Lamp Shop", "2026-12-05", amount), ...extra } });
  // Lowering a rejected bill under the limit asks again instead of slipping through.
  expect((await edit(ben, 900)).status()).toBe(204);
  expect((await bill(ben, id)).record.status).toBe("waiting");
  expect((await ann.request.post(`/api/bills/${id}/approve`, { data: { amount: 900 } })).status()).toBe(204);
  expect(await total(owner)).toBe(before + 900);
  // Raising an approved bill above the limit makes it wait again.
  expect((await edit(ben, 4000, { paidFrom: "bankOrCard" })).status()).toBe(204);
  expect(await total(owner)).toBe(before);
  expect((await ben.request.put(`/api/bills/${id}/category`, { data: { category: "Transport" } })).status()).toBe(204);
  // Saving without a change adds nothing to the history.
  expect((await edit(ben, 4000, { paidFrom: "bankOrCard" })).status()).toBe(204);
  expect(await actions(ben, id)).toEqual(["Entered", "Rejected", "Sent for approval", "Approved", "Sent for approval", "Changed"]);
  await ann.reload();
  await openBill(ann, "Lamp Shop");
  await details.getByText("History").click();
  await expect(details.getByText("Total: Rs 900.00 → Rs 4,000.00")).toBeVisible();
  await expect(details.getByText("Paid from: not recorded → bank or card Rs 4,000.00")).toBeVisible();
  await expect(details.getByText("Category: Groceries → Transport")).toBeVisible();
  await expect(details.getByText("Entered by", { exact: true })).toBeVisible();
  for (const page of [owner, ann, ben]) await page.context().close();
});

test("deleted bills go to the bin, for the owner only", async ({ browser }) => {
  const [owner, ben] = await Promise.all(["Olga", "Ben"].map((n) => as(browser, n)));
  const before = await total(owner);
  const id = await save(ben, "Bin Shop", "2026-12-06", 700, { category: "Dining" });
  expect((await ben.request.delete(`/api/bills/${id}`)).status()).toBe(204);
  expect(await total(owner)).toBe(before);
  for (const path of [`bills/${id}`, `bills/${id}/history`]) expect((await ben.request.get(`/api/${path}`)).status()).toBe(404);
  expect((await ben.request.put(`/api/bills/${id}`, { data: body("Bin Shop", "2026-12-06", 1) })).status()).toBe(404);
  expect((await ben.request.get("/api/bin")).status()).toBe(403);
  expect((await ben.request.post(`/api/bin/${id}/restore`)).status()).toBe(403);

  await owner.goto("/");
  await owner.getByRole("button", { name: "Deleted bills" }).click();
  await owner.getByRole("button", { name: "Restore the bill from Bin Shop" }).click();
  await expect(owner.getByText("No deleted bills.")).toBeVisible();
  expect(await total(owner)).toBe(before + 700);
  expect(await actions(owner, id)).toEqual(["Entered", "Deleted", "Restored"]);

  // The same bill entered again stops the old one from coming back, and deleting for good needs the bin first.
  expect((await owner.request.delete(`/api/bin/${id}`)).status()).toBe(404);
  await ben.request.delete(`/api/bills/${id}`);
  const again = await save(ben, "Bin Shop", "2026-12-06", 700);
  expect((await owner.request.post(`/api/bin/${id}/restore`)).status()).toBe(422);
  expect((await owner.request.delete(`/api/bin/${id}`)).status()).toBe(204);
  expect(await json(owner, "bin")).toEqual([]);
  expect((await bill(owner, again)).amount).toBe(700);
  for (const page of [owner, ben]) await page.context().close();
});

test("people hear about approvals by email", async ({ browser }) => {
  const mail = await startMailServer();
  try {
    const [owner, ann, ben] = await Promise.all(["Olga", "Ann", "Ben"].map((n) => as(browser, n)));
    const site = new URL((await owner.goto("/"))!.url()).origin;
    expect((await owner.request.put("/api/settings/email", { data: { host: "localhost", port: mail.port, address: "firm@example.com", password: "p", site } })).status()).toBe(204);
    for (const [page, name] of [[ann, "Ann"], [ben, "Ben"]] as const)
      expect((await page.request.put("/api/auth/profile", { data: { name, whatsAppNumber: "", email: `${name.toLowerCase()}@example.com`, currentPassword: PASSWORD } })).status()).toBe(204);
    const id = await save(ben, "Mail Shop", "2026-12-07", 1500);
    await expect.poll(() => mail.messages.length).toBe(1);
    expect(mail.messages[0].text).toContain("Mail Shop");
    expect((await ann.request.post(`/api/bills/${id}/reject`, { data: { reason: "Too expensive" } })).status()).toBe(204);
    await expect.poll(() => mail.messages.length).toBe(2);
    expect(mail.messages[1].text).toContain("Too expensive");
    // Below the limit there is no news.
    await save(ben, "Quiet Shop", "2026-12-07", 10);
    await ann.waitForTimeout(500);
    expect(mail.messages.length).toBe(2);
    for (const page of [owner, ann, ben]) await page.context().close();
  } finally {
    mail.close();
  }
});

test("the household has none of this", async ({ page }) => {
  for (const path of ["organization/settings", "bills/waiting", "bin", "bills/1/history"]) expect((await page.request.get(`/api/${path}`)).status(), path).toBe(403);
  expect((await page.request.put("/api/organization/settings", { data: { approvalLimit: 1 } })).status()).toBe(403);
  expect((await page.request.put("/api/organization/parts", { data: { on: [] } })).status()).toBe(403);
  const id = await save(page, "Home Shop", "2026-12-08", 50_000, { paidFrom: "bankOrCard" });
  expect((await bill(page, id)).record).toBeNull();
  expect((await (await page.request.get("/api/bills/export")).text()).split("\r\n")[0]).toMatch(/Bill total$/);
  await page.goto("/");
  await openBill(page, "Home Shop");
  const details = page.getByRole("region", { name: "Bill details" });
  await expect(details.getByText("Entered by hand")).toBeVisible();
  await expect(details.getByText("Entered by", { exact: true })).toHaveCount(0);
  await expect(details.getByText("History")).toHaveCount(0);
  await expect(page.getByRole("button", { name: "Deleted bills" })).toHaveCount(0);
  page.once("dialog", (d) => { expect(d.message()).toContain("can't be undone"); d.accept(); });
  await details.getByRole("button", { name: "Delete" }).click();
  await expect(details).toBeHidden();
  await page.goto("/#settings/branding");
  await expect(page.getByRole("region", { name: "Organization branding" })).toBeVisible();
  for (const name of ["Features & approval", "Plan & payment", "Account codes"]) await expect(page.getByRole("link", { name })).toHaveCount(0);
});
