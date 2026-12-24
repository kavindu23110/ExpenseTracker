import { useQuery } from "@tanstack/react-query";
import { Check, Printer } from "lucide-react";
import { useState } from "react";
import { Badge } from "@/components/ui/Badge";
import { Card } from "@/components/ui/Card";
import { Paged, usePages } from "@/components/ui/Paged";
import { PrintSheet } from "@/features/cash/PrintSheet";
import { BUTTON, HEADING, PRIMARY } from "@/features/household/ui";
import { useSaveAction } from "@/features/household/useSaveAction";
import { useBranding } from "@/features/household/useBranding";
import { PART_INFO } from "@/features/organization/parts";
import { longDate, money2 } from "@/lib/format";
import { BuyWindow } from "./BuyWindow";
import { METHOD, PaymentStatus, bought } from "./PaymentStatus";
import { plansApi } from "./plansApi";
import type { Plan, PlanPage, PlanPayment } from "./types";

const FREE = 1;
const EVERYONE = ["Bills with history and a bin", "Budgets, statistics and export"];

function Use({ label, value, max }: { label: string; value: number; max: number | null }) {
  const percent = max ? Math.min(100, Math.round((value / max) * 100)) : value > 0 ? 100 : 0;
  return (
    <div className="flex min-w-0 flex-[1_1_180px] flex-col gap-1">
      <span className="flex justify-between gap-2 text-sm"><span className="font-semibold">{label}</span><span className={max !== null && value > max ? "text-warn" : "text-muted"}>{value} {max === null ? "(no limit)" : `of ${max}`}</span></span>
      {max !== null && <span className="h-2 overflow-hidden rounded-full bg-soft" aria-hidden><span className={`block h-full rounded-full ${value >= max ? "bg-sun" : "bg-accent"}`} style={{ width: `${percent}%` }} /></span>}
    </div>
  );
}

function PlanColumn({ plan, page, onBuy }: { plan: Plan; page: PlanPage; onBuy: () => void }) {
  const change = useSaveAction(() => plansApi.goTo(plan.id));
  const isCurrent = plan.id === page.planId;
  const paidNow = !page.isTrial && page.planId !== FREE && !page.isLate;
  const lower = plan.id < page.planId;
  const priced = plan.monthlyPrice !== null || plan.yearlyPrice !== null;
  const canPay = priced && (page.cardReady || page.bankDetails !== null);
  const ask = () => { if (window.confirm(`Move to ${plan.name} on ${longDate(page.until!)}? Nothing is deleted. What ${plan.name} leaves out can still be viewed and exported.`)) change.run(undefined); };
  return (
    <li className={`flex flex-col gap-3 rounded-xl border p-4 ${isCurrent ? "border-accent" : "border-line"}`}>
      <div className="flex items-center justify-between gap-2">
        <h3 className="text-[17px] font-bold">{plan.name}</h3>
        {isCurrent && <Badge tone="good">{page.isTrial ? "Trial" : "Your plan"}</Badge>}
        {page.nextPlanId === plan.id && <Badge tone="neutral">Starts {longDate(nextDay(page.until!))}</Badge>}
      </div>
      <p className="text-sm">
        {plan.id === FREE ? <strong>Free</strong> : priced ? <>{plan.monthlyPrice !== null && <span className="block"><strong>{money2(plan.monthlyPrice)}</strong> a month</span>}{plan.yearlyPrice !== null && <span className="block"><strong>{money2(plan.yearlyPrice)}</strong> a year</span>}</> : <span className="text-muted">No price yet</span>}
      </p>
      <ul className="flex flex-1 flex-col gap-1.5 text-sm">
        {[plan.maxMembers === null ? "Any number of members" : `Up to ${plan.maxMembers} members`, `${plan.dailyScans} scans a day`, ...EVERYONE, ...plan.parts.map((p) => PART_INFO[p].name)].map((text) => (
          <li key={text} className="flex gap-2"><Check size={16} aria-hidden className="mt-0.5 flex-none text-good" />{text}</li>
        ))}
      </ul>
      {plan.id !== FREE && !(lower && paidNow) && (canPay
        ? <button type="button" aria-label={`Pay for ${plan.name}`} onClick={onBuy} className={PRIMARY}>{isCurrent && !page.isTrial ? "Pay for more time" : page.planId < plan.id && page.planId !== FREE ? "Upgrade" : "Choose"}</button>
        : <p className="text-[13px] text-muted">Can&apos;t be bought yet.</p>)}
      {lower && paidNow && page.nextPlanId !== plan.id && <button type="button" aria-label={`Move to ${plan.name}`} disabled={change.busy} onClick={ask} className={BUTTON}>{plan.id === FREE ? "Stop at the end" : "Move down at the end"}</button>}
      {isCurrent && page.nextPlanId !== null && <button type="button" disabled={change.busy} onClick={() => change.run(undefined)} className={BUTTON}>Keep {plan.name}</button>}
      {change.error && <p role="alert" className="text-sm font-semibold text-warn">{change.error}</p>}
    </li>
  );
}

const nextDay = (iso: string) => new Date(Date.parse(`${iso}T00:00:00Z`) + 86_400_000).toISOString().slice(0, 10);

