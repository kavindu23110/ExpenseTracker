import { expect, test, type Browser, type Page } from "@playwright/test";
import { openBill } from "./helpers";

const NOBODY = { storageState: { cookies: [], origins: [] } };
const FIRM = "Perera Hardware";
const PASSWORD = "cash-password-1";

async function as(browser: Browser, name: string) {
  const page = await (await browser.newContext(NOBODY)).newPage();
  expect((await page.request.post("/api/auth/login", { data: { organization: FIRM, name, password: PASSWORD } })).status()).toBe(200);
  return page;
}
const team = (browser: Browser, ...names: string[]) => Promise.all(names.map((n) => as(browser, n)));
const leave = (...pages: Page[]) => Promise.all(pages.map((p) => p.context().close()));

type Extra = { paidBy?: string; paidFrom?: string | null; cashBoxId?: number; advanceId?: number; recipient?: string; note?: string };
const body = (shop: string, day: number, amount: number, extra: Extra = {}) => ({
  lang: "en", merchant: shop, date: `2026-12-${String(day).padStart(2, "0")}`, amount, category: "Groceries", suggestedCategory: "Groceries",
  items: [{ name: "Thing", qty: 1, price: amount, amount }], charges: [], manual: true, ...extra,
});
const trySave = (page: Page, shop: string, day: number, amount: number, extra?: Extra) => page.request.post("/api/bills", { multipart: { bill: JSON.stringify(body(shop, day, amount, extra)) } });
async function save(page: Page, shop: string, day: number, amount: number, extra?: Extra) {
  const response = await trySave(page, shop, day, amount, extra);
  expect(response.status(), await response.text()).toBe(201);
  return (await response.json()).id as number;
}
const edit = (page: Page, id: number, shop: string, day: number, amount: number, extra?: Extra) => page.request.put(`/api/bills/${id}`, { data: body(shop, day, amount, extra) });
const json = async (page: Page, path: string) => (await page.request.get(`/api/${path}`)).json();
const record = async (page: Page, id: number) => (await json(page, `bills/${id}`)).record;
const post = (page: Page, path: string, data: object = {}) => page.request.post(`/api/${path}`, { data });
async function ok(page: Page, path: string, data?: object) {
  const response = await post(page, path, data);
  expect(response.status(), `${path}: ${await response.text()}`).toBe(204);
}
async function refused(page: Page, path: string, data: object, words: string, status = 422) {
  const response = await post(page, path, data);
  expect(response.status(), path).toBe(status);
  if (words) expect((await response.json()).detail).toContain(words);
}
const boxOf = async (page: Page, id: number) => (await json(page, "cash")).boxes.find((b: { id: number }) => b.id === id);
const balance = async (page: Page, id: number) => (await boxOf(page, id)).balance as number;
const total = async (page: Page) => (await json(page, "dashboard?period=all")).summary.total as number;
const cash = (id: number, extra: Extra = {}): Extra => ({ paidFrom: "pettyCash", cashBoxId: id, ...extra });

// Each test goes on from the one before.
test.describe.configure({ mode: "serial" });

let desk = 0;
let store = 0;

