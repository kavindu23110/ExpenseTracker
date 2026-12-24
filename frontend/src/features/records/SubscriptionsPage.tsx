import { useQuery } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { useState } from "react";
import { Badge } from "@/components/ui/Badge";
import { Card } from "@/components/ui/Card";
import { SelectField, TextField } from "@/components/ui/Field";
import { PageHeader } from "@/components/ui/PageHeader";
import { ActionWindow } from "@/features/cash/ActionWindow";
import { AmountField } from "@/features/cash/BoxWindows";
import { householdApi } from "@/features/household/householdApi";
import { BUTTON, HEADING, PRIMARY } from "@/features/household/ui";
import { useAccess } from "@/features/household/useAccess";
import { useSaveAction } from "@/features/household/useSaveAction";
import { useOrganization } from "@/features/organization/useOrganization";
import { api } from "@/lib/api";
import { localToday, longDate, money2 } from "@/lib/format";
import { NO_FILTERS } from "@/lib/types";
import { AttachmentList } from "./AttachmentList";
import { recordsApi } from "./recordsApi";
import type { RenewalCycle, SaveSubscription, Subscription, SubscriptionPage } from "./types";

const CYCLES: Record<RenewalCycle, string> = { monthly: "Every month", quarterly: "Every 3 months", yearly: "Every year" };
const PER: Record<RenewalCycle, string> = { monthly: "a month", quarterly: "every 3 months", yearly: "a year" };
const NEW: SaveSubscription = { name: "", supplier: "", category: "Other", cost: 0, currency: null, rate: null, cycle: "monthly", renewsOn: "", noticeDays: null, responsible: null, users: null, note: null, chargedAutomatically: false };
const number = (text: string) => (text.trim() === "" ? null : Number(text));
const amount = (n: number, currency: string | null) => (currency ? `${currency} ${n.toLocaleString("en-US", { minimumFractionDigits: 2 })}` : money2(n));

/** The next time a day of the month comes up, today included. */
function nextDay(day: number) {
  const today = localToday();
  const [y, m] = today.split("-").map(Number);
  const on = (month: number) => new Date(Date.UTC(y, month, Math.min(day, new Date(Date.UTC(y, month + 1, 0)).getUTCDate()))).toISOString().slice(0, 10);
  return on(m - 1) >= today ? on(m - 1) : on(m);
}

function SubscriptionWindow({ id, start, onClose }: { id?: number; start: SaveSubscription; onClose: () => void }) {
  const [form, setForm] = useState(start);
  const [cost, setCost] = useState(start.cost ? String(start.cost) : "");
  const { has } = useOrganization();
  const { data: dashboard } = useQuery({ queryKey: ["dashboard", NO_FILTERS], queryFn: () => api.dashboard(NO_FILTERS) });
  const { data: members } = useQuery({ queryKey: ["members"], queryFn: householdApi.members });
  const set = (patch: Partial<SaveSubscription>) => setForm({ ...form, ...patch });
  const saved = { ...form, cost: Number(cost), supplier: form.supplier || form.name };
  const adds = form.chargedAutomatically ? "a paid bill" : has("supplierBills") ? "a bill to pay" : "a bill";
  return (
    <ActionWindow title={id ? `Edit ${start.name}` : "New subscription"} note={`Each renewal adds ${adds} to your expenses.`} action={id ? "Save subscription" : "Add subscription"} submit={() => (id ? recordsApi.changeSubscription(id, saved) : recordsApi.addSubscription(saved))} onClose={onClose}>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <TextField id="sub-name" label="Service" required autoFocus data-capitalise maxLength={100} autoComplete="off" placeholder="Office Internet" value={form.name} onChange={(e) => set({ name: e.target.value })} />
        <TextField id="sub-supplier" label="Provider" data-capitalise maxLength={200} autoComplete="off" placeholder="Same as the service" list="sub-shops" value={form.supplier} onChange={(e) => set({ supplier: e.target.value })} />
        <datalist id="sub-shops">{dashboard?.shops.map((s) => <option key={s} value={s} />)}</datalist>
        <AmountField id="sub-cost" label={`Cost of one renewal (${form.currency || "Rs"})`} value={cost} onChange={setCost} />
        <SelectField id="sub-cycle" label="Renews" value={form.cycle} onChange={(c) => set({ cycle: c as RenewalCycle })} options={Object.entries(CYCLES).map(([value, label]) => ({ value, label }))} />
        <TextField id="sub-renews" label="Next renewal" type="date" required value={form.renewsOn} onChange={(e) => set({ renewsOn: e.target.value })} />
        <TextField id="sub-notice" label="Cancel how many days before?" type="number" min="0" max="365" step="1" placeholder="Not recorded" value={form.noticeDays ?? ""} onChange={(e) => set({ noticeDays: number(e.target.value) })} />
        <SelectField id="sub-category" label="Category" value={form.category} onChange={(category) => set({ category })} options={(dashboard?.allCategories ?? [form.category]).map((c) => ({ value: c, label: c }))} />
        <SelectField id="sub-member" label="Looked after by" value={form.responsible ?? ""} onChange={(v) => set({ responsible: v || null })} options={[{ value: "", label: "Nobody" }, ...(members ?? []).map((m) => ({ value: m.name, label: m.name }))]} />
        <TextField id="sub-users" label="Number of users" type="number" min="1" step="1" value={form.users ?? ""} onChange={(e) => set({ users: number(e.target.value) })} />
        <TextField id="sub-currency" label="Other currency (optional)" placeholder="USD" maxLength={3} autoComplete="off" value={form.currency ?? ""} onChange={(e) => set(e.target.value ? { currency: e.target.value.toUpperCase() } : { currency: null, rate: null })} />
        {form.currency && <AmountField id="sub-rate" label={`Rupees for 1 ${form.currency}`} min="0.000001" value={form.rate?.toString() ?? ""} onChange={(v) => set({ rate: number(v) })} />}
      </div>
      <TextField id="sub-note" label="Note (optional)" maxLength={500} autoComplete="off" value={form.note ?? ""} onChange={(e) => set({ note: e.target.value || null })} />
      <label className="flex min-h-11 items-center gap-3 text-sm"><input type="checkbox" className="size-5 flex-none" checked={form.chargedAutomatically} onChange={(e) => set({ chargedAutomatically: e.target.checked })} />Charged to the bank or card automatically</label>
    </ActionWindow>
  );
}

