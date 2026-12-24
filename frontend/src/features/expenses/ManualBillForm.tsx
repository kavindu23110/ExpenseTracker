import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { Button } from "@/components/ui/Button";
import { SelectField, TextField } from "@/components/ui/Field";
import { api } from "@/lib/api";
import { localToday, money, money2 } from "@/lib/format";
import { householdApi } from "@/features/household/householdApi";
import { NO_SOURCE, RecordFields } from "@/features/organization/RecordFields";
import { ItemCategorySelect } from "./ItemCategorySelect";
import { PaidBySelect } from "./PaidBySelect";
import { ShopCombobox } from "./ShopCombobox";

const EMPTY_LINE: { name: string; qty: string; unit: string; price: string; category: string | null } = { name: "", qty: "1", unit: "", price: "", category: null };

const lineTotal = (l: typeof EMPTY_LINE) => (parseFloat(l.qty) || 0) * (parseFloat(l.price) || 0);

/** Files a bill typed in by hand; the total is always worked out from the lines. */
export function ManualBillForm({ shops, categories, onCancel, onSaved }: {
  shops: string[];
  categories: string[];
  onCancel: () => void;
  onSaved: (id: number, message: string) => void;
}) {
  const [merchant, setMerchant] = useState("");
  const [date, setDate] = useState(localToday);
  const [category, setCategory] = useState(categories[0] ?? "Other");
  const [lines, setLines] = useState([EMPTY_LINE]);
  const queryClient = useQueryClient();
  const [added, setAdded] = useState<string[]>([]);
  const [newCategory, setNewCategory] = useState<string | null>(null);
  const [paidBy, setPaidBy] = useState("");
  const [source, setSource] = useState(NO_SOURCE);
  const addCategory = useMutation({
    mutationFn: (name: string) => householdApi.addCategory(name),
    onSuccess: (_, name) => {
      setAdded([...added, name]);
      setCategory(name);
      setNewCategory(null);
      queryClient.invalidateQueries({ queryKey: ["dashboard"] });
      queryClient.invalidateQueries({ queryKey: ["planning"] });
    },
  });
  const amount = Math.round(lines.reduce((sum, l) => sum + lineTotal(l), 0) * 100) / 100;
  const setLine = (index: number, patch: Partial<typeof EMPTY_LINE>) => setLines(lines.map((l, i) => (i === index ? { ...l, ...patch } : l)));

  const save = useMutation({
    mutationFn: () => {
      const items = lines.filter((l) => l.name.trim()).map((l) => ({ name: l.name.trim(), qty: parseFloat(l.qty), price: parseFloat(l.price), unit: l.unit.trim() || null, category: l.category }));
      return api.saveBill({ lang: "en", merchant, date, amount, category, suggestedCategory: category, manual: true, items, charges: [], paidBy: paidBy || null, ...source }, null);
    },
    onSuccess: ({ id }) => onSaved(id, `Saved ${money(amount)} at ${merchant} under ${category}.`),
  });

  return (
    <form className="flex flex-col gap-4" onSubmit={(e) => { e.preventDefault(); save.mutate(); }}>
      <div className="flex flex-col gap-1">
        <h2 className="text-lg font-bold">Enter a bill by hand</h2>
        <p className="text-[15px] text-muted">Add a line for each item. For a bill with no items, like electricity, use one line.</p>
      </div>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
        <ShopCombobox id="m-shop" value={merchant} shops={shops} onChange={setMerchant} />
        <TextField id="m-date" label="Date" type="date" required value={date} onChange={(e) => setDate(e.target.value)} />
        <SelectField id="m-category" label="Category" value={category} onChange={setCategory} options={[...categories, ...added.filter((c) => !categories.includes(c))].map((c) => ({ value: c, label: c }))} />
        <PaidBySelect id="m-paid-by" value={paidBy} onChange={setPaidBy} defaultToMe />
        <RecordFields id="m" value={source} onChange={setSource} shop={merchant} date={date} total={amount} onRupees={lines.length === 1 ? (rupees) => setLine(0, { qty: "1", price: String(rupees) }) : undefined} />
      </div>
      {newCategory === null ? (
        <button type="button" onClick={() => { addCategory.reset(); setNewCategory(""); }} className="min-h-11 self-start rounded-[10px] border border-field bg-white px-4 text-sm font-semibold">New category</button>
      ) : (
        <div className="flex flex-wrap items-end gap-2">
          <TextField id="m-new-category" label="New category" data-capitalise maxLength={50} autoComplete="off" value={newCategory} onChange={(e) => setNewCategory(e.target.value)} className="flex-[1_1_180px]" />
          <button type="button" disabled={!newCategory.trim() || addCategory.isPending} onClick={() => addCategory.mutate(newCategory.trim())} className="min-h-11 rounded-[10px] bg-accent px-4 text-sm font-bold text-white disabled:opacity-50">Add category</button>
          <button type="button" onClick={() => setNewCategory(null)} className="min-h-11 rounded-[10px] border border-field bg-white px-4 text-sm font-semibold">Cancel</button>
          {addCategory.isError && <p role="alert" className="w-full text-sm font-semibold text-warn">{addCategory.error.message}</p>}
        </div>
      )}

      {lines.map((l, i) => (
        <fieldset key={i} className="grid grid-cols-3 items-end gap-3 rounded-[10px] border border-line-soft bg-soft p-3 sm:grid-cols-[1fr_90px_90px_130px_auto]">
          <legend className="sr-only">Line {i + 1}</legend>
          <TextField id={`m-name-${i}`} label="Item" required data-capitalise value={l.name} onChange={(e) => setLine(i, { name: e.target.value })} className="col-span-3 sm:col-span-1" />
          <TextField id={`m-qty-${i}`} label="Qty" type="number" min="0.001" step="any" required mono value={l.qty} onChange={(e) => setLine(i, { qty: e.target.value })} />
          <TextField id={`m-unit-${i}`} label="Unit" placeholder="kg" value={l.unit} onChange={(e) => setLine(i, { unit: e.target.value })} />
          <TextField id={`m-price-${i}`} label="Price (Rs)" type="number" min="0" step="any" required mono value={l.price} onChange={(e) => setLine(i, { price: e.target.value })} />
          <ItemCategorySelect id={`m-cat-${i}`} value={l.category} billCategory={category} categories={categories} onChange={(c) => setLine(i, { category: c })} className="col-span-3 sm:col-span-5" />
          {lines.length > 1 && <button type="button" aria-label={`Remove line ${i + 1}`} onClick={() => setLines(lines.filter((_, n) => n !== i))} className="col-span-3 min-h-11 rounded-[10px] border border-field bg-white px-3.5 text-sm font-semibold sm:col-span-1">Remove</button>}
        </fieldset>
      ))}
      <button type="button" onClick={() => setLines([...lines, EMPTY_LINE])} className="min-h-11 self-start rounded-[10px] border border-field bg-white px-4 text-sm font-semibold">Add another item</button>

      <p className="flex justify-between gap-3 border-t border-line pt-3 text-lg font-bold">Total <span className="font-figures">{money2(amount)}</span></p>
      {save.isError && <p role="alert" className="rounded-[10px] bg-warn-soft px-4 py-3 text-sm font-semibold text-warn">{save.error.message}</p>}
      <div className="flex flex-wrap gap-3">
        <Button type="submit" disabled={save.isPending}>{save.isPending ? "Saving…" : "Save bill"}</Button>
        <Button variant="secondary" onClick={onCancel} disabled={save.isPending}>Cancel</Button>
      </div>
    </form>
  );
}
