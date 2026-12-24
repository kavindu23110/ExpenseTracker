import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { Badge } from "@/components/ui/Badge";
import { Card } from "@/components/ui/Card";
import { PageHeader } from "@/components/ui/PageHeader";
import { Paged, usePages } from "@/components/ui/Paged";
import { AccessCard } from "./AccessCard";
import { Avatar } from "./Avatar";
import { householdApi } from "./householdApi";
import { JoinCard } from "./JoinCard";
import type { Member } from "./types";
import { BUTTON, HEADING, INPUT, LABEL, PRIMARY } from "./ui";
import { VIEW, has, useAccess } from "./useAccess";
import { useSaveAction } from "./useSaveAction";

function WhatsAppLink({ member }: { member: Member }) {
  const [number, setNumber] = useState(member.whatsAppNumber ?? "");
  const queryClient = useQueryClient();
  const save = useSaveAction(() => householdApi.linkWhatsApp(member.id, number), () => queryClient.invalidateQueries({ queryKey: ["members"] }));
  return (
    <form className="flex flex-wrap items-end gap-2" onSubmit={(e) => { e.preventDefault(); save.run(undefined); }}>
      <label className={LABEL}>{member.name}&apos;s WhatsApp number<input inputMode="tel" autoComplete="off" placeholder="94771234567" value={number} onChange={(e) => setNumber(e.target.value)} className={INPUT} /></label>
      <button type="submit" disabled={save.busy} className={BUTTON}>Save number</button>
      {save.error && <p role="alert" className="w-full text-sm font-semibold text-warn">{save.error}</p>}
    </form>
  );
}

function BalancesCard() {
  const { canEdit } = useAccess("expenses");
  const { data } = useQuery({ queryKey: ["balances"], queryFn: householdApi.balances });
  const { data: people } = useQuery({ queryKey: ["members"], queryFn: householdApi.members });
  const [form, setForm] = useState({ from: "", to: "", amount: "" });
  const add = useSaveAction(() => householdApi.addSettlement(form.from, form.to, Number(form.amount)), () => setForm({ from: "", to: "", amount: "" }));
  const remove = useSaveAction((id: number) => householdApi.removeSettlement(id));
  const settle = useSaveAction((p: { from: string; to: string; amount: number }) => householdApi.addSettlement(p.from, p.to, p.amount));
  const pages = usePages(data?.settlements ?? []);
  if (!data) return null;
  const names = data.members.map((m) => m.member);
  return (
    <Card label="Balances" className="gap-3">
      <div className="flex flex-col gap-0.5">
        <h2 className={HEADING}>Who owes whom</h2>
        <p className="text-[13px] text-muted">Bills with a &quot;paid by&quot; member are shared equally by everyone. Record a payment here when someone pays another back.</p>
      </div>
      {data.members.map((m) => (
        <div key={m.member} className="flex flex-wrap items-center justify-between gap-2 border-b border-line-soft pb-3 text-sm">
          <span className="flex items-center gap-3 text-[15px]"><Avatar name={m.member} photo={people?.find((p) => p.name === m.member)?.photo} /><strong className="font-semibold">{m.member}</strong></span>
          <span>Paid Rs {m.paid.toLocaleString()} · share Rs {m.share.toLocaleString()} · <strong className={m.balance < 0 ? "text-warn" : ""}>{m.balance >= 0 ? `is owed Rs ${m.balance.toLocaleString()}` : `owes Rs ${(-m.balance).toLocaleString()}`}</strong></span>
        </div>
      ))}
      {data.payments.length > 0 && (
        <div className="flex flex-col gap-1.5 text-sm">
          <h3 className="text-[15px] font-bold">To settle up</h3>
          {data.payments.map((p) => (
            <div key={`${p.from}-${p.to}`} className="flex flex-wrap items-center justify-between gap-2">
              <span>{p.from} pays {p.to} Rs {p.amount.toLocaleString()}</span>
              {canEdit && <button type="button" disabled={settle.busy} onClick={() => { if (window.confirm(`Record that ${p.from} paid ${p.to} Rs ${p.amount}?`)) settle.run(p); }} className={BUTTON}>Mark paid</button>}
            </div>
          ))}
        </div>
      )}
      {canEdit && <form className="flex flex-wrap items-end gap-2" onSubmit={(e) => { e.preventDefault(); add.run(undefined); }}>
        <label className={LABEL}>From<select required value={form.from} onChange={(e) => setForm({ ...form, from: e.target.value })} className={INPUT}><option value="">Choose</option>{names.map((n) => <option key={n}>{n}</option>)}</select></label>
        <label className={LABEL}>To<select required value={form.to} onChange={(e) => setForm({ ...form, to: e.target.value })} className={INPUT}><option value="">Choose</option>{names.map((n) => <option key={n}>{n}</option>)}</select></label>
        <label className={LABEL}>Amount<input required type="number" min="0.01" step="any" value={form.amount} onChange={(e) => setForm({ ...form, amount: e.target.value })} className={`${INPUT} w-28`} /></label>
        <button type="submit" disabled={add.busy} className={PRIMARY}>Record payment</button>
      </form>}
      {data.settlements.length > 0 && (
        <div className="flex flex-col gap-1.5 text-sm">
          <h3 className="text-[15px] font-bold">Recorded payments</h3>
          <Paged label="Recorded payments" pages={pages} className="flex flex-col gap-1.5">
          {pages.rows.map((s) => (
            <div key={s.id} className="flex flex-wrap items-center justify-between gap-2 text-muted">
              <span>{s.date}: {s.from} paid {s.to} Rs {s.amount.toLocaleString()}</span>
              {canEdit && <button type="button" aria-label={`Delete payment from ${s.from} to ${s.to}`} disabled={remove.busy} onClick={() => { if (window.confirm("Delete this payment?")) remove.run(s.id); }} className={BUTTON}>Delete</button>}
            </div>
          ))}
          </Paged>
        </div>
      )}
      {(add.error || remove.error || settle.error) && <p role="alert" className="text-sm font-semibold text-warn">{add.error || remove.error || settle.error}</p>}
    </Card>
  );
}