function SubscriptionRow({ sub: s, canEdit, onEdit }: { sub: Subscription; canEdit: boolean; onEdit: () => void }) {
  const act = useSaveAction((action: () => Promise<unknown>) => action());
  const today = localToday();
  // Bills come newest first, so the one after is the one before.
  const rise = s.bills.length > 1 ? s.bills[0].amount - s.bills[1].amount : 0;
  return (
    <li className="flex flex-col gap-2 border-b border-line-soft py-4 last:border-0">
      <div className="flex flex-wrap items-start justify-between gap-x-4 gap-y-1">
        <span className="flex min-w-0 flex-col gap-0.5">
          <span className="flex flex-wrap items-center gap-2 font-semibold break-words">{s.name}{s.cancelledOn && <Badge tone="neutral">Cancelled</Badge>}{!s.cancelledOn && s.cancelBy && s.cancelBy < today && <Badge tone="neutral">Too late to cancel</Badge>}</span>
          <span className="text-sm text-muted">{[s.supplier !== s.name && s.supplier, s.category, s.users && `${s.users} ${s.users === 1 ? "user" : "users"}`, s.responsible && `looked after by ${s.responsible}`].filter(Boolean).join(", ")}</span>
        </span>
        <span className="font-figures font-semibold">{amount(s.cost, s.currency)} <span className="text-sm font-normal text-muted">{PER[s.cycle]}</span></span>
      </div>
      <p className="text-sm">{s.cancelledOn ? `Cancelled ${longDate(s.cancelledOn)}` : `Renews ${longDate(s.renewsOn)}`}{!s.cancelledOn && s.cancelBy && s.cancelBy >= today && `, cancel by ${longDate(s.cancelBy)}`}</p>
      {rise !== 0 && <p className={`text-sm font-semibold ${rise > 0 ? "text-warn" : "text-good"}`}>The last renewal cost {money2(Math.abs(rise))} {rise > 0 ? "more" : "less"} than the one before.</p>}
      {s.note && <p className="text-sm break-words text-ink-2">{s.note}</p>}
      {(s.bills.length > 0 || s.files.length > 0 || canEdit) && (
        <details className="text-sm">
          <summary className="cursor-pointer py-3 font-semibold">Bills ({s.bills.length}) and files ({s.files.length})</summary>
          <ul className="flex flex-col pb-2">{s.bills.map((b) => <li key={b.id} className="flex justify-between gap-3 border-b border-line-soft py-1.5 last:border-0"><span>{longDate(b.date)}</span><span className="font-figures">{money2(b.amount)}</span></li>)}</ul>
          <AttachmentList kind="subscriptions" id={s.id} files={s.files} canEdit={canEdit} />
        </details>
      )}
      {canEdit && (
        <div className="flex flex-wrap gap-2">
          <button type="button" aria-label={`Edit ${s.name}`} onClick={onEdit} className={BUTTON}>Edit</button>
          {s.cancelledOn
            ? <button type="button" aria-label={`Start ${s.name} again`} disabled={act.busy} onClick={() => act.run(() => recordsApi.resumeSubscription(s.id))} className={BUTTON}>Start again</button>
            : <button type="button" aria-label={`Mark ${s.name} as cancelled`} disabled={act.busy} onClick={() => { if (window.confirm(`Mark ${s.name} as cancelled? No more bills are added. Cancel it with ${s.supplier} yourself.`)) act.run(() => recordsApi.cancelSubscription(s.id)); }} className={BUTTON}>Mark as cancelled</button>}
          {s.bills.length === 0 && <button type="button" aria-label={`Delete ${s.name}`} disabled={act.busy} onClick={() => { if (window.confirm(`Delete ${s.name}?`)) act.run(() => recordsApi.removeSubscription(s.id)); }} className={BUTTON}>Delete</button>}
        </div>
      )}
      {act.error && <p role="alert" className="text-sm font-semibold text-warn">{act.error}</p>}
    </li>
  );
}

