import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { Card } from "@/components/ui/Card";
import { HEADING, INPUT, LABEL, PRIMARY } from "@/features/household/ui";
import { useSaveAction } from "@/features/household/useSaveAction";
import { organizationApi } from "./organizationApi";
import { PART_GROUPS, PART_INFO } from "./parts";
import type { OrganizationDetails, OrganizationSettings, Part } from "./types";

const useSettings = () => useQuery({ queryKey: ["organization-settings"], queryFn: organizationApi.settings }).data;

/** The saved details with some of them changed, as they are saved together. */
const changed = ({ approvalLimit, address, phone, registrationNumber, taxNumber }: OrganizationSettings, patch: Partial<OrganizationDetails>) => ({ approvalLimit, address, phone, registrationNumber, taxNumber, ...patch });

function Outcome({ note, error }: { note: string; error: string }) {
  if (error) return <p role="alert" className="text-sm font-semibold text-warn">{error}</p>;
  return note ? <p role="status" className="text-sm font-semibold text-good">{note}</p> : null;
}

function DetailsForm({ saved }: { saved: OrganizationSettings }) {
  const [form, setForm] = useState({ address: saved.address ?? "", phone: saved.phone ?? "", registrationNumber: saved.registrationNumber ?? "", taxNumber: saved.taxNumber ?? "" });
  const [note, setNote] = useState("");
  const save = useSaveAction(() => organizationApi.saveSettings(changed(saved, form)), () => setNote("Details saved."));
  const field = (key: keyof typeof form, label: string, maxLength: number, type = "text") => (
    <label className={LABEL}>{label}<input type={type} maxLength={maxLength} value={form[key]} onChange={(e) => { setNote(""); setForm({ ...form, [key]: e.target.value }); }} className={INPUT} /></label>
  );
  return (
    <form className="flex flex-col gap-3" onSubmit={(e) => { e.preventDefault(); save.run(undefined); }}>
      {field("address", "Address", 300)}
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
        {field("phone", "Phone", 50, "tel")}
        {field("registrationNumber", "Registration number", 50)}
        {field("taxNumber", "Tax number", 50)}
      </div>
      <button type="submit" disabled={save.busy} className={`${PRIMARY} self-start`}>{save.busy ? "Saving…" : "Save details"}</button>
      <Outcome note={note} error={save.error} />
    </form>
  );
}

/** The details printed on vouchers and reports. */
export function OrganizationDetailsCard() {
  const data = useSettings();
  if (!data) return null;
  return (
    <Card label="Contact and tax details" className="gap-4">
      <div className="flex flex-col gap-1">
        <h2 className={HEADING}>Contact and tax details</h2>
        <p className="text-[15px] text-muted">Printed on vouchers and reports.</p>
      </div>
      <DetailsForm saved={data} />
    </Card>
  );
}

function ApprovalForm({ saved }: { saved: OrganizationSettings }) {
  const [limit, setLimit] = useState(saved.approvalLimit?.toString() ?? "");
  const [note, setNote] = useState("");
  const save = useSaveAction(() => organizationApi.saveSettings(changed(saved, { approvalLimit: limit.trim() === "" ? null : Number(limit) })), () => setNote("Limit saved."));
  return (
    <form className="flex flex-col gap-3" onSubmit={(e) => { e.preventDefault(); save.run(undefined); }}>
      <div className="flex flex-wrap items-end gap-2">
        <label className={`${LABEL} flex-[0_1_260px]`}>Bills above this need approval (Rs)<input type="number" min="0" step="any" placeholder="No limit" value={limit} onChange={(e) => { setNote(""); setLimit(e.target.value); }} className={INPUT} /></label>
        <button type="submit" disabled={save.busy} className={PRIMARY}>{save.busy ? "Saving…" : "Save limit"}</button>
      </div>
      <Outcome note={note} error={save.error} />
    </form>
  );
}

/** The amount above which bills wait for approval. */
export function ApprovalCard() {
  const data = useSettings();
  if (!data) return null;
  return (
    <Card label="Approval" className="gap-4">
      <div className="flex flex-col gap-1">
        <h2 className={HEADING}>Approval</h2>
        <p className="text-[15px] text-muted">You and the approvers you choose under <a href="#members" className="font-semibold text-accent-ink underline">Members</a> can approve. Your own bills never wait. Leave it empty for no limit.</p>
      </div>
      <ApprovalForm saved={data} />
    </Card>
  );
}

function FeatureRow({ part, settings, busy, onSwitch }: { part: Part; settings: OrganizationSettings; busy: boolean; onSwitch: (on: boolean) => void }) {
  const { name, note, page } = PART_INFO[part];
  const on = settings.on.includes(part);
  const outside = part in settings.outsidePlan;
  const plan = settings.outsidePlan[part];
  return (
    <div className="flex min-h-14 items-center justify-between gap-4 border-b border-line-soft py-2.5 last:border-0">
      <div className="flex min-w-0 flex-col gap-0.5">
        <label htmlFor={`part-${part}`} className="cursor-pointer text-[15px] font-semibold">{name}</label>
        <span className="text-[13px] text-muted">{note}</span>
        {outside && <span className="text-[13px] text-ink-2">{plan ? <>Included in {plan}. <a href="#settings/plan" onClick={() => window.scrollTo(0, 0)} className="font-semibold text-accent-ink underline">Change plan</a></> : "Not in any plan now."}{on && " View only until then."}</span>}
        {on && !outside && page && <a href={`#${page}`} onClick={() => window.scrollTo(0, 0)} className="self-start text-[13px] font-semibold text-accent-ink underline" aria-label={`Open ${name}`}>Open</a>}
      </div>
      <input id={`part-${part}`} type="checkbox" role="switch" checked={on} disabled={busy || (outside && !on)} onChange={() => onSwitch(!on)} className="switch flex-none" />
    </div>
  );
}

/** Lets an organization's owner turn parts on and off. */
export function FeaturesCard() {
  const data = useSettings();
  const save = useSaveAction(organizationApi.setParts);
  if (!data) return null;
  return (
    <Card label="Organization features" className="gap-4">
      <div className="flex flex-col gap-1">
        <h2 className={HEADING}>Organization features</h2>
        <p className="text-[15px] text-muted">Turn on what you need. Turning one off hides it and keeps what you entered.</p>
      </div>
      {save.error && <p role="alert" className="text-sm font-semibold text-warn">{save.error}</p>}
      {PART_GROUPS.map(({ name, parts }) => (
        <div key={name} role="group" aria-label={name} className="flex flex-col">
          <h3 className="border-b border-line pb-1.5 text-[13px] font-semibold text-muted">{name}</h3>
          {parts.filter((p) => data.built.includes(p)).map((p) => <FeatureRow key={p} part={p} settings={data} busy={save.busy} onSwitch={(on) => save.run(on ? [...data.on, p] : data.on.filter((x) => x !== p))} />)}
        </div>
      ))}
    </Card>
  );
}