test("the owner turns petty cash on and opens a box", async ({ browser }) => {
  const olga = await (await browser.newContext(NOBODY)).newPage();
  expect((await post(olga, "organizations", { organization: FIRM, name: "Olga", password: PASSWORD })).status()).toBe(200);
  for (const name of ["Ann", "Ben", "Cara", "Dan"]) expect((await post(olga, "auth/members", { name, password: PASSWORD })).status()).toBe(200);
  // Refused until it is turned on.
  expect((await olga.request.get("/api/cash")).status()).toBe(403);
  expect((await post(olga, "cash/boxes", { name: "Early", holder: "Ben", fixedAmount: 1 })).status()).toBe(403);
  await olga.goto("/");
  await expect(olga.getByRole("navigation", { name: "Main" }).first().getByRole("button", { name: "Petty cash" })).toHaveCount(0);

  await olga.goto("/#settings/features");
  await olga.getByRole("switch", { name: "Petty cash" }).click();
  await olga.getByRole("navigation", { name: "Main" }).first().getByRole("button", { name: "Petty cash" }).click();
  await expect(olga.getByText("No cash boxes yet.")).toBeVisible();
  await olga.getByRole("button", { name: "New cash box" }).click();
  const dialog = olga.getByRole("dialog");
  await dialog.getByLabel("Name").fill("front desk");
  await dialog.getByLabel("Holder").selectOption("Ben");
  await dialog.getByLabel("Fixed amount (Rs)").fill("10000");
  await dialog.getByLabel("Needs approval above (Rs)").fill("2000");
  await dialog.getByLabel("Warn when it falls to (Rs)").fill("1000");
  await dialog.getByRole("button", { name: "Add box" }).click();
  await expect(olga.getByRole("region", { name: "Front Desk" })).toBeVisible();

  const members = await json(olga, "auth/members") as { id: number; name: string }[];
  const id = (name: string) => members.find((m) => m.name === name)!.id;
  expect((await olga.request.put(`/api/organization/members/${id("Ann")}/role`, { data: { role: "approver" } })).status()).toBe(204);
  expect((await olga.request.put(`/api/organization/members/${id("Cara")}/role`, { data: { role: "accountant" } })).status()).toBe(204);
  desk = (await json(olga, "cash")).boxes[0].id;
  await refused(olga, "cash/boxes", { name: "FRONT DESK", holder: "Ben", fixedAmount: 5 }, "already has that name");
  await refused(olga, "cash/boxes", { name: "Other", holder: "Cara", fixedAmount: 5 }, "can't change expenses");
  await leave(olga);
});

test("the balance follows spending, approvals and rejections", async ({ browser }) => {
  const [olga, ann, ben, dan] = await team(browser, "Olga", "Ann", "Ben", "Dan");
  // An empty box pays for nothing.
  expect((await trySave(ben, "Too Early", 1, 10, cash(desk))).status()).toBe(422);
  await ben.goto("/#cash");
  const card = ben.getByRole("region", { name: "Front Desk" });
  await card.getByRole("button", { name: "Money in or out" }).click();
  await ben.getByRole("button", { name: "Top up to the fixed amount" }).click();
  await ben.getByLabel("Date").fill("2026-12-01");
  await ben.getByRole("button", { name: "Save", exact: true }).click();
  await expect(card.getByText("Rs 10,000.00", { exact: true })).toBeVisible();
  await refused(ben, `cash/boxes/${desk}/money`, { kind: "opening", amount: 5, date: "2026-12-01" }, "already has its opening cash");

  // Any member who edits expenses can spend from the box, but not see it.
  await dan.goto("/");
  await dan.getByRole("button", { name: "Enter a bill by hand" }).click();
  await dan.locator("#m-shop").fill("Stamp Shop");
  await dan.locator("#m-date").fill("2026-12-02");
  await dan.locator("#m-paid-from").selectOption({ label: "Cash: Front Desk" });
  await dan.getByLabel("Paid to (optional)").fill("post office");
  await dan.getByLabel("Purpose (optional)").fill("Stamps for invoices");
  await dan.locator("#m-name-0").fill("Stamps");
  await dan.locator("#m-price-0").fill("500");
  await dan.getByRole("button", { name: "Save bill" }).click();
  const details = dan.getByRole("region", { name: "Bill details" });
  await expect(details.getByText("Voucher no.")).toBeVisible();
  await expect(details.getByText("Post Office")).toBeVisible();
  expect(await json(dan, "cash")).toMatchObject({ boxes: [], owed: [], paysFromBank: false });
  expect((await dan.request.get(`/api/cash/boxes/${desk}/report`)).status()).toBe(404);
  expect(await balance(ben, desk)).toBe(9500);

  // Above the box's limit it waits, and counts nowhere.
  const large = await save(dan, "Chair Shop", 3, 3000, cash(desk));
  expect(await record(dan, large)).toMatchObject({ status: "waiting", voucherNo: 2, cashBox: "Front Desk" });
  expect(await boxOf(ben, desk)).toMatchObject({ balance: 9500, waiting: 3000 });
  await refused(ben, `bills/${large}/approve`, { amount: 3000 }, "", 403);
  await ok(ann, `bills/${large}/approve`, { amount: 3000 });
  expect(await balance(ben, desk)).toBe(6500);
  // Raising an approved one above the limit makes it wait again and puts the cash back until then.
  expect((await edit(dan, large, "Chair Shop", 3, 3500, cash(desk))).status()).toBe(204);
  expect(await balance(ben, desk)).toBe(9500);
  await ok(ann, `bills/${large}/approve`, { amount: 3500 });
  const no = await save(dan, "Toy Shop", 4, 2500, cash(desk));
  await ok(ann, `bills/${no}/reject`, { reason: "Not for work" });
  expect(await boxOf(ben, desk)).toMatchObject({ balance: 6000, waiting: 0 });
  expect(await total(olga)).toBe(500 + 3500);

  // More than the box holds is refused, also when approving.
  expect((await trySave(ben, "Big Shop", 5, 1900, cash(desk))).status()).toBe(201);
  expect((await trySave(dan, "Huge Shop", 5, 4200, cash(desk))).status()).toBe(422);
  const pending = await save(dan, "Huge Shop", 5, 4000, cash(desk));
  const drain = await save(ben, "Drain Shop", 5, 200, cash(desk));
  await refused(ann, `bills/${pending}/approve`, { amount: 4000 }, "not enough cash");
  expect((await ben.request.delete(`/api/bills/${drain}`)).status()).toBe(204);
  expect((await dan.request.delete(`/api/bills/${pending}`)).status()).toBe(204);
  expect(await balance(ben, desk)).toBe(4100);
  // The box's holder, a manager of cash, still can't approve; an approver not their own.
  const own = await save(ann, "Ann Shop", 6, 2100, cash(desk));
  await refused(ann, `bills/${own}/approve`, { amount: 2100 }, "");
  await ok(olga, `bills/${own}/approve`, { amount: 2100 });
  expect(await balance(ben, desk)).toBe(2000);
  await leave(olga, ann, ben, dan);
});

