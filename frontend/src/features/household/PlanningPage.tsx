import { useQuery } from "@tanstack/react-query";
import { X } from "lucide-react";
import { useState } from "react";
import { Badge } from "@/components/ui/Badge";
import { Bar } from "@/components/ui/Bar";
import { Card } from "@/components/ui/Card";
import { PageHeader } from "@/components/ui/PageHeader";
import { money, monthYear, shortDate } from "@/lib/format";
import { CategoryIcon } from "@/components/ui/CategoryIcon";
import { useOrganization } from "@/features/organization/useOrganization";
import { householdApi } from "./householdApi";
import { RecurringBillEditForm } from "./RecurringBillEditForm";
import type { BudgetRow, Goal, Planning, RecurringBill } from "./types";
import { BUTTON, HEADING, INPUT, LABEL, PRIMARY } from "./ui";
import { useAccess } from "./useAccess";
import { useSaveAction } from "./useSaveAction";

const STATUS = {
  paid: { tone: "good", text: "Paid" },
  overdue: { tone: "bad", text: "Overdue" },
  dueSoon: { tone: "bad", text: "Due soon" },
  upcoming: { tone: "neutral", text: "Upcoming" },
} as const;

function BudgetLine({ row }: { row: BudgetRow }) {
  const [editing, setEditing] = useState(false);
  const [limit, setLimit] = useState("");
  const { canEdit } = useAccess("budgets");
  const save = useSaveAction((value: number | null) => householdApi.setBudget(row.category, value), () => setEditing(false));
  return (
    <div className="flex flex-col gap-1.5 border-b border-line-soft py-3 last:border-0">
      <div className="flex flex-wrap items-center justify-between gap-2 text-sm">
        <span className="flex items-center gap-2.5"><span className="text-accent"><CategoryIcon category={row.category} /></span><strong className="font-semibold">{row.category}</strong></span>
        <span className="flex items-center gap-2">
          <span className="font-figures">{money(row.spent)}{row.limit != null && ` of ${money(row.limit)}`}</span>
          {row.over && <Badge tone="bad">Over budget</Badge>}
          {canEdit && <button type="button" aria-label={`Set budget for ${row.category}`} onClick={() => { setLimit(row.limit?.toString() ?? ""); setEditing(!editing); }} className={BUTTON}>{row.limit == null ? "Set" : "Change"}</button>}
        </span>
      </div>
      {row.limit != null && <Bar percent={Math.min(100, row.percent)} warn={row.over} />}
      {editing && (
        <form className="flex flex-wrap gap-2" onSubmit={(e) => { e.preventDefault(); save.run(Number(limit)); }}>
          <input required type="number" min="1" step="any" aria-label={`Monthly budget for ${row.category}`} value={limit} onChange={(e) => setLimit(e.target.value)} className={`${INPUT} w-36`} />
          <button type="submit" disabled={save.busy} className={PRIMARY}>Save</button>
          {row.limit != null && <button type="button" disabled={save.busy} onClick={() => { if (window.confirm(`Remove the budget for ${row.category}?`)) save.run(null); }} className={BUTTON}>Remove</button>}
        </form>
      )}
      {save.error && <p role="alert" className="text-sm font-semibold text-warn">{save.error}</p>}
    </div>
  );
}

function GoalCard({ goal }: { goal: Goal }) {
  const [amount, setAmount] = useState("");
  const { canEdit } = useAccess("budgets");
  const add = useSaveAction((value: number) => householdApi.addSaving(goal.id, value), () => setAmount(""));
  const remove = useSaveAction(() => householdApi.removeGoal(goal.id));
  return (
    <div className="flex flex-col gap-2 rounded-xl border border-line p-4">
      <div className="flex flex-wrap items-baseline justify-between gap-2">
        <strong>{goal.name}</strong>
        <span className="text-[13px] text-muted">by {shortDate(goal.dueDate)} {goal.dueDate.slice(0, 4)}</span>
      </div>
      <Bar percent={Math.min(100, goal.percent)} />
      <p className="text-sm"><span className="font-figures">{money(goal.saved)}</span> of <span className="font-figures">{money(goal.target)}</span>{goal.monthlyNeeded > 0 && <> · set aside <strong className="font-figures">{money(goal.monthlyNeeded)}</strong> a month</>}</p>
      {canEdit && <form className="flex flex-wrap gap-2" onSubmit={(e) => { e.preventDefault(); add.run(Number(amount)); }}>
        <input required type="number" step="any" aria-label={`Amount for ${goal.name}`} placeholder="Amount" value={amount} onChange={(e) => setAmount(e.target.value)} className={`${INPUT} w-32`} />
        <button type="submit" disabled={add.busy} className={BUTTON}>Add saving</button>
        <button type="button" disabled={remove.busy} onClick={() => { if (window.confirm(`Delete the goal "${goal.name}"?`)) remove.run(undefined); }} className={BUTTON}>Delete</button>
      </form>}
      {(add.error || remove.error) && <p role="alert" className="text-sm font-semibold text-warn">{add.error || remove.error}</p>}
    </div>
  );
}

