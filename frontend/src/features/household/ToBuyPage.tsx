import { useQuery } from "@tanstack/react-query";
import { Pencil, X } from "lucide-react";
import { useState } from "react";
import { Card } from "@/components/ui/Card";
import { PageHeader } from "@/components/ui/PageHeader";
import { Paged, usePages } from "@/components/ui/Paged";
import { money2, monthYear, qtyLabel } from "@/lib/format";
import { householdApi } from "./householdApi";
import { ItemCombobox } from "./ItemCombobox";
import type { Pantry } from "./types";
import { BUTTON, HEADING, ICON_BUTTON, INPUT, LABEL, PRIMARY } from "./ui";
import { useAccess } from "./useAccess";
import { useSaveAction } from "./useSaveAction";

/** Edits how much of a line to buy; a blank quantity clears the amount. */
function AmountForm({ line, busy, onSave, onClose }: { line: Pantry["shopping"][number]; busy: boolean; onSave: (qty: number | null, unit: string) => void; onClose: () => void }) {
  const [amount, setAmount] = useState({ qty: line.qty?.toString() ?? "", unit: line.unit ?? "" });
  return (
    <form className="flex w-full flex-wrap items-end gap-2 rounded-[10px] bg-soft p-3" onSubmit={(e) => { e.preventDefault(); onSave(amount.qty === "" ? null : Number(amount.qty), amount.unit); onClose(); }}>
      <label className={LABEL}>Qty<input autoFocus type="number" min="0" step="any" aria-label={`Quantity of ${line.name}`} value={amount.qty} onChange={(e) => setAmount({ ...amount, qty: e.target.value })} className={`${INPUT} w-24`} /></label>
      <label className={LABEL}>Unit<input maxLength={20} placeholder="kg" aria-label={`Unit of ${line.name}`} value={amount.unit} onChange={(e) => setAmount({ ...amount, unit: e.target.value })} className={`${INPUT} w-24`} /></label>
      <button type="submit" disabled={busy} className={PRIMARY}>Save</button>
      <button type="button" onClick={onClose} className={BUTTON}>Cancel</button>
    </form>
  );
}

