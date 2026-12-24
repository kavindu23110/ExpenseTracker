import { useState } from "react";
import { money, monthYear, shortDate } from "@/lib/format";
import { useOrganization } from "@/features/organization/useOrganization";
import { householdApi } from "./householdApi";
import type { RecurringBill } from "./types";
import { BUTTON, INPUT, LABEL, PRIMARY } from "./ui";
import { useSaveAction } from "./useSaveAction";

const MONTHS_BACK = 12;
const MONTHS_AHEAD = 24;

/** The month a number of months away, as yyyy-MM. */
function addMonths(month: string, count: number) {
  const [y, m] = month.split("-").map(Number);
  const index = y * 12 + m - 1 + count;
  return `${Math.floor(index / 12)}-${String((index % 12) + 1).padStart(2, "0")}`;
}

/** Changes a recurring bill for the months the user picks, and payments already logged in them only when asked. */
export function RecurringBillEditForm({ bill, month, categories, onClose }: { bill: RecurringBill; month: string; categories: string[]; onClose: () => void }) {
  const [form, setForm] = useState({ name: bill.name, amount: String(bill.amount), day: String(bill.dayOfMonth), category: bill.category, from: month, until: "" });
  const [loggedAmount, setLoggedAmount] = useState(false);
  const [loggedCategory, setLoggedCategory] = useState(false);
  const [addsUnpaid, setAddsUnpaid] = useState(bill.addsUnpaid);
  const { has } = useOrganization();
  const months = [addMonths(month, -MONTHS_BACK)];
  if (bill.logged.length > 0 && bill.logged[0].date.slice(0, 7) < months[0]) months[0] = bill.logged[0].date.slice(0, 7);
  while (months[months.length - 1] < addMonths(month, MONTHS_AHEAD)) months.push(addMonths(months[months.length - 1], 1));
  const logged = bill.logged.filter((p) => p.date.slice(0, 7) >= form.from && (!form.until || p.date.slice(0, 7) <= form.until));
  const save = useSaveAction(() => householdApi.editRecurring(bill.id, {
    name: form.name, amount: Number(form.amount), dayOfMonth: Number(form.day), category: form.category, from: form.from, until: form.until || null,
    updateLoggedAmount: loggedAmount && logged.length > 0, updateLoggedCategory: loggedCategory && logged.length > 0, addsUnpaid,
  }), onClose);
  const set = (patch: Partial<typeof form>) => setForm({ ...form, ...patch });
  const option = (m: string) => <option key={m} value={m}>{monthYear(`${m}-01`)}</option>;
  return (
    <form aria-label={`Edit ${bill.name}`} className="flex w-full flex-col gap-3 rounded-[10px] bg-soft p-4" onSubmit={(e) => { e.preventDefault(); save.run(undefined); }}>
      <div className="flex flex-wrap items-end gap-2">
        <label className={LABEL}>Bill<input required data-capitalise maxLength={200} value={form.name} onChange={(e) => set({ name: e.target.value })} className={INPUT} /></label>
        <label className={LABEL}>Usual amount<input required type="number" min="0.01" step="any" value={form.amount} onChange={(e) => set({ amount: e.target.value })} className={`${INPUT} w-28`} /></label>
        <label className={LABEL}>Due day<input required type="number" min="1" max="31" value={form.day} onChange={(e) => set({ day: e.target.value })} className={`${INPUT} w-20`} /></label>
        <label className={LABEL}>Category<select value={form.category} onChange={(e) => set({ category: e.target.value })} className={INPUT}>{categories.map((c) => <option key={c}>{c}</option>)}</select></label>
      </div>
      {has("supplierBills") && <label className="flex min-h-11 w-full items-center gap-3 text-sm"><input type="checkbox" className="size-5 flex-none" checked={addsUnpaid} onChange={(e) => setAddsUnpaid(e.target.checked)} />Add it each month as a bill to pay</label>}
      <fieldset className="flex flex-col gap-2">
        <legend className="mb-1 text-sm font-bold">Which months change?</legend>
        <div className="flex flex-wrap gap-2">
          <label className={LABEL}>From<select value={form.from} onChange={(e) => set({ from: e.target.value, until: form.until && form.until < e.target.value ? "" : form.until })} className={INPUT}>{months.map(option)}</select></label>
          <label className={LABEL}>Until<select value={form.until} onChange={(e) => set({ until: e.target.value })} className={INPUT}><option value="">No end</option>{months.filter((m) => m >= form.from).map(option)}</select></label>
        </div>
        <p className="text-[13px] text-muted">Other months keep their amount, due day and category. A new name applies to every month.</p>
      </fieldset>
      {logged.length > 0 && (
        <fieldset className="flex flex-col gap-1">
          <legend className="text-sm font-bold">{logged.length} {logged.length === 1 ? "payment" : "payments"} already logged in these months</legend>
          <p className="text-[13px] text-muted">{logged.map((p) => `${shortDate(p.date)} ${p.date.slice(0, 4)}: ${money(p.amount)}, ${p.category}`).join(" · ")}. They stay as they are unless you tick a box.</p>
          <label className="flex min-h-11 items-center gap-3 text-sm"><input type="checkbox" className="size-5 flex-none" checked={loggedAmount} onChange={(e) => setLoggedAmount(e.target.checked)} />Change the amount to {money(Number(form.amount))}</label>
          <label className="flex min-h-11 items-center gap-3 text-sm"><input type="checkbox" className="size-5 flex-none" checked={loggedCategory} onChange={(e) => setLoggedCategory(e.target.checked)} />Change the category to {form.category}</label>
        </fieldset>
      )}
      {save.error && <p role="alert" className="text-sm font-semibold text-warn">{save.error}</p>}
      <div className="flex flex-wrap gap-2">
        <button type="submit" disabled={save.busy} className={PRIMARY}>{save.busy ? "Saving…" : "Save changes"}</button>
        <button type="button" onClick={onClose} className={BUTTON}>Cancel</button>
      </div>
    </form>
  );
}
