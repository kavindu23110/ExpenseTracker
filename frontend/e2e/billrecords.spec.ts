import { expect, test, type Browser, type Page } from "@playwright/test";
import { openBill } from "./helpers";

const NOBODY = { storageState: { cookies: [], origins: [] } };
const FIRM = "Fernando Traders";
const PASSWORD = "traders-password-1";
const PARTS = ["pettyCash", "supplierBills", "taxAndSuppliers", "projects", "notesAndFiles", "subscriptions", "accountCodes", "foreignCurrency"];

/** A day counted from today, in local time. */
function day(offset = 0) {
  const d = new Date();
  d.setDate(d.getDate() + offset);
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
}

async function as(browser: Browser, name: string, organization = FIRM) {
  const page = await (await browser.newContext(NOBODY)).newPage();
  expect((await page.request.post("/api/auth/login", { data: { organization, name, password: PASSWORD } })).status()).toBe(200);
  return page;
}
const leave = (...pages: Page[]) => Promise.all(pages.map((p) => p.context().close()));

type Extra = { paidFrom?: string; cashBoxId?: number; paidBy?: string; category?: string; note?: string; extra?: object; items?: object[] };
const body = (shop: string, date: string, amount: number, extra: Extra = {}) => ({
  lang: "en", merchant: shop, date, amount, category: "Groceries", suggestedCategory: "Groceries",
  items: [{ name: "Thing", qty: 1, price: amount, amount }], charges: [], manual: true, ...extra,
});
async function save(page: Page, shop: string, date: string, amount: number, extra?: Extra) {
  const response = await page.request.post("/api/bills", { multipart: { bill: JSON.stringify(body(shop, date, amount, extra)) } });
  expect(response.status(), await response.text()).toBe(201);
  return (await response.json()).id as number;
}
const json = async (page: Page, path: string) => {
  const response = await page.request.get(`/api/${path}`);
  expect(response.status(), path).toBe(200);
  return response.json();
};
const record = async (page: Page, id: number) => (await json(page, `bills/${id}`)).record;
const total = async (page: Page) => (await json(page, "dashboard?period=all")).summary.total as number;
type Method = "post" | "put" | "delete";
async function ok(page: Page, method: Method, path: string, data?: object) {
  const response = await page.request[method](`/api/${path}`, { data });
  expect(response.ok(), `${path}: ${response.status()} ${await response.text()}`).toBe(true);
  return response.status() === 204 ? null : response.json();
}
async function refused(page: Page, method: Method, path: string, data: object | undefined, words = "", status = 422) {
  const response = await page.request[method](`/api/${path}`, { data });
  expect(response.status(), path).toBe(status);
  if (words) expect((await response.json()).detail).toContain(words);
}
const pay = (amount: number, extra: object = {}) => ({ amount, date: day(), from: "bankOrCard", cashBoxId: null, ...extra });
const sub = (name: string, cost: number, extra: object = {}) => ({ name, supplier: name, category: "Utilities", cost, currency: null, rate: null, cycle: "monthly", renewsOn: day(20), noticeDays: null, responsible: null, users: null, note: null, chargedAutomatically: false, ...extra });
const report = (page: Page, kind: string, rest = "") => json(page, `reports/${kind}?${rest}`) as Promise<{ rows: (string | number | null)[][]; total: (string | number | null)[] | null }>;

const boxId = async (page: Page) => (await json(page, "cash/options")).boxes[0].id as number;
const projectId = async (page: Page) => (await json(page, "projects"))[0].id as number;

// The tests run in order, each on what the ones before it saved.