test("two spends at once never overdraw a box or share a number", async ({ browser }) => {
  const [olga, ben] = await team(browser, "Olga", "Ben");
  const start = await balance(ben, desk);
  const answers = await Promise.all(Array.from({ length: 6 }, (_, i) => trySave(i % 2 ? olga : ben, `Rush ${i}`, 7, 900, cash(desk))));
  const saved = answers.filter((a) => a.status() === 201);
  for (const a of answers.filter((x) => x.status() !== 201)) expect([409, 422]).toContain(a.status());
  expect(saved.length).toBeGreaterThan(0);
  expect(saved.length).toBeLessThanOrEqual(Math.floor(start / 900));
  expect(await balance(ben, desk)).toBe(start - saved.length * 900);
  const numbers = await Promise.all(saved.map(async (a) => (await record(ben, (await a.json()).id)).voucherNo));
  expect(new Set(numbers).size).toBe(numbers.length);
  for (const a of saved) expect((await ben.request.delete(`/api/bills/${(await a.json()).id}`)).status()).toBe(204);
  expect(await balance(ben, desk)).toBe(start);
  // Numbers of deleted vouchers are not used again.
  const next = await save(ben, "After Rush", 7, 100, cash(desk));
  const voucher = (await record(ben, next)).voucherNo;
  expect(voucher).toBeGreaterThan(Math.max(...numbers));
  const report = await json(ben, `cash/boxes/${desk}/report`);
  const others = Object.fromEntries(report.otherVouchers.map((v: { voucher: number; state: string }) => [v.voucher, v.state]));
  for (const n of numbers) expect(others[n]).toBe("Cancelled");
  // Moving a bill out of the box gives the number up, too.
  expect((await edit(ben, next, "After Rush", 7, 100, { paidFrom: "bankOrCard" })).status()).toBe(204);
  expect((await record(ben, next)).voucherNo).toBeNull();
  expect(await balance(ben, desk)).toBe(start);
  await leave(olga, ben);
});