/** Who shares this app; the owner adds and removes members. */
export function MembersPage({ user }: { user: Member }) {
  const { data } = useQuery({ queryKey: ["members"], queryFn: householdApi.members });
  const [form, setForm] = useState({ name: "", password: "" });
  const add = useSaveAction(() => householdApi.addMember(form.name, form.password), () => setForm({ name: "", password: "" }));
  const remove = useSaveAction((id: number) => householdApi.removeMember(id));
  return (
    <>
      <PageHeader title="Members" note="Everyone shares the same bills, budgets and lists. The owner decides who can see and change them." />
      <div className="grid grid-cols-1 items-start gap-5 xl:grid-cols-2">
      <Card label="Members" className="gap-3">
        <h2 className={HEADING}>Everyone here</h2>
        {data?.map((m) => (
          <div key={m.id} className="flex items-center justify-between gap-2 border-b border-line-soft pb-3 text-sm">
            <span className="flex items-center gap-3 text-[15px]"><Avatar name={m.name} photo={m.photo} /><strong className="font-semibold">{m.name}</strong>{m.isOwner && <Badge tone="neutral">Owner</Badge>}</span>
            {user.isOwner && !m.isOwner && <button type="button" disabled={remove.busy} onClick={() => { if (window.confirm(`Remove ${m.name} from the organization?`)) remove.run(m.id); }} className={BUTTON}>Remove</button>}
          </div>
        ))}
        {user.isOwner && data?.map((m) => <WhatsAppLink key={`${m.id}|${m.whatsAppNumber}`} member={m} />)}
        {user.isOwner && (
          <form className="flex flex-wrap items-end gap-2" onSubmit={(e) => { e.preventDefault(); add.run(undefined); }}>
            <label className={LABEL}>Name<input required data-capitalise autoComplete="off" value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} className={INPUT} /></label>
            <label className={LABEL}>Password<input required type="password" minLength={8} autoComplete="new-password" value={form.password} onChange={(e) => setForm({ ...form, password: e.target.value })} className={INPUT} /></label>
            <button type="submit" disabled={add.busy} className={PRIMARY}>Add member</button>
          </form>
        )}
        {(add.error || remove.error) && <p role="alert" className="text-sm font-semibold text-warn">{add.error || remove.error}</p>}
      </Card>
      <div className="flex min-w-0 flex-col gap-5">
        {user.isOwner && <AccessCard />}
        {user.isOwner && <JoinCard />}
        {user.access.expenses >= VIEW && has(user, "whoOwesWhom") && <BalancesCard />}
      </div>
      </div>
    </>
  );
}