test("each part is refused until the owner turns it on", async ({ browser }) => {
  const olga = await (await browser.newContext(NOBODY)).newPage();
  await ok(olga, "post", "organizations", { organization: FIRM, name: "Olga", password: PASSWORD });
  for (const name of ["Dan", "Cara", "Vera"]) await ok(olga, "post", "auth/members", { name, password: PASSWORD });
  const members = await json(olga, "auth/members") as { id: number; name: string }[];
  const id = (name: string) => members.find((m) => m.name === name)!.id;
  await ok(olga, "put", `organization/members/${id("Cara")}/role`, { role: "accountant" });

  for (const path of ["unpaid", "suppliers", "accounts", "subscriptions"]) expect((await olga.request.get(`/api/${path}`)).status(), path).toBe(403);
  await refused(olga, "post", "projects", { name: "Early" }, "", 403);
  await refused(olga, "post", "subscriptions", sub("Early", 5), "", 403);
  expect(await json(olga, "reports")).toEqual(["member"]);
  expect((await olga.request.get("/api/reports/accounting")).status()).toBe(404);
  // What is sent for a part that is off is left out.
  const bill = await save(olga, "Before Shop", day(-3), 70, { extra: { dueOn: day(5), billNo: "A-1", tax: 5, currency: "USD", foreignAmount: 1, rate: 70, accountCode: "9" } });
  expect((await record(olga, bill)).extra).toMatchObject({ dueOn: null, billNo: "A-1", tax: null, currency: null, accountCode: null });
  await olga.goto("/");
  const menu = olga.getByRole("navigation", { name: "Main" }).first();
  await expect(menu.getByRole("button", { name: "Reports" })).toBeVisible();
  await expect(menu.getByRole("button", { name: "To pay" })).toHaveCount(0);

  await ok(olga, "put", "organization/parts", { on: PARTS });
  await olga.reload();
  for (const name of ["To pay", "Petty cash", "Subscriptions", "Projects", "Suppliers", "Reports"]) await expect(menu.getByRole("button", { name: new RegExp(`^${name}`) })).toBeVisible();
  await ok(olga, "post", "cash/boxes", { name: "Desk", holder: "Olga", fixedAmount: 5000, approvalLimit: 1000 });
  const box = (await json(olga, "cash")).boxes[0].id;
  await ok(olga, "post", `cash/boxes/${box}/money`, { kind: "opening", amount: 5000, date: day(-10) });
  await leave(olga);
});