test("an advance with receipts, change and overspending", async ({ browser }) => {
  const [olga, ann, ben, dan] = await team(browser, "Olga", "Ann", "Ben", "Dan");
  await ok(ben, `cash/boxes/${desk}/money`, { kind: "topUp", amount: 8000, date: "2026-12-08" });
  const start = await balance(ben, desk);
  await refused(dan, `cash/boxes/${desk}/advances`, { member: "Dan", amount: 100, purpose: "Mine", date: "2026-12-08" }, "Only the owner and the box's holder");
  await refused(ben, `cash/boxes/${desk}/advances`, { member: "Dan", amount: 2500, purpose: "Trip", date: "2026-12-08" }, "above the box's limit");
  await ok(ann, `cash/boxes/${desk}/advances`, { member: "Dan", amount: 2500, purpose: "Trip To Kandy", date: "2026-12-08" });
  expect(await balance(ben, desk)).toBe(start - 2500);
  const [advance] = (await json(dan, "cash")).advances;
  expect(advance).toMatchObject({ member: "Dan", amount: 2500, spent: 0, canManage: false });

  // A receipt doesn't take the cash out twice, and never waits.
  const before = await total(olga);
  const bus = await save(dan, "Bus Stand", 9, 2200, { paidFrom: "pettyCash", advanceId: advance.id });
  expect(await record(dan, bus)).toMatchObject({ status: "counted", advanceId: advance.id });
  expect(await balance(ben, desk)).toBe(start - 2500);
  expect(await total(olga)).toBe(before + 2200);
  await refused(ben, `cash/advances/${advance.id}/settle`, { returned: 100 }, "");
  await refused(dan, `cash/advances/${advance.id}/settle`, { returned: 300 }, "Only the owner and the box's holder");

  await ben.goto("/#cash");
  const advances = ben.getByRole("region", { name: "Advances" });
  await advances.getByRole("button", { name: "Settle Dan's advance" }).click();
  await expect(ben.getByLabel("Change returned (Rs)")).toHaveValue("300");
  await ben.getByRole("button", { name: "Settle advance" }).click();
  await expect(advances.getByText("No open advances.")).toBeVisible();
  expect(await balance(ben, desk)).toBe(start - 2200);
  // What it was settled with can't change until it is opened again.
  expect((await trySave(dan, "Late Shop", 9, 5, { paidFrom: "pettyCash", advanceId: advance.id })).status()).toBe(422);
  expect((await dan.request.delete(`/api/bills/${bus}`)).status()).toBe(422);
  expect((await edit(dan, bus, "Bus Stand", 9, 2300, { paidFrom: "pettyCash", advanceId: advance.id })).status()).toBe(422);
  // A correction that leaves the money alone is fine.
  expect((await edit(dan, bus, "Bus Stand Kandy", 9, 2200, { paidFrom: "pettyCash", advanceId: advance.id })).status()).toBe(204);
  await refused(ben, `cash/advances/${advance.id}/reopen`, { reason: " " }, "Enter the reason");
  await ok(ben, `cash/advances/${advance.id}/reopen`, { reason: "One more receipt" });
  expect(await balance(ben, desk)).toBe(start - 2500);
  await save(dan, "Tea Room", 9, 700, { paidFrom: "pettyCash", advanceId: advance.id });
  await ok(ben, `cash/advances/${advance.id}/settle`, { returned: 0 });
  // Dan spent 400 more than was given.
  expect((await json(dan, "cash")).owed).toEqual([{ member: "Dan", amount: 400 }]);
  await leave(olga, ann, ben, dan);
});

test("own money is paid back once and never split between members", async ({ browser }) => {
  const [olga, ben, dan] = await team(browser, "Olga", "Ben", "Dan");
  await save(dan, "Taxi", 10, 600, { paidFrom: "ownMoney", paidBy: "Dan" });
  expect((await trySave(dan, "Nobody", 10, 60, { paidFrom: "ownMoney" })).status()).toBe(422);
  expect((await json(olga, "balances")).members.every((m: { balance: number }) => m.balance === 0)).toBe(true);
  const [spent, start] = [await total(olga), await balance(ben, desk)];
  await refused(ben, "cash/pay-back", { member: "Dan", amount: 1001, boxId: desk, date: "2026-12-10" }, "1,000.00 at most");
  await refused(ben, "cash/pay-back", { member: "Dan", amount: 10, boxId: null, date: "2026-12-10" }, "Only the owner");
  await refused(dan, "cash/pay-back", { member: "Dan", amount: 10, boxId: desk, date: "2026-12-10" }, "Only the owner and the box's holder");
  await ben.goto("/#cash");
  await ben.getByRole("button", { name: "Pay Dan back" }).click();
  await ben.getByRole("dialog").getByLabel("Amount (Rs)").fill("400");
  await ben.getByRole("dialog").getByRole("button", { name: "Record payment" }).click();
  await expect(ben.getByRole("region", { name: "To pay back" }).getByText("Rs 600.00")).toBeVisible();
  await ok(olga, "cash/pay-back", { member: "Dan", amount: 600, boxId: null, date: "2026-12-10" });
  expect((await json(olga, "cash")).owed).toEqual([]);
  expect(await balance(ben, desk)).toBe(start - 400);
  expect(await total(olga)).toBe(spent);
  await leave(olga, ben, dan);
});