/** The shopping list: tick an item once it is bought. */
export function ToBuyPage() {
  const { data, isError } = useQuery({ queryKey: ["pantry"], queryFn: householdApi.pantry });
  const { data: suggestions } = useQuery({ queryKey: ["to-buy-suggestions"], queryFn: householdApi.toBuySuggestions });
  const { data: known } = useQuery({ queryKey: ["known-items"], queryFn: householdApi.knownItems });
  const { data: lastMonth } = useQuery({ queryKey: ["last-month-groceries"], queryFn: householdApi.lastMonthGroceries });
  const { canEdit } = useAccess("shopping");
  const [line, setLine] = useState("");
  const [editing, setEditing] = useState<number | null>(null);
  const [added, setAdded] = useState<{ name: string } | null>(null);
  const showAdded = (name: string) => setAdded({ name: name.trim().toLowerCase() });
  const add = useSaveAction(() => householdApi.addShopping(line), () => {
    showAdded(line);
    setLine("");
  });
  const change = useSaveAction((run: () => Promise<unknown>) => run());
  const error = add.error || change.error;
  const toBuy = usePages(data?.shopping.filter((s) => !s.done) ?? [], { target: added, isTarget: (s) => s.name.toLowerCase() === added?.name });
  const bought = usePages(data?.shopping.filter((s) => s.done) ?? []);
  const lastMonthItems = usePages(suggestions ?? []);
  if (isError) return <p role="alert" className="text-warn">This page could not be loaded.</p>;
  if (!data) return <p role="status" className="text-muted">Loading…</p>;
  const row = (s: Pantry["shopping"][number]) => {
    const amount = s.qty == null ? "" : qtyLabel(s.qty, s.unit);
    return (
      <div key={s.id} className="flex flex-wrap items-center gap-x-2 border-b border-line-soft py-1 last:border-0">
        <label className="flex min-h-12 min-w-0 flex-1 cursor-pointer items-center gap-3">
          <input type="checkbox" checked={s.done} disabled={change.busy || !canEdit} onChange={(e) => { const done = e.target.checked; change.run(() => householdApi.setShoppingDone(s.id, done)); }} className="size-[22px] flex-none" />
          <span className={`min-w-0 ${s.done ? "text-muted line-through" : "font-semibold"}`}>{s.name}</span>
        </label>
        {s.done || !canEdit ? amount && <span className="font-figures text-sm text-muted">{amount}</span> : (
          <button type="button" aria-label={amount ? `Change amount of ${s.name}, now ${amount}` : `Set amount of ${s.name}`} aria-expanded={editing === s.id} onClick={() => setEditing(editing === s.id ? null : s.id)} className="inline-flex min-h-11 items-center gap-1.5 rounded-[10px] px-2.5 font-figures text-sm font-semibold text-accent-ink hover:bg-soft">{amount || "Amount"}<Pencil size={14} aria-hidden /></button>
        )}
        {canEdit && <button type="button" aria-label={`Remove ${s.name} from the list`} title="Remove" disabled={change.busy} onClick={() => { if (window.confirm(`Remove ${s.name} from the list?`)) change.run(() => householdApi.removeShopping(s.id)); }} className={ICON_BUTTON}><X size={18} aria-hidden /></button>}
        {!s.done && editing === s.id && <AmountForm line={s} busy={change.busy} onClose={() => setEditing(null)} onSave={(qty, unit) => change.run(() => householdApi.setShoppingAmount(s.id, qty, unit))} />}
      </div>
    );
  };
  return (
    <>
      <PageHeader title="To buy" note="Tick what you have bought. Used-up pantry items and last month's groceries arrive here by themselves, and grocery bills you save tick off what they include." />
      {error && <p role="alert" className="rounded-[10px] bg-warn-soft px-4 py-3 text-sm font-semibold text-warn">{error}</p>}
      <div className="grid grid-cols-1 items-start gap-5 xl:grid-cols-[minmax(0,1.3fr)_minmax(0,1fr)]">
        <Card label="To buy list" className="gap-4">
          <h2 className={HEADING}>Still to buy ({toBuy.total})</h2>
          {canEdit && <form className="flex flex-wrap items-end gap-2 rounded-[10px] bg-soft p-3" onSubmit={(e) => { e.preventDefault(); add.run(undefined); }}>
            <ItemCombobox label="Add item" value={line} items={known ?? []} onChange={setLine} onPick={(name) => { setLine(""); change.run(() => householdApi.addShopping(name).then(() => showAdded(name))); }} />
            <button type="submit" disabled={add.busy} className={PRIMARY}>Add</button>
          </form>}
          {toBuy.total === 0 && <p className="text-[15px] text-muted">Nothing to buy.</p>}
          <Paged label="Still to buy" pages={toBuy} className="flex flex-col">{toBuy.rows.map(row)}</Paged>
        </Card>
        <div className="flex min-w-0 flex-col gap-5">
          <Card label="Suggestions from last month" className="gap-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <h2 className={HEADING}>Bought last month</h2>
              {canEdit && suggestions && suggestions.length > 1 && (
                <button type="button" disabled={change.busy} onClick={() => change.run(async () => { for (const s of suggestions) await householdApi.addShopping(s.nameSi ?? s.name); })} className={BUTTON}>Add all {suggestions.length}</button>
              )}
            </div>
            <p className="text-sm text-muted">Groceries you haven&apos;t bought again this month.{lastMonth && <> You spent <strong className="font-figures text-ink">{money2(lastMonth.total)}</strong> on groceries in {monthYear(`${lastMonth.month}-01`)}.</>}</p>
            {suggestions?.length === 0 && <p className="text-[15px] text-muted">No suggestions right now.</p>}
            <Paged label="Last month" pages={lastMonthItems} className="flex flex-col">
              {lastMonthItems.rows.map((s) => (
                <div key={`${s.nameSi ?? s.name}|${s.unit ?? ""}`} className="flex items-center justify-between gap-2 border-b border-line-soft py-2 last:border-0">
                  <span className="flex min-w-0 flex-col">
                    <strong lang={s.nameSi ? "si" : "en"} className="font-semibold">{s.nameSi ?? s.name}</strong>
                    <span className="text-[13px] text-muted">{s.nameSi && `${s.name}, `}<span className="font-figures">{qtyLabel(s.qty, s.unit)}</span></span>
                  </span>
                  {canEdit && <button type="button" aria-label={`Add ${s.name} to the list`} disabled={change.busy} onClick={() => change.run(() => householdApi.addShopping(s.nameSi ?? s.name))} className={BUTTON}>Add</button>}
                </div>
              ))}
            </Paged>
          </Card>
          <Card label="Bought" className="gap-3">
            <h2 className={HEADING}>Bought ({bought.total})</h2>
            {bought.total === 0 && <p className="text-[15px] text-muted">Items you tick move here. Untick one to buy it again.</p>}
            <Paged label="Bought" pages={bought} className="flex flex-col">{bought.rows.map(row)}</Paged>
          </Card>
        </div>
      </div>
    </>
  );
}