test("a supplier bill is paid in parts", async ({ browser }) => {
  const [olga, dan] = await Promise.all([as(browser, "Olga"), as(browser, "Dan")]);
  const before = await total(dan);
  const box = await boxId(dan);
  await dan.goto("/");
  await dan.getByRole("button", { name: "Enter a bill by hand" }).click();
  await dan.locator("#m-shop").fill("Lanka Paper");
  await dan.locator("#m-date").fill(day(-40));
  await dan.locator("#m-paid-from").selectOption({ label: "Not paid yet" });
  await expect(dan.getByLabel("Due on")).toHaveValue(day(-10));
  await dan.getByLabel("Bill no. (optional)").fill("INV-77");
  await dan.getByLabel("Tax in the total (Rs)").fill("900");
  await dan.locator("#m-name-0").fill("Paper");
  await dan.locator("#m-price-0").fill("5900");
  await dan.getByRole("button", { name: "Save bill" }).click();
  const details = dan.getByRole("region", { name: "Bill details" });
  await expect(details.getByText(/Rs 5,900\.00 still to pay/)).toBeVisible();
  // It counts as spending on its own date, paid or not.
  expect(await total(dan)).toBe(before + 5900);
  const { id } = (await json(dan, "unpaid"))[0];
  expect((await json(dan, "unpaid"))[0]).toMatchObject({ supplier: "Lanka Paper", billNo: "INV-77", unpaid: 5900, age: "to30" });

  // The same number again is only a warning.
  await dan.getByRole("button", { name: "Enter a bill by hand" }).click();
  await dan.locator("#m-shop").fill("lanka paper");
  await dan.getByLabel("Bill no. (optional)").fill("inv-77");
  await expect(dan.getByText(/This number is already saved for Lanka Paper/)).toBeVisible();

  await refused(dan, "post", `bills/${id}/payments`, pay(5901));
  await refused(dan, "post", `bills/${id}/payments`, pay(10, { date: day(1) }), "future");
  await refused(dan, "post", `bills/${id}/payments`, pay(0));
  // The box's own limit also holds for a supplier.
  await refused(dan, "post", `bills/${id}/payments`, pay(1500, { from: "pettyCash", cashBoxId: box }), "above the box's limit");
  await dan.goto("/#topay");
  await expect(dan.getByRole("region", { name: "Totals" })).toContainText("Rs 5,900.00");
  await dan.getByRole("button", { name: /^Pay Lanka Paper/ }).click();
  await dan.getByRole("dialog").getByLabel("Amount (Rs)").fill("900");
  await dan.getByRole("dialog").getByLabel("Paid from").selectOption({ label: "Cash: Desk" });
  await dan.getByRole("button", { name: "Record payment" }).click();
  await expect(dan.getByText("of Rs 5,900.00")).toBeVisible();
  expect((await json(olga, "cash")).boxes[0].balance).toBe(4100);
  expect((await record(olga, id)).payments).toMatchObject([{ amount: 900, cashBox: "Desk", voucherNo: 1 }]);
  expect(await total(olga)).toBe(before + 5900);

  // A credit note lowers the debt, the spending and the tax with it.
  await refused(olga, "post", `bills/${id}/credits`, { amount: 5001, date: day() }, "still owed");
  await dan.goto("/");
  await openBill(dan, "Lanka Paper");
  await details.getByRole("button", { name: "Credit note" }).click();
  await dan.getByRole("dialog").getByLabel("Amount (Rs)").fill("590");
  await dan.getByRole("dialog").getByLabel("Credit note no. (optional)").fill("CN-1");
  await dan.getByRole("button", { name: "Record credit note" }).click();
  await expect(details.getByText(/Rs 4,410\.00 still to pay/)).toBeVisible();
  expect(await total(dan)).toBe(before + 5310);
  expect((await record(dan, id)).extra.tax).toBe(810);

  // Editing the bill keeps its payments, and it can't cost less than was paid.
  const now = await json(dan, `bills/${id}`);
  await refused(dan, "put", `bills/${id}`, body("Lanka Paper", day(-40), 800, { extra: now.record.extra }));
  await ok(dan, "post", `bills/${id}/payments`, pay(4410));
  await expect.poll(async () => (await json(dan, "unpaid")).length).toBe(0);
  await refused(dan, "post", `bills/${id}/payments`, pay(1));
  const bank = (await record(dan, id)).payments.find((p: { amount: number }) => p.amount === 4410);
  await dan.reload();
  await openBill(dan, "Lanka Paper");
  await expect(details.getByText("Paid in full")).toBeVisible();
  dan.once("dialog", (d) => d.accept());
  await details.getByRole("button", { name: "Remove the payment of Rs 4,410.00" }).click();
  await expect(details.getByText(/Rs 4,410\.00 still to pay/)).toBeVisible();
  await refused(dan, "delete", `bills/${id}/payments/${bank.id}`, undefined);
  expect(((await json(olga, `bills/${id}/history`)) as { action: string }[]).map((c) => c.action)).toEqual(expect.arrayContaining(["Payment changed", "Credit note"]));

  // Money back can't be more than was paid.
  await refused(olga, "post", `bills/${id}/refunds`, { amount: 901, date: day(), to: "pettyCash", cashBoxId: box }, "more than what was paid");
  const alerts = JSON.stringify(await json(olga, "alerts"));
  expect(alerts).toContain("Lanka Paper: Rs 4,410 was due on");
  // The voucher is for the cash that was paid, not for the whole bill.
  await dan.evaluate(() => { window.print = () => { document.title = `Printed ${document.querySelector(".print-sheet")?.textContent}`; }; });
  await details.getByRole("button", { name: "Print voucher 1" }).click();
  await expect(dan).toHaveTitle(/Voucher no\.1.*Lanka Paper.*Rs 900\.00 of a bill of Rs 5,310\.00/);
  await leave(olga, dan);
});