test("refunds, counts, transfers and undoing", async ({ browser }) => {
  const [olga, ben, dan] = await team(browser, "Olga", "Ben", "Dan");
  const id = await save(ben, "Paint Shop", 11, 1500, cash(desk));
  const [spent, start] = [await total(olga), await balance(ben, desk)];
  await refused(ben, `bills/${id}/refunds`, { amount: 1501, date: "2026-12-12", to: "pettyCash", cashBoxId: desk }, "");
  await ben.goto("/");
  await openBill(ben, "Paint Shop");
  const details = ben.getByRole("region", { name: "Bill details" });
  await details.getByRole("button", { name: "Record a refund" }).click();
  await ben.getByRole("dialog").getByLabel("Amount (Rs)").fill("500");
  await ben.getByRole("dialog").getByLabel("Date").fill("2026-12-12");
  await ben.getByRole("dialog").getByRole("button", { name: "Record refund" }).click();
  await expect(ben.getByRole("dialog")).toHaveCount(0);
  expect(await balance(ben, desk)).toBe(start + 500);
  expect(await total(olga)).toBe(spent - 500);
  expect((await json(ben, `bills/${id}`))).toMatchObject({ amount: 1000, record: { refunded: 500, voucherNo: expect.any(Number) } });
  expect((await trySave(ben, "Paint Shop", 11, 1500)).status()).toBe(422);

  // A shortage needs a reason and shows in the balance.
  await ben.goto("/#cash");
  const card = ben.getByRole("region", { name: "Front Desk" });
  await card.getByRole("button", { name: "Count cash" }).click();
  const dialog = ben.getByRole("dialog");
  await dialog.getByText("Add up notes and coins").click();
  const counted = start + 500 - 50;
  await dialog.getByLabel("Rs 50 ×").fill(String(counted / 50));
  await expect(dialog.getByLabel("Cash in the box (Rs)")).toHaveValue(String(counted));
  await expect(dialog.getByText("Rs 50.00 is missing.")).toBeVisible();
  await dialog.getByLabel("Reason").fill("Wrong change");
  await dialog.getByRole("button", { name: "Save count" }).click();
  await expect(card.getByText("Rs 50.00 missing")).toBeVisible();
  expect(await balance(ben, desk)).toBe(counted);

  const added = await post(olga, "cash/boxes", { name: "Store Room", holder: "Olga", fixedAmount: 3000, approvalLimit: null, lowAt: 100 });
  store = (await added.json()).id;
  await ok(ben, `cash/boxes/${desk}/transfer`, { toBoxId: store, amount: 700, date: "2026-12-13" });
  expect([await balance(olga, desk), await balance(olga, store)]).toEqual([counted - 700, 700]);
  await refused(ben, `cash/boxes/${desk}/transfer`, { toBoxId: store, amount: 1_000_000, date: "2026-12-13" }, "not enough cash");
  await refused(ben, `cash/boxes/${store}/money`, { kind: "topUp", amount: 1, date: "2026-12-13" }, "Only the owner and the box's holder");
  expect((await ben.request.get(`/api/cash/boxes/${store}/report`)).status()).toBe(404);

  // Undoing adds an opposite entry, once, on both sides.
  const line = (await json(olga, `cash/boxes/${desk}/report`)).lines.find((l: { text: string }) => l.text === "To Store Room");
  await refused(ben, `cash/movements/${line.movementId}/reverse`, { reason: "Wrong box" }, "holds both");
  await olga.goto("/#cash");
  await olga.getByLabel("Box", { exact: true }).selectOption({ label: "Front Desk" });
  await olga.getByLabel("From", { exact: true }).fill("2026-12-01");
  await olga.getByRole("button", { name: "Undo: To Store Room, Rs 700.00" }).click();
  await olga.getByLabel("Reason").fill("Wrong box");
  await olga.getByRole("button", { name: "Undo entry" }).click();
  await expect(olga.getByText("Undone: To Store Room")).toBeVisible();
  expect([await balance(olga, desk), await balance(olga, store)]).toEqual([counted, 0]);
  await refused(olga, `cash/movements/${line.movementId}/reverse`, { reason: "Again" }, "already undone");
  await refused(dan, `cash/movements/${line.movementId}/reverse`, { reason: "Again" }, "Only the owner and the box's holder");
  await leave(olga, ben, dan);
});

