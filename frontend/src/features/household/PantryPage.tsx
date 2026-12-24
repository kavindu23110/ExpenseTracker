import { useQuery } from "@tanstack/react-query";
import { Check, Minus, Plus, SlidersHorizontal } from "lucide-react";
import { useState } from "react";
import { Badge } from "@/components/ui/Badge";
import { Card } from "@/components/ui/Card";
import { PageHeader } from "@/components/ui/PageHeader";
import { Paged, usePages } from "@/components/ui/Paged";
import { householdApi } from "./householdApi";
import { BUTTON, HEADING, ICON_BUTTON, INPUT, LABEL, PRIMARY } from "./ui";
import { useAccess } from "./useAccess";
import { useSaveAction } from "./useSaveAction";

function QtyEditor({ name, qty, unit, busy, onSave }: { name: string; qty: number; unit: string | null; busy: boolean; onSave: (qty: number) => void }) {
  const [value, setValue] = useState(String(qty));
  const changed = value.trim() !== "" && Number(value) !== qty;
  return (
    <form className="flex items-center gap-1.5" onSubmit={(e) => { e.preventDefault(); if (changed) onSave(Number(value)); }}>
      <input required type="number" min="0" step="any" aria-label={`Quantity of ${name}`} value={value} onChange={(e) => setValue(e.target.value)} className={`${INPUT} no-spin w-[72px] px-1! text-center font-figures`} />
      <span className="truncate font-figures text-sm text-muted sm:w-8">{unit}</span>
      {changed && <button type="submit" disabled={busy} aria-label={`Save quantity of ${name}`} className={`${PRIMARY} basis-auto!`}>Save</button>}
    </form>
  );
}

type PantryRow = { id: number; name: string; expiry: string | null; location: string | null; lowAt: number | null };

function DetailsEditor({ item, busy, onSave, onDelete, onClose }: { item: PantryRow; busy: boolean; onSave: (expiry: string, location: string, lowAt: number | null) => void; onDelete: () => void; onClose: () => void }) {
  const [form, setForm] = useState({ expiry: item.expiry ?? "", location: item.location ?? "", lowAt: item.lowAt == null ? "" : String(item.lowAt) });
  return (
    <form className="order-2 flex w-full flex-wrap items-end gap-2 rounded-[10px] bg-soft p-3" onSubmit={(e) => { e.preventDefault(); onSave(form.expiry, form.location, form.lowAt === "" ? null : Number(form.lowAt)); onClose(); }}>
      <label className={LABEL}>Expires<input type="date" value={form.expiry} onChange={(e) => setForm({ ...form, expiry: e.target.value })} className={INPUT} /></label>
      <label className={LABEL}>Kept in<input data-capitalise list="pantry-places" maxLength={40} placeholder="Fridge" value={form.location} onChange={(e) => setForm({ ...form, location: e.target.value })} className={`${INPUT} w-32`} /></label>
      <label className={LABEL}>Buy again at<input type="number" min="0" step="any" placeholder="1" value={form.lowAt} onChange={(e) => setForm({ ...form, lowAt: e.target.value })} className={`${INPUT} w-24`} /></label>
      <button type="submit" disabled={busy} className={PRIMARY}>Save</button>
      <button type="button" onClick={onClose} className={BUTTON}>Cancel</button>
      <button type="button" aria-label={`Delete ${item.name}`} disabled={busy} onClick={onDelete} className={`${BUTTON} text-warn sm:ml-auto`}>Delete item</button>
    </form>
  );
}