test("bills to pay are grouped by age, and a waiting one can't be paid", async ({ browser }) => {
  const [olga, dan] = await Promise.all([as(browser, "Olga"), as(browser, "Dan")]);
  for (const [i, due] of [0, -30, -31, -60, -61].entries()) await save(dan, "Age Shop", day(-90 - i), 100 + i, { extra: { dueOn: day(due) } });
  const ages = ((await json(dan, "unpaid")) as { supplier: string; age: string }[]).filter((b) => b.supplier === "Age Shop").map((b) => b.age);
  expect(ages).toEqual(["older", "to60", "to60", "to30", "notDue"]);
  expect((await report(dan, "unpaid")).rows.find((r) => r[0] === "Age Shop")).toEqual(["Age Shop", 100, 101, 205, 104, 510]);
  expect(JSON.stringify(await json(dan, "alerts"))).toContain("5 bills are overdue: Rs 4,820.");
  await refused(dan, "put", `bills/${(await json(dan, "unpaid"))[0].id}`, body("Age Shop", day(-94), 104, { extra: { dueOn: day(-95) } }));

  await ok(olga, "put", "organization/settings", { ...(await json(olga, "organization/settings")), approvalLimit: 10_000 });
  const waiting = await save(dan, "Big Supplier", day(-1), 12_000, { extra: { dueOn: day(10) } });
  expect((await record(dan, waiting)).status).toBe("waiting");
  expect(JSON.stringify(await json(dan, "unpaid"))).not.toContain("Big Supplier");
  await refused(dan, "post", `bills/${waiting}/payments`, pay(5));
  await refused(dan, "post", `bills/${waiting}/credits`, { amount: 5, date: day() });
  await ok(olga, "post", `bills/${waiting}/approve`, { amount: 12_000 });
  await ok(dan, "post", `bills/${waiting}/payments`, pay(12_000));
  await leave(olga, dan);
});

test("projects have budgets", async ({ browser }) => {
  const [olga, dan] = await Promise.all([as(browser, "Olga"), as(browser, "Dan")]);
  await olga.goto("/#projects");
  await olga.getByRole("button", { name: "New project" }).click();
  await olga.getByRole("dialog").getByLabel("Name").fill("shop repair");
  await olga.getByRole("dialog").getByLabel("Budget (Rs, optional)").fill("1000");
  await olga.getByRole("button", { name: "Add project" }).click();
  await expect(olga.getByRole("region", { name: "Projects" }).getByText("Shop Repair")).toBeVisible();
  const project = await projectId(olga);
  await refused(olga, "post", "projects", { name: "SHOP REPAIR" }, "already has that name");
  await refused(dan, "post", "projects", { name: "Mine" }, "", 403);
  await refused(dan, "delete", `projects/${project}`, undefined, "", 403);

  await dan.goto("/");
  await dan.getByRole("button", { name: "Enter a bill by hand" }).click();
  await dan.locator("#m-shop").fill("Paint Centre");
  await dan.locator("#m-date").fill(day(-2));
  await dan.locator("#m-project").selectOption({ label: "Shop Repair" });
  await dan.getByLabel("Note (optional)").fill("Two coats for the front wall");
  await dan.locator("#m-name-0").fill("Paint");
  await dan.locator("#m-price-0").fill("950");
  await dan.getByRole("button", { name: "Save bill" }).click();
  const details = dan.getByRole("region", { name: "Bill details" });
  await expect(details.getByText("Shop Repair")).toBeVisible();
  await expect(details.getByText("Two coats for the front wall")).toBeVisible();
  expect(JSON.stringify(await json(olga, "alerts"))).toContain("Shop Repair has used 95% of its budget.");
  const other = await save(dan, "Paint Centre", day(-1), 60, { extra: { projectId: project } });
  expect(JSON.stringify(await json(olga, "alerts"))).toContain("Shop Repair is over budget");
  expect((await json(dan, "projects"))[0]).toMatchObject({ spent: 1010, total: 1010 });
  await refused(olga, "delete", `projects/${project}`, undefined, "only be hidden");

  // A hidden project stays on its bills but can't be picked for others.
  await ok(olga, "put", `projects/${project}`, { name: "Shop Repair", budget: 1000, isMonthly: false, isHidden: true });
  await ok(dan, "put", `bills/${other}`, body("Paint Centre", day(-1), 61, { extra: { projectId: project } }));
  const refusedBill = await dan.request.post("/api/bills", { multipart: { bill: JSON.stringify(body("Paint Centre", day(-5), 5, { extra: { projectId: project } })) } });
  expect((await refusedBill.json()).detail).toContain("Choose a project from the list");
  await ok(olga, "put", `projects/${project}`, { name: "Shop Repair", budget: 1000, isMonthly: false, isHidden: false });
  await leave(olga, dan);
});