function AddGoal() {
  const [form, setForm] = useState({ name: "", target: "", due: "" });
  const save = useSaveAction(() => householdApi.addGoal(form.name, Number(form.target), form.due), () => setForm({ name: "", target: "", due: "" }));
  return (
    <form className="flex flex-wrap items-end gap-2" onSubmit={(e) => { e.preventDefault(); save.run(undefined); }}>
      <label className={LABEL}>Saving for<input required data-capitalise value={form.name} placeholder="School fees" onChange={(e) => setForm({ ...form, name: e.target.value })} className={INPUT} /></label>
      <label className={LABEL}>Target<input required type="number" min="1" step="any" value={form.target} onChange={(e) => setForm({ ...form, target: e.target.value })} className={`${INPUT} w-32`} /></label>
      <label className={LABEL}>Needed by<input required type="date" value={form.due} onChange={(e) => setForm({ ...form, due: e.target.value })} className={INPUT} /></label>
      <button type="submit" disabled={save.busy} className={PRIMARY}>Add goal</button>
      {save.error && <p role="alert" className="w-full text-sm font-semibold text-warn">{save.error}</p>}
    </form>
  );
}

function BillLine({ bill, month, categories }: { bill: RecurringBill; month: string; categories: string[] }) {
  const [editing, setEditing] = useState(false);
  const [amount, setAmount] = useState(bill.amount.toString());
  const { canEdit } = useAccess("budgets");
  const pay = useSaveAction(() => householdApi.payRecurring(bill.id, Number(amount)));
  const remove = useSaveAction(() => householdApi.removeRecurring(bill.id));
  const status = STATUS[bill.status];
  return (
    <div className="flex flex-wrap items-center justify-between gap-3 border-b border-line-soft py-3 last:border-0">
      <div className="flex min-w-0 flex-col gap-0.5">
        <span className="flex flex-wrap items-center gap-2"><strong>{bill.name}</strong><Badge tone={status.tone}>{bill.addsUnpaid && bill.status === "paid" ? "Bill added" : status.text}</Badge></span>
        <span className="text-[13px] text-muted">Due {shortDate(bill.dueDate)} · {bill.category}</span>
        {bill.upcoming.map((u) => <span key={u.month} className="text-[13px] text-muted">From {monthYear(`${u.month}-01`)}: {money(u.amount)}, due day {u.dayOfMonth}, {u.category}</span>)}
      </div>
      <form className="flex flex-wrap items-center gap-2" onSubmit={(e) => { e.preventDefault(); pay.run(undefined); }}>
        {bill.status === "paid" || !canEdit ? <span className="font-figures text-sm">{money(bill.amount)} usual</span> : (
          <>
            <input required type="number" min="0.01" step="any" aria-label={`Amount paid for ${bill.name}`} value={amount} onChange={(e) => setAmount(e.target.value)} className={`${INPUT} w-28`} />
            <button type="submit" disabled={pay.busy} className={PRIMARY}>{bill.addsUnpaid ? "Add bill to pay" : "Mark paid"}</button>
          </>
        )}
        {canEdit && <>
        <button type="button" aria-label={`Edit ${bill.name}`} aria-expanded={editing} onClick={() => setEditing(!editing)} className={BUTTON}>Edit</button>
        <button type="button" disabled={remove.busy} onClick={() => { if (window.confirm(`Delete the recurring bill "${bill.name}"? Expenses already logged stay.`)) remove.run(undefined); }} className={BUTTON}>Delete</button>
        </>}
      </form>
      {editing && <RecurringBillEditForm bill={bill} month={month} categories={categories} onClose={() => setEditing(false)} />}
      {(pay.error || remove.error) && <p role="alert" className="w-full text-sm font-semibold text-warn">{pay.error || remove.error}</p>}
    </div>
  );
}