test("asking for a top-up and handing over a box", async ({ browser }) => {
  const [olga, ann, ben, cara, dan] = await team(browser, "Olga", "Ann", "Ben", "Cara", "Dan");
  const start = await balance(ben, desk);
  await ben.goto("/#cash");
  await ben.getByRole("button", { name: "Ask for a top-up: Front Desk" }).click();
  await ben.getByRole("dialog").getByLabel("Amount (Rs)").fill("1000");
  await ben.getByRole("button", { name: "Send request" }).click();
  await expect(ben.getByRole("region", { name: "Top-up requests" }).getByText("Rs 1,000.00 for Front Desk")).toBeVisible();
  const [request] = (await json(ann, "cash")).requests;
  await refused(ben, `cash/top-up-requests/${request.id}/accept`, {}, "", 403);
  await refused(cara, `cash/top-up-requests/${request.id}/accept`, {}, "", 403);
  await refused(ben, `cash/boxes/${desk}/top-up-requests`, { amount: 5 }, "already a request");
  await ann.goto("/#cash");
  await ann.getByRole("button", { name: "Accept the top-up for Front Desk" }).click();
  await expect(ann.getByRole("region", { name: "Top-up requests" })).toHaveCount(0);
  expect(await balance(ben, desk)).toBe(start + 1000);

  // The accountant sees every box and changes nothing.
  expect((await json(cara, "cash")).boxes.length).toBe(2);
  expect((await cara.request.get(`/api/cash/boxes/${desk}/report/export`)).status()).toBe(200);
  await refused(cara, `cash/boxes/${desk}/money`, { kind: "topUp", amount: 5, date: "2026-12-14" }, "", 403);
  await refused(cara, `cash/boxes/${desk}/advances`, { member: "Cara", amount: 5, purpose: "X", date: "2026-12-14" }, "", 403);

  await refused(ben, `cash/boxes/${desk}/handover`, { to: "Dan" }, "", 403);
  await ok(olga, `cash/boxes/${desk}/handover`, { to: "Dan" });
  await refused(dan, `cash/boxes/${desk}/handover/confirm`, { counted: start + 1000 }, "");
  await ok(ben, `cash/boxes/${desk}/count`, { counted: start + 1000 });
  await refused(ben, `cash/boxes/${desk}/handover/confirm`, { counted: start + 1000 }, "");
  // Cash that moved after the count means counting again.
  await save(ben, "Quick Shop", 15, 20, cash(desk));
  await refused(dan, `cash/boxes/${desk}/handover/confirm`, { counted: start + 1000 }, "");
  await ok(ben, `cash/boxes/${desk}/count`, { counted: start + 980 });
  await dan.goto("/#cash");
  await dan.getByRole("button", { name: "I agree, take over the box" }).click();
  await expect(dan.getByRole("region", { name: "Front Desk" }).getByText("Held by Dan")).toBeVisible();
  expect((await json(ben, "cash")).boxes).toEqual([]);
  // Whoever holds a box can't be removed.
  const members = await json(olga, "auth/members") as { id: number; name: string }[];
  expect((await olga.request.delete(`/api/auth/members/${members.find((m) => m.name === "Dan")!.id}`)).status()).toBe(422);
  await leave(olga, ann, ben, cara, dan);
});