test("supplier details follow a merge", async ({ browser }) => {
  const dan = await as(browser, "Dan");
  await save(dan, "Paint Center Ltd", day(-6), 40);
  await dan.goto("/#suppliers");
  await dan.getByRole("button", { name: "Details of Paint Center Ltd" }).click();
  await dan.getByRole("dialog").getByLabel("Tax number").fill("V-123");
  await dan.getByRole("dialog").getByLabel("Phone").fill("011 555 000");
  await dan.getByRole("button", { name: "Save details" }).click();
  await expect(dan.getByText("Tax no. V-123, 011 555 000")).toBeVisible();
  await refused(dan, "put", "suppliers", { shop: "Nobody Knows", phone: "1" }, "no bills yet");
  await ok(dan, "post", "shops/merge", { names: ["Paint Center Ltd", "Paint Centre"], into: "Paint Centre" });
  const all = await json(dan, "suppliers") as { shop: string; taxNumber: string }[];
  expect(all.find((s) => s.shop === "Paint Centre")).toMatchObject({ taxNumber: "V-123", phone: "011 555 000", bills: 3 });
  expect(all.some((s) => s.shop === "Paint Center Ltd")).toBe(false);
  await leave(dan);
});

test("a bill in another currency is kept in rupees", async ({ browser }) => {
  const dan = await as(browser, "Dan");
  await dan.goto("/");
  await dan.getByRole("button", { name: "Enter a bill by hand" }).click();
  await dan.locator("#m-shop").fill("Cloud Host");
  await dan.locator("#m-date").fill(day(-2));
  await dan.locator("#m-name-0").fill("Hosting");
  await dan.getByLabel("Other currency (optional)").fill("usd");
  await dan.getByLabel("Amount in USD").fill("20");
  await dan.getByLabel("Rupees for 1 USD").fill("301.5");
  await dan.getByRole("button", { name: "Use Rs 6,030.00 as the total" }).click();
  await expect(dan.locator("#m-price-0")).toHaveValue("6030");
  await dan.getByRole("button", { name: "Save bill" }).click();
  await expect(dan.getByRole("region", { name: "Bill details" }).getByText("USD 20.00 at 301.5")).toBeVisible();
  const bad = await dan.request.post("/api/bills", { multipart: { bill: JSON.stringify(body("Cloud Host", day(-8), 5, { extra: { currency: "USD" } })) } });
  expect(bad.status()).toBe(422);
  await leave(dan);
});

test("extra files are kept with a bill", async ({ browser }) => {
  const [olga, dan, cara] = await Promise.all([as(browser, "Olga"), as(browser, "Dan"), as(browser, "Cara")]);
  const id = await save(dan, "File Shop", day(-2), 80);
  const pdf = { name: "warranty.pdf", mimeType: "application/pdf", buffer: Buffer.from("%PDF-1.4 test") };
  await dan.goto("/");
  await openBill(dan, "File Shop");
  const details = dan.getByRole("region", { name: "Bill details" });
  await details.locator("label", { hasText: "Add a file" }).locator("input").setInputFiles(pdf);
  await expect(details.getByRole("link", { name: "warranty.pdf" })).toBeVisible();
  const send = (page: Page, file = pdf) => page.request.post(`/api/bills/${id}/files`, { multipart: { file } });
  expect((await send(dan, { name: "fake.pdf", mimeType: "application/pdf", buffer: Buffer.from("<script>alert(1)</script>") })).status()).toBe(422);
  expect((await send(cara)).status()).toBe(403);
  for (let i = 0; i < 4; i++) expect((await send(dan)).status()).toBe(204);
  expect((await send(dan)).status()).toBe(422);
  await dan.reload();
  await openBill(dan, "File Shop");
  await expect(details.getByText("Add a file")).toHaveCount(0);
  const file = (await record(dan, id)).files[0].id as number;
  const opened = await cara.request.get(`/api/files/${file}`);
  expect(opened.headers()).toMatchObject({ "content-type": "application/pdf", "x-content-type-options": "nosniff" });

  // Another organization can't reach it, or anything else here.
  const eve = await (await browser.newContext(NOBODY)).newPage();
  await ok(eve, "post", "organizations", { organization: "Other Traders", name: "Eve", password: PASSWORD });
  await ok(eve, "put", "organization/parts", { on: PARTS });
  expect((await eve.request.get(`/api/files/${file}`)).status()).toBe(404);
  await refused(eve, "post", `bills/${id}/payments`, pay(1), "", 404);
  await refused(eve, "put", `projects/${await projectId(olga)}`, { name: "Taken" }, "", 404);
  expect(await json(eve, "unpaid")).toEqual([]);
  expect(await json(eve, "projects")).toEqual([]);

  // A file goes with its bill.
  await ok(dan, "delete", `files/${file}`);
  const next = (await record(dan, id)).files[0].id as number;
  await ok(dan, "delete", `bills/${id}`);
  expect((await dan.request.get(`/api/files/${next}`)).status()).toBe(404);
  await leave(olga, dan, cara, eve);
});