function Suggestions({ items, onAdd }: { items: SubscriptionPage["suggestions"]; onAdd: (s: SaveSubscription) => void }) {
  if (items.length === 0) return null;
  return (
    <Card label="Possible subscriptions" className="gap-2">
      <h2 className={HEADING}>Looks like a subscription</h2>
      <p className="text-[13px] text-muted">These shops charged about the same once a month.</p>
      <ul className="flex flex-col">
        {items.map((s) => (
          <li key={s.merchant} className="flex flex-wrap items-center justify-between gap-2 border-b border-line-soft py-2 text-sm last:border-0">
            <span><strong>{s.merchant}</strong>, {money2(s.amount)} around day {s.dayOfMonth}, {s.months} months</span>
            <button type="button" aria-label={`Track ${s.merchant}`} onClick={() => onAdd({ ...NEW, name: s.merchant, supplier: s.merchant, cost: s.amount, category: s.category, renewsOn: nextDay(s.dayOfMonth) })} className={BUTTON}>Track it</button>
          </li>
        ))}
      </ul>
    </Card>
  );
}

/** The services the organization pays for, what they cost and when they renew. */
export function SubscriptionsPage() {
  const { data, isError } = useQuery({ queryKey: ["subscriptions"], queryFn: recordsApi.subscriptions });
  const { canEdit } = useAccess("expenses");
  const [editing, setEditing] = useState<{ id?: number; start: SaveSubscription } | null>(null);
  return (
    <>
      <PageHeader title="Subscriptions" note="Software, internet, phones and other services you pay for again and again.">
        {canEdit && <button type="button" onClick={() => setEditing({ start: NEW })} className={`${PRIMARY} inline-flex items-center gap-2`}><Plus size={18} aria-hidden />New subscription</button>}
      </PageHeader>
      {isError && <p role="alert" className="text-sm font-semibold text-warn">The subscriptions could not be loaded.</p>}
      {data && (
        <Card label="Subscriptions" className="gap-1">
          {data.subscriptions.length > 0 && <p className="flex flex-wrap items-baseline gap-x-6 gap-y-1"><span><strong className="font-figures text-[28px] leading-tight">{money2(data.monthlyCost)}</strong> <span className="text-sm text-muted">a month</span></span><span className="text-sm text-muted">{money2(data.yearlyCost)} a year</span></p>}
          {data.subscriptions.length === 0 && <p className="text-[15px] text-muted">No subscriptions yet.</p>}
          <ul className="flex flex-col">{data.subscriptions.map((s) => <SubscriptionRow key={s.id} sub={s} canEdit={canEdit} onEdit={() => setEditing({ id: s.id, start: s })} />)}</ul>
        </Card>
      )}
      {data && canEdit && <Suggestions items={data.suggestions} onAdd={(start) => setEditing({ start })} />}
      {editing && <SubscriptionWindow id={editing.id} start={editing.start} onClose={() => setEditing(null)} />}
    </>
  );
}
