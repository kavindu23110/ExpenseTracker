import { expect, test, type Browser, type Page } from "@playwright/test";

const NOBODY = { storageState: { cookies: [], origins: [] } };
const FIRM = "Nadesan Stores";
const PASSWORD = "closing-password-1";
const PARTS = ["pettyCash", "supplierBills", "notesAndFiles", "bankMatching", "monthClosing"];

const iso = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
const now = new Date();
const today = iso(now);
/** A day of a month counted from this one; the first one is always over for months before it. */
const on = (day: number, months = -1) => iso(new Date(now.getFullYear(), now.getMonth() + months, day));
const LAST = on(1).slice(0, 7);
const slashed = (date: string) => date.split("-").reverse().join("/");

async function as(browser: Browser, name: string) {
  const page = await (await browser.newContext(NOBODY)).newPage();
  expect((await page.request.post("/api/auth/login", { data: { organization: FIRM, name, password: PASSWORD } })).status()).toBe(200);
  return page;
}
const leave = (...pages: Page[]) => Promise.all(pages.map((p) => p.context().close()));
type Extra = { paidBy?: string; paidFrom?: string; cashBoxId?: number; extra?: object };
const body = (shop: string, date: string, amount: number, extra: Extra = {}) => ({
  lang: "en", merchant: shop, date, amount, category: "Groceries", suggestedCategory: "Groceries",
  items: [{ name: "Thing", qty: 1, price: amount, amount }], charges: [], manual: true, ...extra,
});
const trySave = (page: Page, shop: string, date: string, amount: number, extra?: Extra) => page.request.post("/api/bills", { multipart: { bill: JSON.stringify(body(shop, date, amount, extra)) } });
async function save(page: Page, shop: string, date: string, amount: number, extra?: Extra) {
  const response = await trySave(page, shop, date, amount, extra);
  expect(response.status(), await response.text()).toBe(201);
  return (await response.json()).id as number;
}
const json = async (page: Page, path: string) => {
  const response = await page.request.get(`/api/${path}`);
  expect(response.status(), path).toBe(200);
  return response.json();
};
type Method = "post" | "put" | "delete";
async function ok(page: Page, method: Method, path: string, data?: object) {
  const response = await page.request[method](`/api/${path}`, { data });
  expect(response.ok(), `${path}: ${response.status()} ${await response.text()}`).toBe(true);
  return response.status() === 204 ? null : response.json();
}
async function refused(page: Page, method: Method, path: string, data?: object, words = "", status = 422) {
  const response = await page.request[method](`/api/${path}`, { data });
  expect(response.status(), `${method} ${path}: ${await response.text()}`).toBe(status);
  if (words) expect((await response.json()).detail).toContain(words);
}
type Line = { id: number; description: string; amount: number; state: string; match: { text: string; billId: number } | null; suggestions: { kind: string; id: number; text: string }[] };
const lines = async (page: Page) => (await json(page, "bank")).lines as Line[];
const line = async (page: Page, text: string) => (await lines(page)).find((l) => l.description === text)!;
const boxId = async (page: Page) => (await json(page, "cash/options")).boxes[0].id as number;
const total = async (page: Page) => (await json(page, "dashboard?period=all")).summary.total as number;

// The tests run in order, each on what the ones before it saved.

