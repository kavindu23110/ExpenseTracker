import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { Card } from "@/components/ui/Card";
import { HEADING, INPUT, LABEL, PRIMARY } from "@/features/household/ui";
import { useSaveAction } from "@/features/household/useSaveAction";
import { recordsApi } from "./recordsApi";
import type { Account, AccountKind } from "./types";

const KINDS: Record<AccountKind, string> = {
  bank: "Bank or card", pettyCash: "Petty cash", owedToMembers: "Owed to members", owedToSuppliers: "Owed to suppliers",
  tax: "Tax", advances: "Advances", cashDifferences: "Cash differences", notRecorded: "Paid from not recorded",
};
const nameOf = (a: Account) => a.category ?? KINDS[a.kind!];

function Codes({ saved }: { saved: Account[] }) {
  const [codes, setCodes] = useState(() => Object.fromEntries(saved.map((a) => [nameOf(a) + a.kind, a.code ?? ""])));
  const [note, setNote] = useState("");
  const save = useSaveAction(() => recordsApi.saveAccounts(saved.map((a) => ({ ...a, code: codes[nameOf(a) + a.kind] || null }))), () => setNote("Codes saved."));
  const field = (a: Account) => {
    const key = nameOf(a) + a.kind;
    return <label key={key} className={LABEL}>{nameOf(a)}<input maxLength={30} autoComplete="off" value={codes[key]} onChange={(e) => { setNote(""); setCodes({ ...codes, [key]: e.target.value }); }} className={INPUT} /></label>;
  };
  return (
    <form className="flex flex-col gap-4" onSubmit={(e) => { e.preventDefault(); save.run(undefined); }}>
      <fieldset className="grid grid-cols-2 gap-3 sm:grid-cols-3"><legend className="pb-2 text-sm font-bold">Categories</legend>{saved.filter((a) => a.category).map(field)}</fieldset>
      <fieldset className="grid grid-cols-2 gap-3 sm:grid-cols-3"><legend className="pb-2 text-sm font-bold">Other accounts</legend>{saved.filter((a) => a.kind).map(field)}</fieldset>
      <button type="submit" disabled={save.busy} className={`${PRIMARY} self-start`}>{save.busy ? "Saving…" : "Save codes"}</button>
      {note && <p role="status" className="text-sm font-semibold text-good">{note}</p>}
      {save.error && <p role="alert" className="text-sm font-semibold text-warn">{save.error}</p>}
    </form>
  );
}

/** The codes used by the accounting software, for the accounting file. */
export function AccountCodesCard() {
  const { data } = useQuery({ queryKey: ["accounts"], queryFn: recordsApi.accounts });
  if (!data) return null;
  return (
    <Card label="Account codes" className="gap-3">
      <h2 className={HEADING}>Account codes</h2>
      <p className="text-[13px] text-muted">Use the codes from your accounting software. They go into the accounting file under Reports.</p>
      <Codes saved={data} />
    </Card>
  );
}
