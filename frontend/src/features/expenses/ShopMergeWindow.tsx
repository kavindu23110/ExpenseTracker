import { useQuery } from "@tanstack/react-query";
import { useEffect, useRef, useState } from "react";
import { SelectField } from "@/components/ui/Field";
import { useSaveAction } from "@/features/household/useSaveAction";
import { api } from "@/lib/api";
import { money2 } from "@/lib/format";

/** A window for merging shop names that mean the same shop, and separating them again. */
export function ShopMergeWindow({ suggestions, onClose, onMerged }: { suggestions: string[][]; onClose: () => void; onMerged: (names: string[], into: string) => void }) {
  const dialog = useRef<HTMLDialogElement>(null);
  const [search, setSearch] = useState("");
  const [picked, setPicked] = useState<string[]>([]);
  const [keep, setKeep] = useState("");
  const { data: shops, isError } = useQuery({ queryKey: ["shops"], queryFn: api.shops });
  useEffect(() => { dialog.current?.showModal(); }, []);

  const chosen = (shops ?? []).filter((s) => picked.includes(s.name));
  const names = chosen.map((s) => s.name);
  // The shop with the most bills is the likeliest name to keep.
  const into = names.includes(keep) ? keep : [...chosen].sort((a, b) => b.billCount - a.billCount)[0]?.name ?? "";
  const merge = useSaveAction(() => api.mergeShops(names, into), () => {
    onMerged(names, into);
    onClose();
  });
  const separate = useSaveAction((name: string) => api.separateShop(name));
  const accept = useSaveAction((group: string[]) => api.mergeShops(group, group[0]).then(() => onMerged(group, group[0])));
  const reject = useSaveAction((group: string[]) => api.differentShops(group));
  const actions = [merge, separate, accept, reject];
  const busy = actions.some((a) => a.busy);
  const error = actions.map((a) => a.error).find(Boolean);
  const term = search.trim().toLowerCase();
  const shown = shops?.filter((s) => [s.name, ...s.merged].some((n) => n.toLowerCase().includes(term)));

  return (
    <dialog ref={dialog} aria-labelledby="shop-merge-title" onClose={onClose} className="m-auto w-[min(560px,calc(100vw-32px))] rounded-[14px] border border-line bg-white p-5 text-ink backdrop:bg-black/40">
      <div className="flex flex-col gap-3">
        <div className="flex flex-col gap-0.5">
          <h2 id="shop-merge-title" className="text-xl font-extrabold">Merge shops</h2>
          <p className="text-[13px] text-muted">Choose two or more names for the same shop. Their bills move to the name you keep, and so do new bills under the other names. You can separate them again later.</p>
        </div>
        {suggestions.length > 0 && (
          <section aria-label="Suggestions" className="flex max-h-[30vh] flex-col gap-2 overflow-y-auto">
            {suggestions.map((group) => (
              <div key={group.join("|")} className="flex flex-wrap items-center justify-between gap-2 rounded-[10px] bg-soft px-4 py-3">
                <p className="min-w-0 flex-[1_1_180px] text-sm">Same shop? <strong>{group.join(", ")}</strong></p>
                <div className="flex flex-wrap gap-2">
                  <button type="button" disabled={busy} onClick={() => accept.run(group)} className="min-h-11 rounded-[10px] border border-field bg-white px-3.5 text-sm font-semibold disabled:opacity-50">Merge into {group[0]}</button>
                  {/* Names that differ only by capitals are always the same shop. */}
                  {new Set(group.map((n) => n.toLowerCase())).size > 1 && <button type="button" aria-label={`${group.join(", ")} are different shops`} disabled={busy} onClick={() => reject.run(group)} className="min-h-11 rounded-[10px] border border-field bg-white px-3.5 text-sm font-semibold disabled:opacity-50">Different</button>}
                </div>
              </div>
            ))}
          </section>
        )}
        <input type="search" aria-label="Search shops" placeholder="Search shops" value={search} onChange={(e) => setSearch(e.target.value)} className="min-h-11 rounded-[10px] border border-field bg-white px-3 text-sm" />
        <div className="flex max-h-[35vh] flex-col overflow-y-auto">
          {isError && <p role="alert" className="py-3 text-sm font-semibold text-warn">Your shops could not be loaded.</p>}
          {!shops && !isError && <p role="status" className="py-3 text-sm text-muted">Loading…</p>}
          {shown?.length === 0 && <p className="py-3 text-sm text-muted">No shops match.</p>}
          {shown?.map((s) => (
            <div key={s.name} className="flex flex-col border-b border-line-soft py-2 text-sm">
              <label className="flex min-h-11 items-center gap-3">
                <input type="checkbox" className="size-5 flex-none" checked={picked.includes(s.name)} onChange={(e) => setPicked(e.target.checked ? [...picked, s.name] : picked.filter((p) => p !== s.name))} />
                <span className="flex min-w-0 flex-1 flex-col">
                  <strong>{s.name}</strong>{" "}
                  <span className="text-xs text-muted">{s.billCount} {s.billCount === 1 ? "bill" : "bills"}</span>
                </span>
                <span className="font-mono text-[13px] whitespace-nowrap">{money2(s.total)}</span>
              </label>
              {s.merged.map((name) => (
                <span key={name} className="flex items-center justify-between gap-2 pl-8 text-xs text-muted">
                  Merged: {name}
                  <button type="button" aria-label={`Separate ${name}`} disabled={busy} onClick={() => separate.run(name)} className="min-h-11 px-2 font-semibold text-accent-ink underline disabled:opacity-50">Separate</button>
                </span>
              ))}
            </div>
          ))}
        </div>
        {names.length >= 2 && <SelectField id="shop-merge-keep" label="Name to keep" value={into} onChange={setKeep} options={names.map((n) => ({ value: n, label: n }))} />}
        {error && <p role="alert" className="text-sm font-semibold text-warn">{error}</p>}
        <div className="flex flex-wrap justify-end gap-2">
          <button type="button" onClick={onClose} className="min-h-11 rounded-[10px] border border-field bg-white px-4 text-sm font-semibold">Close</button>
          <button type="button" disabled={names.length < 2 || busy} onClick={() => merge.run(undefined)} className="min-h-11 rounded-[10px] bg-accent px-4 text-sm font-bold text-white disabled:opacity-50">Merge {names.length >= 2 ? `${names.length} shops` : "shops"}</button>
        </div>
      </div>
    </dialog>
  );
}