test("a statement is read and matched by a person", async ({ browser }) => {
  const olga = await (await browser.newContext(NOBODY)).newPage();
  await ok(olga, "post", "organizations", { organization: FIRM, name: "Olga", password: PASSWORD });
  for (const name of ["Ann", "Dan", "Cara"]) await ok(olga, "post", "auth/members", { name, password: PASSWORD });
  const members = await json(olga, "auth/members") as { id: number; name: string }[];
  const role = (name: string, r: string) => ok(olga, "put", `organization/members/${members.find((m) => m.name === name)!.id}/role`, { role: r });
  await role("Ann", "approver");
  await role("Cara", "accountant");
  expect((await olga.request.get("/api/bank")).status()).toBe(403);
  await refused(olga, "post", `months/${LAST}/close`, undefined, "", 403);
  await ok(olga, "put", "organization/parts", { on: PARTS });

  await ok(olga, "post", "cash/boxes", { name: "Desk", holder: "Olga", fixedAmount: 5000 });
  await ok(olga, "post", `cash/boxes/${await boxId(olga)}/money`, { kind: "opening", amount: 5000, date: on(2) });
  await save(olga, "Tile Centre", on(5), 1250.5, { paidFrom: "bankOrCard" });
  await save(olga, "Twin Shop", on(6), 300, { paidFrom: "bankOrCard" });
  await save(olga, "Other Twin", on(7), 300, { paidFrom: "bankOrCard" });
  await save(olga, "Cash Shop", on(7), 75, { paidFrom: "ownMoney", paidBy: "Dan" });

  const csv = ["Account no.,123456", "", "Date,Particulars,Debit,Credit,Balance",
    `${slashed(on(2))},"ATM WITHDRAWAL, COLOMBO","5,000.00",,95000.00`, `${slashed(on(6))},POS TILE CENTRE,"1,250.50",,93749.50`,
    `${slashed(on(8))},POS 4411,300.00,,93449.50`, `${slashed(on(9))},SERVICE CHARGE,25.00,,93424.50`, `${slashed(on(9))},SERVICE CHARGE,25.00,,93399.50`,
    `${slashed(on(10))},POS NEW SUPPLIER,640.00,,92759.50`, `${slashed(on(11))},DEPOSIT,,"1,000.00",93759.50`, ",Total,\"7,240.50\",\"1,000.00\","].join("\r\n");
  const file = { name: "statement.csv", mimeType: "text/csv", buffer: Buffer.from(csv) };
  await olga.goto("/#bank");
  await olga.locator("label", { hasText: "Add a statement" }).locator("input").setInputFiles(file);
  const dialog = olga.getByRole("dialog");
  await expect(dialog.getByLabel("Money out")).toHaveValue("2");
  await expect(dialog.getByRole("table", { name: "First lines" })).toContainText("ATM WITHDRAWAL, COLOMBO");
  await expect(dialog.getByText("1 row has no date or amount and is left out.")).toBeVisible();
  await dialog.getByRole("button", { name: "Add 7 lines" }).click();
  await expect(olga.getByText("7 lines added.")).toBeVisible();
  // The same file again adds nothing.
  await olga.locator("label", { hasText: "Add a statement" }).locator("input").setInputFiles(file);
  await dialog.getByRole("button", { name: "Add 7 lines" }).click();
  await expect(olga.getByText("0 lines added. 7 already there, so skipped.")).toBeVisible();
  expect((await lines(olga)).every((l) => l.state === "open")).toBe(true);

  await olga.getByRole("button", { name: /^Match to Tile Centre/ }).click();
  await olga.getByRole("button", { name: /^Match to Cash for Desk/ }).click();
  await expect(olga.getByRole("button", { name: "Matched (2)", exact: true })).toBeVisible();
  // Two payments of the same amount: a person has to choose.
  await olga.getByRole("button", { name: "Choose from 2 payments" }).click();
  await dialog.getByRole("button", { name: /^Other Twin/ }).click();
  await expect(olga.getByRole("button", { name: "Matched (3)", exact: true })).toBeVisible();
  expect((await line(olga, "POS 4411")).match!.text).toBe("Other Twin");
  await expect(olga.getByRole("region", { name: "Not in the bank" })).toContainText("Twin Shop");
  await expect(olga.getByRole("region", { name: "Not in the bank" })).not.toContainText("Cash Shop");

  const before = await total(olga);
  await olga.getByRole("listitem").filter({ hasText: "POS NEW SUPPLIER" }).getByRole("button", { name: "Add the bill" }).click();
  await dialog.getByLabel("Shop or supplier").fill("New Supplier");
  await dialog.getByRole("button", { name: "Add bill" }).click();
  await expect(olga.getByRole("button", { name: "Matched (4)", exact: true })).toBeVisible();
  expect(await total(olga)).toBe(before + 640);
  await olga.getByRole("listitem").filter({ hasText: "SERVICE CHARGE" }).first().getByRole("button", { name: "Set aside" }).click();
  await dialog.getByLabel("Reason").fill("Bank fee");
  await dialog.getByRole("button", { name: "Set aside" }).click();
  await expect(olga.getByRole("button", { name: "Set aside (1)", exact: true })).toBeVisible();
  await leave(olga);
});

