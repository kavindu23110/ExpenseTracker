import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { Badge } from "@/components/ui/Badge";
import { Card } from "@/components/ui/Card";
import { TextField } from "@/components/ui/Field";
import { PageHeader } from "@/components/ui/PageHeader";
import { Paged, usePages } from "@/components/ui/Paged";
import { ActionWindow, ReasonWindow } from "@/features/cash/ActionWindow";
import { BUTTON, HEADING, INPUT, LABEL, PRIMARY } from "@/features/household/ui";
import { useSaveAction } from "@/features/household/useSaveAction";
import { PART_INFO } from "@/features/organization/parts";
import type { Part } from "@/features/organization/types";
import { longDate, money2 } from "@/lib/format";
import { METHOD, PaymentStatus, bought } from "./PaymentStatus";
import { plansApi } from "./plansApi";
import type { AdminOrganization, AdminPage as Page, Plan } from "./types";

const FREE = 1;
const number = (text: string) => (text.trim() === "" ? null : Number(text));

function PlanWindow({ plan, onClose }: { plan: Plan; onClose: () => void }) {
  const [form, setForm] = useState({ name: plan.name, month: plan.monthlyPrice?.toString() ?? "", year: plan.yearlyPrice?.toString() ?? "", members: plan.maxMembers?.toString() ?? "", scans: String(plan.dailyScans) });
  const [parts, setParts] = useState(plan.parts);
  const set = (patch: Partial<typeof form>) => setForm({ ...form, ...patch });
  const submit = () => plansApi.savePlan(plan.id, { name: form.name, monthlyPrice: number(form.month), yearlyPrice: number(form.year), maxMembers: number(form.members), dailyScans: Number(form.scans), parts });
  return (
    <ActionWindow title={`Edit ${plan.name}`} note="Limits and features change at once for everyone on this plan. Time already paid for stays paid." action="Save plan" submit={submit} onClose={onClose}>
      <TextField id="plan-name" label="Name" required maxLength={40} value={form.name} onChange={(e) => set({ name: e.target.value })} />
      <div className="grid grid-cols-2 gap-3">
        {plan.id !== FREE && <TextField id="plan-month" label="Price for a month (Rs)" type="number" min="0.01" step="any" placeholder="Not sold" value={form.month} onChange={(e) => set({ month: e.target.value })} />}
        {plan.id !== FREE && <TextField id="plan-year" label="Price for a year (Rs)" type="number" min="0.01" step="any" placeholder="Not sold" value={form.year} onChange={(e) => set({ year: e.target.value })} />}
        <TextField id="plan-members" label="Members" type="number" min="1" step="1" placeholder="No limit" value={form.members} onChange={(e) => set({ members: e.target.value })} />
        <TextField id="plan-scans" label="Scans a day" type="number" min="0" step="1" required value={form.scans} onChange={(e) => set({ scans: e.target.value })} />
      </div>
      <fieldset className="grid grid-cols-1 gap-x-4 sm:grid-cols-2">
        <legend className="pb-1 text-[13px] font-semibold text-ink-2">Features</legend>
        {(Object.keys(PART_INFO) as Part[]).map((p) => (
          <label key={p} className="flex min-h-10 items-center gap-2 text-sm"><input type="checkbox" checked={parts.includes(p)} onChange={(e) => setParts(e.target.checked ? [...parts, p] : parts.filter((x) => x !== p))} className="size-4" />{PART_INFO[p].name}</label>
        ))}
      </fieldset>
    </ActionWindow>
  );
}

function PaymentsCard({ rows }: { rows: Page["payments"] }) {
  const pages = usePages(rows);
  const approve = useSaveAction(plansApi.approve);
  const [refusing, setRefusing] = useState<Page["payments"][number] | null>(null);
  return (
    <Card label="Payments for plans" className="gap-2">
      <h2 className={HEADING}>Payments</h2>
      {rows.length === 0 && <p className="text-[15px] text-muted">No payments yet.</p>}
      {approve.error && <p role="alert" className="text-sm font-semibold text-warn">{approve.error}</p>}
      <Paged label="Payments for plans" pages={pages}>
        <ul className="flex flex-col">
          {pages.rows.map((row) => {
            const { organization, payment: p } = row;
            return (
              <li key={p.id} className="flex flex-wrap items-center justify-between gap-3 border-b border-line-soft py-3 last:border-0">
                <span className="flex min-w-0 flex-[1_1_240px] flex-col gap-0.5">
                  <span className="flex flex-wrap items-center gap-2 font-semibold">{organization}<PaymentStatus payment={p} /></span>
                  <span className="text-sm">{bought(p)}, {money2(p.amount)}</span>
                  <span className="text-sm text-muted">{METHOD[p.method]} on {longDate(p.createdOn.slice(0, 10))}, reference {p.method === "bankTransfer" ? row.transferReference : p.reference}</span>
                  {p.reason && <span className="text-sm text-muted">Reason: {p.reason}</span>}
                </span>
                <span className="flex flex-wrap gap-2">
                  {p.method === "bankTransfer" && <a href={`/api/admin/payments/${p.id}/slip`} target="_blank" rel="noreferrer" className={`${BUTTON} inline-flex items-center text-ink`}>See slip</a>}
                  {p.status === "waiting" && <button type="button" aria-label={`Refuse the slip from ${organization}`} onClick={() => setRefusing(row)} className={BUTTON}>Refuse</button>}
                  {p.status === "waiting" && <button type="button" aria-label={`Approve the slip from ${organization}`} disabled={approve.busy} onClick={() => { if (window.confirm(`Did ${money2(p.amount)} from ${organization} arrive in your bank account?`)) approve.run(p.id); }} className={PRIMARY}>Approve</button>}
                </span>
              </li>
            );
          })}
        </ul>
      </Paged>
      {refusing && <ReasonWindow title={`Refuse the slip from ${refusing.organization}`} note="They see this reason." action="Refuse" submit={(reason) => plansApi.refuse(refusing.payment.id, reason)} onClose={() => setRefusing(null)} />}
    </Card>
  );
}