test("a subscription adds one bill at each renewal", async ({ browser }) => {
  const [olga, dan] = await Promise.all([as(browser, "Olga"), as(browser, "Dan")]);
  await dan.goto("/#subscriptions");
  await dan.getByRole("button", { name: "New subscription" }).click();
  const dialog = dan.getByRole("dialog");
  await dialog.getByLabel("Service").fill("office internet");
  await dialog.getByLabel("Provider").fill("Island Telecom");
  await dialog.getByLabel("Cost of one renewal (Rs)").fill("4500");
  await dialog.getByLabel("Next renewal").fill(day());
  await dialog.getByLabel("Cancel how many days before?").fill("5");
  await dialog.getByLabel("Looked after by").selectOption("Olga");
  await dan.getByRole("button", { name: "Add subscription" }).click();
  const card = dan.getByRole("region", { name: "Subscriptions", exact: true });
  await expect(card.getByText("Office Internet")).toBeVisible();
  await expect(card.getByText("Rs 54,000.00 a year")).toBeVisible();
  const mine = async () => (await json(dan, "subscriptions")).subscriptions.find((s: { name: string }) => s.name === "Office Internet");
  const first = await mine();
  expect(first.bills).toHaveLength(1);
  expect(first.renewsOn > day(26)).toBe(true);
  expect((await json(dan, "unpaid")).find((b: { supplier: string }) => b.supplier === "Island Telecom")).toMatchObject({ unpaid: 4500 });
  // Saving it again adds nothing.
  const { id } = first;
  await ok(dan, "put", `subscriptions/${id}`, { ...first, cost: 5000 });
  expect((await mine()).bills).toHaveLength(1);
  await refused(dan, "put", `subscriptions/${id}`, { ...first, renewsOn: day(-1) }, "in the past");
  await refused(dan, "delete", `subscriptions/${id}`, undefined, "only be cancelled");

  // One charged by itself adds a paid bill, here in dollars.
  const auto = (await ok(dan, "post", "subscriptions", sub("Design App", 10, { currency: "USD", rate: 300, renewsOn: day(), cycle: "yearly", chargedAutomatically: true }))).id;
  const all = (await json(dan, "subscriptions")).subscriptions as { id: number; monthlyCost: number; bills: { id: number }[] }[];
  const design = all.find((s) => s.id === auto)!;
  expect(design).toMatchObject({ monthlyCost: 250, yearlyCost: 3000 });
  expect(await record(dan, design.bills[0].id)).toMatchObject({ paidFrom: "bankOrCard", unpaid: 0, subscriptionId: auto, extra: { currency: "USD", foreignAmount: 10, rate: 300 } });

  dan.once("dialog", (d) => d.accept());
  await dan.getByRole("button", { name: "Mark Office Internet as cancelled" }).click();
  await expect(card.getByText("Cancelled", { exact: true })).toBeVisible();
  await dan.getByRole("button", { name: "Start Office Internet again" }).click();
  await expect(card.getByText("Cancelled", { exact: true })).toHaveCount(0);

  // The person looking after it is told in time.
  const soon = (await ok(olga, "post", "subscriptions", sub("Alarm Service", 700, { renewsOn: day(12), noticeDays: 11, responsible: "Olga" }))).id;
  expect(JSON.stringify(await json(olga, "alerts"))).toContain("The last day to cancel Alarm Service is");
  await ok(olga, "delete", `subscriptions/${soon}`);
  await leave(olga, dan);
});