test("matches are checked and follow the payment", async ({ browser }) => {
  const [olga, ann, dan, cara] = await Promise.all(["Olga", "Ann", "Dan", "Cara"].map((n) => as(browser, n)));
  expect((await dan.request.get("/api/bank")).status()).toBe(403);
  await json(cara, "bank");
  const [deposit, tile] = [await line(olga, "DEPOSIT"), await line(olga, "POS TILE CENTRE")];
  for (const page of [dan, cara]) for (const path of ["match", "ignore", "clear", "bill"]) await refused(page, "post", `bank/lines/${deposit.id}/${path}`, {}, "", 403);
  const twin = (await json(olga, "bank")).missing.find((m: { text: string }) => m.text === "Twin Shop");
  await refused(ann, "post", `bank/lines/${deposit.id}/match`, { kind: "payment", id: twin.id }, "different amounts");
  await refused(ann, "post", `bank/lines/${deposit.id}/match`, { kind: "payment", id: 999 }, "from the list");
  await refused(ann, "post", `bank/lines/${deposit.id}/bill`, { shop: "A", category: "Other" }, "not a bill");
  await refused(ann, "post", `bank/lines/${tile.id}/ignore`, { reason: "x" }, "already matched");
  await refused(ann, "delete", "bank/uploads/1", undefined, "already matched");
  await refused(ann, "post", "bank/lines", { lines: [{ date: on(1, 2), description: "Later", amount: 5 }] }, "in the future");
  // One payment can't be matched twice, even at the same moment.
  await ok(ann, "post", "bank/lines", { lines: [{ date: on(8), description: "FIRST", amount: -300 }, { date: on(8), description: "SECOND", amount: -300 }] });
  const both = await Promise.all(["FIRST", "SECOND"].map(async (d) => ann.request.post(`/api/bank/lines/${(await line(ann, d)).id}/match`, { data: { kind: "payment", id: twin.id } })));
  expect(both.map((r) => r.status()).sort()).toEqual([204, 422]);
  // A changed amount makes the line open again.
  const id = tile.match!.billId;
  await ok(olga, "put", `bills/${id}`, body("Tile Centre", on(5), 1300, { paidFrom: "bankOrCard" }));
  expect((await line(olga, "POS TILE CENTRE")).state).toBe("open");
  await ok(olga, "put", `bills/${id}`, body("Tile Centre", on(5), 1250.5, { paidFrom: "bankOrCard" }));
  expect((await line(olga, "POS TILE CENTRE")).state).toBe("matched");
  // So does deleting the bill for good.
  const gone = await save(olga, "Short Life", on(12), 41, { paidFrom: "bankOrCard" });
  await ok(olga, "post", "bank/lines", { lines: [{ date: on(12), description: "SHORT", amount: -41 }] });
  const short = await line(olga, "SHORT");
  await ok(olga, "post", `bank/lines/${short.id}/match`, short.suggestions[0]);
  await ok(olga, "delete", `bills/${gone}`);
  expect((await line(olga, "SHORT")).state).toBe("open");
  await ok(olga, "delete", `bin/${gone}`);
  expect((await line(olga, "SHORT")).state).toBe("open");
  await ok(olga, "delete", "bank/uploads/3");
  expect(await line(olga, "SHORT")).toBeUndefined();
  await leave(olga, ann, dan, cara);
});