/** What is at home; grocery bills fill the pantry automatically. */
export function PantryPage() {
  const { data, isError } = useQuery({ queryKey: ["pantry"], queryFn: householdApi.pantry });
  const { canEdit } = useAccess("shopping");
  const [item, setItem] = useState({ name: "", qty: "1", unit: "" });
  const [added, setAdded] = useState<{ name: string } | null>(null);
  const addItem = useSaveAction(() => householdApi.addPantry(item.name, Number(item.qty), item.unit), () => {
    setAdded({ name: item.name.trim().toLowerCase() });
    setItem({ name: "", qty: "1", unit: "" });
  });
  const pages = usePages(data?.pantry ?? [], { target: added, isTarget: (p) => p.name.toLowerCase() === added?.name });
  const [editing, setEditing] = useState<number | null>(null);
  const change = useSaveAction((run: () => Promise<unknown>) => run());
  const error = addItem.error || change.error;
  if (isError) return <p role="alert" className="text-warn">This page could not be loaded.</p>;
  if (!data) return <p role="status" className="text-muted">Loading…</p>;
  return (
    <>
      <PageHeader title="Pantry" note="What is at home. Bills you save add to it, and what you use up goes on your To buy list." />
      {error && <p role="alert" className="rounded-[10px] bg-warn-soft px-4 py-3 text-sm font-semibold text-warn">{error}</p>}
      <div className="grid grid-cols-1 items-start gap-5 xl:grid-cols-[minmax(0,1fr)_320px]">
        <Card label="Pantry" className="gap-4">
          <div className="flex items-baseline justify-between gap-3"><h2 className={HEADING}>At home</h2><span className="text-sm text-muted">{pages.total} {pages.total === 1 ? "item" : "items"}</span></div>
          {canEdit && <form className="flex flex-wrap items-end gap-2 rounded-[10px] bg-soft p-3" onSubmit={(e) => { e.preventDefault(); addItem.run(undefined); }}>
            <label className={`${LABEL} flex-[1_1_200px]`}>Item<input required data-capitalise value={item.name} onChange={(e) => setItem({ ...item, name: e.target.value })} className={INPUT} /></label>
            <label className={LABEL}>Qty<input required type="number" min="0" step="any" value={item.qty} onChange={(e) => setItem({ ...item, qty: e.target.value })} className={`${INPUT} w-20`} /></label>
            <label className={LABEL}>Unit<input value={item.unit} placeholder="kg" onChange={(e) => setItem({ ...item, unit: e.target.value })} className={`${INPUT} w-20`} /></label>
            <button type="submit" disabled={addItem.busy} className={PRIMARY}>Add item</button>
          </form>}
          <datalist id="pantry-places"><option value="Pantry" /><option value="Fridge" /><option value="Freezer" /></datalist>
          {data.pantry.length === 0 && <p className="text-[15px] text-muted">Nothing yet. Save a grocery bill or add an item.</p>}
          <Paged label="Pantry" pages={pages} className="flex flex-col">
            {pages.rows.map((p) => (
              <div key={p.id} className="flex flex-wrap items-center gap-x-3 gap-y-2 border-b border-line-soft py-2.5 last:border-0">
                <span className="flex min-w-0 flex-[1_1_calc(100%-60px)] flex-wrap items-center gap-2 sm:flex-[1_1_200px]"><strong className="font-semibold">{p.name}</strong>{p.isOut && <Badge tone="bad">Out</Badge>}{p.isLow && <Badge tone="bad">Low</Badge>}{p.expiresSoon && <Badge tone="bad">Expires {p.expiry}</Badge>}{!p.expiresSoon && p.expiry && !p.isOut && <span className="text-sm text-muted">Expires {p.expiry}</span>}{p.location && <Badge tone="neutral">{p.location}</Badge>}</span>
                {!canEdit && <span className="font-figures text-sm">{p.qty} {p.unit}</span>}
                {canEdit && <><span className="order-1 flex items-center gap-1 max-sm:-ml-3 sm:order-none">
                  <button type="button" aria-label={`One less ${p.name}`} disabled={change.busy || p.isOut} onClick={() => change.run(() => householdApi.adjustPantry(p.id, -1))} className={ICON_BUTTON}><Minus size={18} aria-hidden /></button>
                  <QtyEditor key={p.qty} name={p.name} qty={p.qty} unit={p.unit} busy={change.busy} onSave={(qty) => change.run(() => householdApi.setPantryQty(p.id, qty))} />
                  <button type="button" aria-label={`One more ${p.name}`} disabled={change.busy} onClick={() => change.run(() => householdApi.adjustPantry(p.id, 1))} className={ICON_BUTTON}><Plus size={18} aria-hidden /></button>
                </span>
                <button type="button" aria-label={`Used up ${p.name}`} disabled={change.busy || p.isOut} onClick={() => change.run(() => householdApi.useUpPantry(p.id))} className={`${BUTTON} order-1 max-sm:ml-auto sm:order-none`}>Used up</button>
                <button type="button" aria-label={`Details for ${p.name}`} title="Details" aria-expanded={editing === p.id} onClick={() => setEditing(editing === p.id ? null : p.id)} className={ICON_BUTTON}><SlidersHorizontal size={18} aria-hidden /></button></>}
                {editing === p.id && (
                  <DetailsEditor item={p} busy={change.busy} onClose={() => setEditing(null)}
                    onSave={(expiry, location, lowAt) => change.run(() => householdApi.setPantryDetails(p.id, expiry, location, lowAt))}
                    onDelete={() => { if (window.confirm(`Delete ${p.name} from the pantry?`)) change.run(() => householdApi.removePantry(p.id)); }} />
                )}
              </div>
            ))}
          </Paged>
        </Card>
        <Card label="Pantry categories" className="gap-3">
          <h2 className={HEADING}>What fills the pantry</h2>
          <p className="text-sm text-muted">Items in the chosen categories are added when you save a bill. An item&apos;s own category counts first, then the bill&apos;s.</p>
          <div className="flex flex-wrap gap-2">
            {data.categories.map((c) => {
              const on = data.pantryCategories.includes(c);
              return (
                <button key={c} type="button" aria-pressed={on} disabled={change.busy || !canEdit}
                  onClick={() => change.run(() => householdApi.setPantryCategories(on ? data.pantryCategories.filter((x) => x !== c) : [...data.pantryCategories, c]))}
                  className={`inline-flex min-h-11 items-center gap-1.5 rounded-full border px-3.5 text-sm font-semibold ${on ? "border-accent bg-accent text-white" : "border-field bg-white text-ink hover:bg-soft"}`}>{on && <Check size={15} aria-hidden />}{c}</button>
              );
            })}
          </div>
        </Card>
      </div>
    </>
  );
}