function OrganizationsCard({ rows }: { rows: AdminOrganization[] }) {
  const pages = usePages(rows);
  return (
    <Card label="Organizations" className="gap-2">
      <h2 className={HEADING}>Organizations</h2>
      <p className="text-[13px] text-muted">You see their plan and use, never their bills.</p>
      {rows.length === 0 && <p className="text-[15px] text-muted">No organization has registered yet.</p>}
      <Paged label="Organizations" pages={pages}>
        <ul className="flex flex-col">
          {pages.rows.map((o) => (
            <li key={o.id} className="flex flex-wrap items-center justify-between gap-x-4 gap-y-1 border-b border-line-soft py-3 last:border-0">
              <span className="flex min-w-0 flex-wrap items-center gap-2 font-semibold"><span className="min-w-0 break-words">{o.name}</span><Badge tone={o.isLate ? "bad" : "neutral"}>{o.plan}{o.isTrial ? " trial" : o.isLate ? ", payment late" : ""}</Badge></span>
              <span className="text-sm text-muted">{o.until && `Until ${longDate(o.until)}. `}{o.members !== null && `${o.members} ${o.members === 1 ? "member" : "members"}, `}{o.scansToday} {o.scansToday === 1 ? "scan" : "scans"} today</span>
            </li>
          ))}
        </ul>
      </Paged>
    </Card>
  );
}

function BankDetailsForm({ saved }: { saved: string }) {
  const [text, setText] = useState(saved);
  const [note, setNote] = useState("");
  const save = useSaveAction(() => plansApi.saveBankDetails(text), () => setNote("Bank details saved."));
  return (
    <form className="flex flex-col gap-3" onSubmit={(e) => { e.preventDefault(); save.run(undefined); }}>
      <label className={LABEL}>Bank details<textarea rows={4} maxLength={500} placeholder={"Bank and branch\nAccount name\nAccount number"} value={text} onChange={(e) => { setNote(""); setText(e.target.value); }} className={`${INPUT} py-2`} /></label>
      <p className="text-[13px] text-muted">Shown to organizations that pay by bank transfer. Leave it empty to stop transfers.</p>
      <button type="submit" disabled={save.busy} className={`${PRIMARY} self-start`}>Save bank details</button>
      {note && <p role="status" className="text-sm font-semibold text-good">{note}</p>}
      {save.error && <p role="alert" className="text-sm font-semibold text-warn">{save.error}</p>}
    </form>
  );
}

/** Lets the owner of the app set plans and prices, approve slips and see each organization's plan. */
export function AdminPage() {
  const { data, isError } = useQuery({ queryKey: ["app-admin"], queryFn: plansApi.admin });
  const [editing, setEditing] = useState<Plan | null>(null);
  return (
    <>
      <PageHeader title="App administration" note="Plans, payments and the organizations registered here. Only you can open this page." />
      {isError && <p role="alert" className="text-sm font-semibold text-warn">This page could not be loaded.</p>}
      {!data && !isError && <p role="status" className="text-sm text-muted">Loading…</p>}
      {data && (
        <>
          <PaymentsCard rows={data.payments} />
          <div className="grid grid-cols-1 items-start gap-5 xl:grid-cols-2">
            <Card label="Plans and prices" className="gap-2">
              <h2 className={HEADING}>Plans and prices</h2>
              <ul className="flex flex-col">
                {data.plans.map((p) => (
                  <li key={p.id} className="flex flex-wrap items-center justify-between gap-3 border-b border-line-soft py-3 last:border-0">
                    <span className="flex min-w-0 flex-[1_1_220px] flex-col gap-0.5">
                      <span className="font-semibold">{p.name}</span>
                      <span className="text-sm">{p.id === FREE ? "Free" : [p.monthlyPrice !== null && `${money2(p.monthlyPrice)} a month`, p.yearlyPrice !== null && `${money2(p.yearlyPrice)} a year`].filter(Boolean).join(", ") || <span className="text-warn">No price yet, so nobody can buy it</span>}</span>
                      <span className="text-sm text-muted">{p.maxMembers === null ? "Any number of members" : `Up to ${p.maxMembers} members`}, {p.dailyScans} scans a day, {p.parts.length} {p.parts.length === 1 ? "feature" : "features"}</span>
                    </span>
                    <button type="button" aria-label={`Edit ${p.name}`} onClick={() => setEditing(p)} className={BUTTON}>Edit</button>
                  </li>
                ))}
              </ul>
            </Card>
            <Card label="Ways to pay" className="gap-3">
              <h2 className={HEADING}>Ways to pay</h2>
              <p className="text-sm">Card: {data.cardReady ? <strong className="text-good">ready</strong> : <><strong>not set up.</strong> <span className="text-muted">It needs a PayHere account, with its keys in the server&apos;s settings.</span></>}</p>
              <BankDetailsForm saved={data.bankDetails ?? ""} />
            </Card>
          </div>
          <OrganizationsCard rows={data.organizations} />
        </>
      )}
      {editing && <PlanWindow plan={editing} onClose={() => setEditing(null)} />}
    </>
  );
}