test("nothing in a closed month can change", async ({ browser }) => {
  const [olga, ann, dan] = await Promise.all(["Olga", "Ann", "Dan"].map((n) => as(browser, n)));
  const box = await boxId(olga);
  await ok(olga, "put", "organization/settings", { ...(await json(olga, "organization/settings")), approvalLimit: 5000 });
  const waiting = await save(dan, "Waiting Shop", on(13), 6000);
  const unpaid = await save(olga, "Later Supplier", on(14), 800, { extra: { dueOn: on(20) } });
  const plain = await save(olga, "Plain Shop", on(15), 90);
  const binned = await save(olga, "Binned Shop", on(16), 91);
  await ok(olga, "delete", `bills/${binned}`);
  const open = await save(olga, "Open Shop", today, 92);
  await ok(olga, "post", `cash/boxes/${box}/advances`, { member: "Dan", amount: 100, purpose: "Trip", date: on(17) });

  await refused(ann, "post", `months/${LAST}/close`, undefined, "", 403);
  expect((await ann.request.get("/api/months")).status()).toBe(403);
  await refused(olga, "post", `months/${today.slice(0, 7)}/close`, undefined, "that is over");
  await refused(olga, "post", "months/nonsense/close", undefined, "Choose a month");
  await olga.goto("/#months");
  await olga.getByRole("button", { name: /^Close / }).first().click();
  const dialog = olga.getByRole("dialog");
  for (const text of ["1 bill is waiting for approval", "1 advance is still open", "Cash not counted: Desk", /bank lines? (is|are) not matched/]) await expect(dialog.getByText(text)).toBeVisible();
  await dialog.getByRole("button", { name: "Close anyway" }).click();
  await expect(olga.getByText("Closed", { exact: true })).toBeVisible();
  await refused(olga, "post", `months/${LAST}/close`, undefined, "already closed");

  const all = await total(olga);
  const closed = "is closed. The owner can open it again";
  expect((await (await trySave(olga, "New Shop", on(18), 5)).json()).detail).toContain(closed);
  await refused(olga, "put", `bills/${plain}`, body("Plain Shop", on(15), 95), closed);
  // Neither out of the month nor into it.
  await refused(olga, "put", `bills/${plain}`, body("Plain Shop", today, 90), closed);
  await refused(olga, "put", `bills/${open}`, body("Open Shop", on(15), 92), closed);
  await refused(olga, "delete", `bills/${plain}`, undefined, closed);
  await refused(olga, "post", `bin/${binned}/restore`, undefined, closed);
  await refused(olga, "delete", `bin/${binned}`, undefined, closed);
  await refused(olga, "post", `bills/${waiting}/approve`, { amount: 6000 }, closed);
  await refused(olga, "post", `bills/${waiting}/reject`, { reason: "No" }, closed);
  await refused(olga, "post", `bills/${plain}/refunds`, { amount: 5, date: today, to: null, cashBoxId: null }, closed);
  await refused(olga, "post", `bills/${unpaid}/credits`, { amount: 5, date: today }, closed);
  await refused(olga, "post", `bills/${unpaid}/payments`, { amount: 5, date: on(15), from: "bankOrCard" }, closed);
  await refused(olga, "post", `cash/boxes/${box}/money`, { kind: "topUp", amount: 5, date: on(15) }, closed);
  const added = await olga.request.post(`/api/bills/${plain}/files`, { multipart: { file: { name: "a.pdf", mimeType: "application/pdf", buffer: Buffer.from("%PDF-1.4 x") } } });
  expect((await added.json()).detail).toContain(closed);
  expect(await total(olga)).toBe(all);

  // Paying one of its bills later and merging shops change none of its figures.
  await ok(olga, "post", `bills/${unpaid}/payments`, { amount: 800, date: today, from: "bankOrCard" });
  await ok(olga, "post", "shops/merge", { names: ["Plain Shop", "Open Shop"], into: "Open Shop" });
  expect((await json(olga, `bills/${plain}`)).merchant).toBe("Open Shop");
  expect(await total(olga)).toBe(all);

  // Turning the part off opens nothing, and the page stays.
  await ok(olga, "put", "organization/parts", { on: ["pettyCash", "supplierBills"] });
  await refused(olga, "delete", `bills/${plain}`, undefined, closed);
  await olga.goto("/#months");
  await olga.reload();
  await olga.getByRole("button", { name: /^Open .* again$/ }).click();
  await dialog.getByLabel("Reason").fill("Late invoice");
  await dialog.getByRole("button", { name: "Open month" }).click();
  // With the part off and nothing locked, the page goes away.
  await expect(olga.getByRole("navigation", { name: "Main" }).first().getByRole("button", { name: "Month closing" })).toHaveCount(0);
  const [history] = (await json(olga, "months")).find((m: { month: string }) => m.month === LAST).history;
  expect(history).toMatchObject({ closedBy: "Olga", reopenedBy: "Olga", reason: "Late invoice" });
  await ok(olga, "delete", `bills/${plain}`);
  await leave(olga, ann, dan);
});

test("the household has none of it", async ({ page }) => {
  for (const path of ["bank", "months"]) expect((await page.request.get(`/api/${path}`)).status(), path).toBe(403);
  for (const path of ["bank/lines", "bank/lines/1/match", "bank/lines/1/ignore", "bank/lines/1/clear", "bank/lines/1/bill", `months/${LAST}/close`, `months/${LAST}/reopen`]) await refused(page, "post", path, {}, "", 403);
  await refused(page, "delete", "bank/uploads/1", undefined, "", 403);
});