function AddBill({ categories }: { categories: string[] }) {
  const empty = { name: "", amount: "", day: "", category: "Utilities", addsUnpaid: false };
  const { has } = useOrganization();
  const [form, setForm] = useState(empty);
  const save = useSaveAction(() => householdApi.addRecurring(form.name, Number(form.amount), Number(form.day), form.category, form.addsUnpaid), () => setForm(empty));
  return (
    <form className="flex flex-wrap items-end gap-2" onSubmit={(e) => { e.preventDefault(); save.run(undefined); }}>
      <label className={LABEL}>Bill<input required data-capitalise value={form.name} placeholder="Electricity" onChange={(e) => setForm({ ...form, name: e.target.value })} className={INPUT} /></label>
      <label className={LABEL}>Usual amount<input required type="number" min="0.01" step="any" value={form.amount} onChange={(e) => setForm({ ...form, amount: e.target.value })} className={`${INPUT} w-28`} /></label>
      <label className={LABEL}>Due day<input required type="number" min="1" max="31" value={form.day} onChange={(e) => setForm({ ...form, day: e.target.value })} className={`${INPUT} w-20`} /></label>
      <label className={LABEL}>Category<select value={form.category} onChange={(e) => setForm({ ...form, category: e.target.value })} className={INPUT}>{categories.map((c) => <option key={c}>{c}</option>)}</select></label>
      {has("supplierBills") && <label className="flex min-h-11 w-full items-center gap-3 text-sm"><input type="checkbox" className="size-5 flex-none" checked={form.addsUnpaid} onChange={(e) => setForm({ ...form, addsUnpaid: e.target.checked })} />Add it each month as a bill to pay</label>}
      <button type="submit" disabled={save.busy} className={PRIMARY}>Add bill</button>
      {save.error && <p role="alert" className="w-full text-sm font-semibold text-warn">{save.error}</p>}
    </form>
  );
}

function Subscriptions({ items }: { items: Planning["subscriptions"] }) {
  const add = useSaveAction((s: Planning["subscriptions"][number]) => householdApi.addRecurring(s.merchant, s.amount, s.dayOfMonth, s.category));
  const { canEdit } = useAccess("budgets");
  if (items.length === 0 || !canEdit) return null;
  return (
    <Card label="Possible subscriptions" className="gap-3">
      <div className="flex flex-col gap-0.5">
        <h2 className={HEADING}>Looks like a monthly charge</h2>
        <p className="text-[13px] text-muted">These shops charged about the same amount once a month for a few months. Add one as a recurring bill to get reminders, or cancel it if you no longer use it.</p>
      </div>
      {items.map((s) => (
        <div key={s.merchant} className="flex flex-wrap items-center justify-between gap-2 border-b border-line-soft pb-3 text-sm">
          <span className="min-w-0"><strong>{s.merchant}</strong> · Rs {s.amount.toLocaleString()} around day {s.dayOfMonth} · {s.months} months</span>
          <button type="button" disabled={add.busy} onClick={() => add.run(s)} className={BUTTON}>Add as recurring bill</button>
        </div>
      ))}
      {add.error && <p role="alert" className="text-sm font-semibold text-warn">{add.error}</p>}
    </Card>
  );
}

