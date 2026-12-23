import { Combobox } from "@/components/ui/Combobox";
import type { ToBuySuggestion } from "./types";

/** A searchable dropdown of known items; text that matches nothing can still be added as a new item. */
export function ItemCombobox({ label, value, items, onChange, onPick }: {
  label: string;
  value: string;
  items: ToBuySuggestion[];
  onChange: (value: string) => void;
  onPick: (name: string) => void;
}) {
  const term = value.trim().toLowerCase();
  const matches = items
    .filter((k) => !term || k.name.toLowerCase().includes(term) || k.nameSi?.toLowerCase().includes(term))
    .map((k) => ({ key: `${k.nameSi ?? k.name}|${k.unit ?? ""}`, label: k.nameSi ?? k.name, lang: k.nameSi ? "si" : "en", detail: k.nameSi ? k.name : undefined }));
  return <Combobox id="item" label={label} listLabel="Your items" placeholder="Search or type a new item" value={value} matches={matches} emptyText={term ? "No match. Press Add to add it as a new item." : "No items to suggest."} onChange={onChange} onPick={(o) => onPick(o.label)} className="flex-[1_1_220px]" />;
}