test("the report adds up, prints and downloads", async ({ browser }) => {
  const [olga] = await team(browser, "Olga");
  const all = await json(olga, `cash/boxes/${desk}/report`);
  expect(all.opening).toBe(0);
  expect(all.closing).toBe(await balance(olga, desk));
  expect(Math.round((all.moneyIn - all.moneyOut) * 100) / 100).toBe(all.closing);
  const late = await json(olga, `cash/boxes/${desk}/report?from=2026-12-08`);
  const early = await json(olga, `cash/boxes/${desk}/report?to=2026-12-07`);
  expect(late.opening).toBe(early.closing);
  expect(late.closing).toBe(all.closing);
  const csv = await (await olga.request.get(`/api/cash/boxes/${desk}/report/export`)).text();
  expect(csv).toContain("Date,What,Note,Entered by,Voucher,In,Out,Balance");
  expect(csv.trim().split("\r\n").at(-1)!.endsWith(`,${all.closing}`) || csv.trim().endsWith(all.closing.toFixed(2))).toBe(true);
  const bills = await (await olga.request.get("/api/bills/export")).text();
  expect(bills.split("\r\n")[0]).toContain("Bill total,Entered by,Paid from,Voucher,Recipient,Note");
  expect(bills).toContain("Stamps for invoices");

  await olga.addInitScript(() => { window.print = () => { document.title = `Printed ${document.querySelector(".print-sheet")?.textContent}`; }; });
  await olga.goto("/");
  await olga.getByLabel("Search").fill("Stamp Shop");
  await openBill(olga, "Stamp Shop");
  await olga.getByRole("button", { name: "Print voucher" }).click();
  await expect(olga).toHaveTitle(/Printed Perera Hardware.*Petty cash voucher.*Voucher no\.1.*Post Office.*Stamps for invoices.*Rs 500\.00/);
  await olga.evaluate(() => window.dispatchEvent(new Event("afterprint")));
  await expect(olga.locator(".print-sheet")).toHaveCount(0);
  await leave(olga);
});

test("closing a box, and turning petty cash off keeps the records", async ({ browser, page }) => {
  const [olga] = await team(browser, "Olga");
  await refused(olga, `cash/boxes/${desk}/close`, {}, "");
  expect((await olga.request.delete(`/api/cash/boxes/${desk}`)).status()).toBe(422);
  await ok(olga, `cash/boxes/${store}/close`);
  expect((await trySave(olga, "Closed Shop", 16, 1, cash(store))).status()).toBe(422);
  await ok(olga, `cash/boxes/${store}/reopen`);

  const before = await total(olga);
  const id = await save(olga, "Last Shop", 16, 30, cash(desk));
  expect((await olga.request.put("/api/organization/parts", { data: { on: [] } })).status()).toBe(204);
  expect((await olga.request.get("/api/cash")).status()).toBe(403);
  expect((await trySave(olga, "Off Shop", 17, 1, cash(desk))).status()).toBe(422);
  expect(await total(olga)).toBe(before + 30);
  // A bill from a box can still be corrected and keeps its box.
  expect((await edit(olga, id, "Last Shop", 16, 35, cash(desk))).status()).toBe(204);
  expect(await record(olga, id)).toMatchObject({ cashBox: "Front Desk", cashBoxId: desk });
  await olga.goto("/");
  await expect(olga.getByRole("heading", { name: "Recent bills" })).toBeVisible();
  await expect(olga.getByRole("navigation", { name: "Main" }).first().getByRole("button", { name: "Petty cash" })).toHaveCount(0);

  // The household has none of it, not even for its owner.
  for (const path of ["cash", "cash/options", `cash/boxes/${desk}/report`]) expect((await page.request.get(`/api/${path}`)).status(), path).toBe(403);
  for (const path of ["cash/boxes", `cash/boxes/${desk}/money`, `cash/boxes/${desk}/advances`, "cash/pay-back", "cash/top-up-requests/1/accept", "bills/1/refunds"]) expect((await post(page, path)).status(), path).toBe(403);
  await leave(olga);
});