function Content({ data }: { data: Planning }) {
  const [all, setAll] = useState(false);
  const { canEdit } = useAccess("budgets");
  // Categories with a budget come first, then ones with spending; the rest stay out of the way.
  const active = data.budgets.filter((b) => b.limit != null || b.spent > 0).sort((a, b) => Number(b.limit != null) - Number(a.limit != null));
  const idle = data.budgets.filter((b) => !active.includes(b));
  const attention = data.bills.filter((b) => b.status === "overdue" || b.status === "dueSoon");
  return (
    <>
      <PageHeader title="Budgets & bills" />
      {attention.length > 0 && (
        <p role="status" className="rounded-[10px] bg-warn-soft px-4 py-3 text-sm font-semibold text-warn">
          Needs attention: {attention.map((b) => `${b.name} (${b.status === "overdue" ? "overdue since" : "due"} ${shortDate(b.dueDate)})`).join(", ")}
        </p>
      )}
      <div className="grid grid-cols-1 items-start gap-5 xl:grid-cols-2">
        <Card label="Monthly budgets" className="gap-1">
          <h2 className={HEADING}>Budgets for {monthYear(`${data.month}-01`)}</h2>
          <p className="mb-2 text-[13px] text-muted">Spending counts every bill dated this month.</p>
          {active.map((b) => <BudgetLine key={b.category} row={b} />)}
          {all && idle.map((b) => <BudgetLine key={b.category} row={b} />)}
          {idle.length > 0 && <button type="button" aria-expanded={all} onClick={() => setAll(!all)} className={`${BUTTON} mt-2 self-start`}>{all ? "Hide unused categories" : `Show ${idle.length} unused ${idle.length === 1 ? "category" : "categories"}`}</button>}
        </Card>
        <div className="flex min-w-0 flex-col gap-5">
          <Card label="Recurring bills" className="gap-3">
            <div className="flex flex-col gap-0.5">
              <h2 className={HEADING}>Recurring bills</h2>
              <p className="text-[13px] text-muted">Marking a bill paid adds it to your expenses.</p>
            </div>
            {data.bills.length === 0 ? <p className="text-[15px] text-muted">No recurring bills yet.</p> : <div>{data.bills.map((b) => <BillLine key={`${b.id}|${b.amount}`} bill={b} month={data.month} categories={data.categories} />)}</div>}
            {canEdit && <AddBill categories={data.categories} />}
          </Card>
          <Subscriptions items={data.subscriptions} />
          {canEdit && <Categories custom={data.customCategories} />}
          <Card label="Savings goals" className="gap-3">
            <div className="flex flex-col gap-0.5">
              <h2 className={HEADING}>Saving for irregular costs</h2>
              <p className="text-[13px] text-muted">Set money aside each month for costs that don&apos;t come monthly. This records what you have set aside; it doesn&apos;t move any money.</p>
            </div>
            {data.goals.length === 0 ? <p className="text-[15px] text-muted">No goals yet.</p> : data.goals.map((g) => <GoalCard key={g.id} goal={g} />)}
            {canEdit && <AddGoal />}
          </Card>
        </div>
      </div>
    </>
  );
}

function Categories({ custom }: { custom: string[] }) {
  const [name, setName] = useState("");
  const add = useSaveAction(() => householdApi.addCategory(name), () => setName(""));
  const remove = useSaveAction((category: string) => householdApi.removeCategory(category));
  return (
    <Card label="Your categories" className="gap-3">
      <div className="flex flex-col gap-0.5">
        <h2 className={HEADING}>Your categories</h2>
        <p className="text-[13px] text-muted">Add your own for bills and budgets. A category in use can&apos;t be removed.</p>
      </div>
      {custom.length > 0 && (
        <ul className="flex flex-wrap gap-2">
          {custom.map((c) => (
            <li key={c} className="inline-flex min-h-11 items-center rounded-full border border-line bg-soft pl-3.5 text-sm font-semibold">
              {c}
              <button type="button" aria-label={`Remove category ${c}`} title="Remove" disabled={remove.busy} onClick={() => { if (!window.confirm(`Remove the category "${c}"?`)) return; add.reset(); remove.run(c); }} className="inline-flex size-11 items-center justify-center rounded-full text-muted hover:text-warn"><X size={16} aria-hidden /></button>
            </li>
          ))}
        </ul>
      )}
      <form className="flex flex-wrap items-end gap-2" onSubmit={(e) => { e.preventDefault(); remove.reset(); add.run(undefined); }}>
        <label className={LABEL}>New category<input required data-capitalise maxLength={50} autoComplete="off" value={name} onChange={(e) => setName(e.target.value)} className={INPUT} /></label>
        <button type="submit" disabled={add.busy} className={PRIMARY}>Add category</button>
      </form>
      {(add.error || remove.error) && <p role="alert" className="text-sm font-semibold text-warn">{add.error || remove.error}</p>}
    </Card>
  );
}

/** Budgets, recurring bills and savings goals. */
export function PlanningPage() {
  const { data, isError } = useQuery({ queryKey: ["planning"], queryFn: householdApi.planning });
  if (isError) return <p role="alert" className="text-warn">This page could not be loaded.</p>;
  if (!data) return <p role="status" className="text-muted">Loading…</p>;
  return <Content data={data} />;
}