function Payments({ page }: { page: PlanPage }) {
  const pages = usePages(page.payments);
  const cancel = useSaveAction(plansApi.cancelSlip);
  const [printing, setPrinting] = useState<PlanPayment | null>(null);
  const { data: brand } = useBranding();
  if (page.payments.length === 0) return null;
  return (
    <div className="flex flex-col gap-1">
      <h3 className="text-[15px] font-bold">Payments</h3>
      <Paged label="Payments" pages={pages}>
        <ul className="flex flex-col">
          {pages.rows.map((p) => (
            <li key={p.id} className="flex flex-wrap items-center justify-between gap-3 border-b border-line-soft py-3 last:border-0">
              <span className="flex min-w-0 flex-[1_1_240px] flex-col gap-0.5">
                <span className="flex flex-wrap items-center gap-2 font-semibold">{bought(p)}, {money2(p.amount)}<PaymentStatus payment={p} /></span>
                <span className="text-sm text-muted">{METHOD[p.method]} by {p.by} on {longDate(p.createdOn.slice(0, 10))}{p.from && `. Paid for ${longDate(p.from)} to ${longDate(p.until!)}`}</span>
                {p.reason && <span className="text-sm text-warn">{p.reason}</span>}
              </span>
              <span className="flex flex-wrap gap-2">
                {p.method === "bankTransfer" && <a href={`/api/plan/slips/${p.id}`} target="_blank" rel="noreferrer" className={`${BUTTON} inline-flex items-center text-ink`}>See slip</a>}
                {p.status === "waiting" && <button type="button" disabled={cancel.busy} onClick={() => { if (window.confirm("Take this slip back?")) cancel.run(p.id); }} className={BUTTON}>Take back</button>}
                {p.status === "paid" && <button type="button" onClick={() => setPrinting(p)} className={`${BUTTON} inline-flex items-center gap-2`}><Printer size={17} aria-hidden />Receipt</button>}
              </span>
            </li>
          ))}
        </ul>
      </Paged>
      {cancel.error && <p role="alert" className="text-sm font-semibold text-warn">{cancel.error}</p>}
      {printing && (
        <PrintSheet title="Receipt" issuer={page.seller} onDone={() => setPrinting(null)}>
          <table className="w-full border-collapse"><tbody>
            {[["Receipt no.", printing.reference], ["Received from", brand?.name], ["Date", longDate((printing.decidedOn ?? printing.createdOn).slice(0, 10))], ["For", bought(printing)], ["Period", `${longDate(printing.from!)} to ${longDate(printing.until!)}`], ["Paid by", METHOD[printing.method]], ["Amount", money2(printing.amount)]].map(([label, v]) => (
              <tr key={label} className="border-b border-gray-300"><th scope="row" className="w-40 py-2 text-left font-semibold">{label}</th><td className="py-2">{v}</td></tr>
            ))}
          </tbody></table>
        </PrintSheet>
      )}
    </div>
  );
}

function status(page: PlanPage, name: string) {
  if (page.planId === FREE) return "Your bills are kept. A paid plan adds more features and members.";
  if (page.isTrial) return `You are trying ${name} until ${longDate(page.until!)}. After that the free plan applies unless you pay. Nothing is deleted.`;
  if (page.isLate) return `Paid until ${longDate(page.until!)}. Pay by ${longDate(page.worksUntil!)} to keep it.`;
  const next = page.plans.find((p) => p.id === page.nextPlanId);
  return next ? `Paid until ${longDate(page.until!)}, then ${next.name}.` : `Paid until ${longDate(page.until!)}. It does not renew by itself; we remind you before it ends.`;
}

/** Lets an organization's owner see, change and pay for its plan. */
export function PlanCard() {
  const { data: page, isError } = useQuery({ queryKey: ["plan"], queryFn: plansApi.page });
  const [buying, setBuying] = useState<Plan | null>(null);
  if (isError) return <Card label="Plan and payment"><p role="alert" className="text-sm font-semibold text-warn">Your plan could not be loaded.</p></Card>;
  if (!page) return null;
  const current = page.plans.find((p) => p.id === page.planId)!;
  const note = buying === null ? "" : page.isTrial ? `${buying.name} starts once it is paid, and the trial days you have left are added.`
    : page.planId === FREE ? `${buying.name} starts once it is paid.`
    : buying.id > page.planId ? `${buying.name} starts once it is paid. The days you have left are counted as credit and make it longer.`
    : `The time is added after ${longDate(page.until!)}.`;
  return (
    <Card label="Plan and payment" className="gap-4">
      <div className="flex flex-col gap-0.5">
        <h2 className={HEADING}>Plan &amp; payment: {current.name}</h2>
        <p className={`text-sm ${page.isLate ? "font-semibold text-warn" : "text-muted"}`}>{status(page, current.name)}</p>
      </div>
      <div className="flex flex-wrap gap-x-8 gap-y-3">
        <Use label="Members" value={page.members} max={current.maxMembers} />
        <Use label="Scans today" value={page.scansToday} max={current.dailyScans} />
      </div>
      {current.maxMembers !== null && page.members > current.maxMembers && <p className="text-sm text-muted">Everyone keeps their access. New members can join again when there are fewer than {current.maxMembers}.</p>}
      <ul className="grid grid-cols-1 gap-3 md:grid-cols-3">{page.plans.map((p) => <PlanColumn key={p.id} plan={p} page={page} onBuy={() => setBuying(p)} />)}</ul>
      <Payments page={page} />
      {buying && <BuyWindow plan={buying} page={page} note={note} onClose={() => setBuying(null)} />}
    </Card>
  );
}