test("a monthly bill can be added unpaid", async ({ browser }) => {
  const dan = await as(browser, "Dan");
  await ok(dan, "post", "recurring", { name: "Shop Rent", amount: 9000, dayOfMonth: 1, category: "Utilities", addsUnpaid: true });
  const mine = async () => (await json(dan, "planning")).bills.find((b: { name: string }) => b.name === "Shop Rent");
  expect((await mine()).addsUnpaid).toBe(true);
  await dan.goto("/#planning");
  await dan.getByRole("button", { name: "Add bill to pay" }).first().click();
  await expect.poll(async () => (await json(dan, "unpaid")).filter((b: { supplier: string }) => b.supplier === "Shop Rent").length).toBe(1);
  await leave(dan);
});

test("filters, columns, reports and the accounting file", async ({ browser }) => {
  const [olga, dan] = await Promise.all([as(browser, "Olga"), as(browser, "Dan")]);
  const project = await projectId(dan);
  const found = async (query: string) => ((await json(dan, `dashboard?period=all&${query}`)).bills as { merchant: string }[]).map((b) => b.merchant);
  expect(new Set(await found(`project=${project}`))).toEqual(new Set(["Paint Centre"]));
  expect(await found("status=overdue")).toContain("Lanka Paper");
  expect(await found("status=overdue")).not.toContain("Paint Centre");
  expect(await found("paidFrom=none")).toContain("Before Shop");
  expect(new Set(await found("enteredBy=Olga"))).toEqual(new Set(["Before Shop"]));
  expect(await found("q=two%20coats")).toEqual(["Paint Centre"]);
  await dan.goto("/");
  await dan.getByRole("button", { name: /More filters/ }).click();
  await dan.getByLabel("Status").selectOption({ label: "Overdue" });
  await expect(dan.getByRole("button", { name: "Expand bill from Age Shop" }).first()).toBeVisible();
  await expect(dan.getByRole("button", { name: "Expand bill from Paint Centre" })).toHaveCount(0);

  const csv = (await (await dan.request.get("/api/bills/export")).text()).split("\r\n");
  expect(csv[0]).toMatch(/Note,Bill no\.,Tax,Project,Account code,Currency,Original amount,Rate,Due,Unpaid$/);
  expect(csv.find((l) => l.includes("Lanka Paper"))).toContain("INV-77,810.00,");

  // Codes are typed in Settings.
  await olga.goto("/#settings/codes");
  const codes = olga.getByRole("region", { name: "Account codes" });
  await codes.getByLabel("Groceries").fill("5000");
  await codes.getByLabel("Bank or card", { exact: true }).fill("1000");
  await codes.getByRole("button", { name: "Save codes" }).click();
  await expect(codes.getByText("Codes saved.")).toBeVisible();
  await refused(dan, "put", "accounts", { accounts: [] }, "", 403);

  const spent = await total(dan);
  for (const kind of ["member", "project", "tax", "account"]) expect((await report(dan, kind)).total!.at(kind === "tax" ? 4 : -1), kind).toBe(spent);
  expect((await report(dan, "tax")).total![3]).toBe(810);
  expect((await report(dan, "supplier", "shop=Lanka%20Paper")).total!.at(-1)).toBe(4410);
  const journal = await report(dan, "accounting");
  const entries = new Map<unknown, number>();
  for (const row of journal.rows) entries.set(row[1], Math.round(((entries.get(row[1]) ?? 0) + Number(row[5]) - Number(row[6])) * 100) / 100);
  expect(entries.size).toBeGreaterThan(15);
  expect([...entries.values()].every((sum) => sum === 0)).toBe(true);
  expect(journal.rows.some((r) => r[3] === "5000" && r[4] === "Groceries")).toBe(true);
  // The books and the pages agree on what is owed.
  const owed = journal.rows.filter((r) => r[4] === "Owed to suppliers").reduce((sum, r) => sum + Number(r[6]) - Number(r[5]), 0);
  expect(owed).toBeCloseTo(((await json(dan, "unpaid")) as { unpaid: number }[]).reduce((sum, b) => sum + b.unpaid, 0), 2);

  await dan.goto("/#reports");
  await dan.getByLabel("Report", { exact: true }).selectOption({ label: "Supplier statement" });
  await dan.getByLabel("Supplier", { exact: true }).selectOption("Lanka Paper");
  await expect(dan.getByRole("heading", { name: "Statement: Lanka Paper" })).toBeVisible();
  const file = await dan.request.get((await dan.getByRole("link", { name: "Download CSV" }).getAttribute("href"))!);
  expect((await file.text()).split("\r\n")[0]).toContain("Date,What,Bill no.,Billed,Paid,Owed");
  await leave(olga, dan);
});

test("members who can only view change nothing", async ({ browser }) => {
  const [olga, cara, vera] = await Promise.all([as(browser, "Olga"), as(browser, "Cara"), as(browser, "Vera")]);
  const members = await json(olga, "auth/members") as { id: number; name: string; access: object }[];
  const { id, access } = members.find((m) => m.name === "Vera")!;
  await ok(olga, "put", `auth/members/${id}/access`, { ...access, expenses: 1 });
  const bill = (await json(olga, "unpaid"))[0].id;
  for (const page of [cara, vera]) {
    await json(page, "unpaid");
    await json(page, "reports/member");
    for (const [path, data] of [[`bills/${bill}/payments`, pay(1)], [`bills/${bill}/credits`, { amount: 1, date: day() }], ["subscriptions", sub("No", 1)], ["projects", { name: "No" }]] as const) await refused(page, "post", path, data, "", 403);
    await refused(page, "put", "suppliers", { shop: "Paint Centre" }, "", 403);
    await refused(page, "put", "accounts", { accounts: [] }, "", 403);
  }
  await cara.goto("/#topay");
  await expect(cara.getByRole("region", { name: "Bills to pay" })).toBeVisible();
  await expect(cara.getByRole("button", { name: /^Pay / })).toHaveCount(0);

  // Turned off, a part is refused and hidden, and its records stay.
  const before = await record(olga, bill);
  await ok(olga, "put", "organization/parts", { on: [] });
  for (const path of ["unpaid", "suppliers", "accounts", "subscriptions"]) expect((await olga.request.get(`/api/${path}`)).status(), path).toBe(403);
  await refused(olga, "post", `bills/${bill}/payments`, pay(1), "", 403);
  expect((await record(olga, bill)).extra).toEqual(before.extra);
  await ok(olga, "put", "organization/parts", { on: PARTS });
  expect(await record(olga, bill)).toEqual(before);
  await leave(olga, cara, vera);
});

test("the household has none of it", async ({ page }) => {
  for (const path of ["unpaid", "projects", "suppliers", "accounts", "subscriptions", "reports", "reports/member", "reports/member/export", "files/1", "bills/same-invoice?shop=a&billNo=1"]) expect((await page.request.get(`/api/${path}`)).status(), path).toBe(403);
  for (const path of ["bills/1/payments", "bills/1/credits", "bills/1/files", "projects", "subscriptions", "subscriptions/1/cancel", "subscriptions/1/resume", "subscriptions/1/files"]) await refused(page, "post", path, {}, "", 403);
  for (const path of ["projects/1", "suppliers", "accounts", "subscriptions/1"]) await refused(page, "put", path, {}, "", 403);
  for (const path of ["bills/1/payments/1", "projects/1", "files/1", "subscriptions/1", "subscriptions/files/1"]) await refused(page, "delete", path, undefined, "", 403);
  const id = await save(page, "Plain Shop", day(-1), 90, { extra: { dueOn: day(5), billNo: "X", tax: 5 } });
  expect((await json(page, `bills/${id}`)).record).toBeNull();
  await page.goto("/");
  await expect(page.getByRole("navigation", { name: "Main" }).first().getByRole("button", { name: "Budgets & bills" })).toBeVisible();
  for (const name of ["To pay", "Subscriptions", "Projects", "Suppliers", "Reports"]) await expect(page.getByRole("navigation", { name: "Main" }).first().getByRole("button", { name })).toHaveCount(0);
  await page.getByRole("button", { name: "Enter a bill by hand" }).click();
  await expect(page.locator("#m-shop")).toBeVisible();
  await expect(page.locator("#m-bill-no")).toHaveCount(0);
});
