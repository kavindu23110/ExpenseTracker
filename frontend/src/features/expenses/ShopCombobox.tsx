import { Combobox } from "@/components/ui/Combobox";

/** A searchable dropdown of shops from earlier bills; a new shop can still be typed. */
export function ShopCombobox({ id, value, shops, onChange }: {
  id: string;
  value: string;
  shops: string[];
  onChange: (value: string) => void;
}) {
  const term = value.trim().toLowerCase();
  const matches = shops.filter((s) => s.toLowerCase().includes(term)).map((s) => ({ key: s, label: s }));
  return <Combobox id={id} label="Shop" listLabel="Your shops" placeholder="Search or type a new shop" value={value} matches={matches} emptyText={term ? "No match. It will be saved as a new shop." : "No shops yet. Type a name."} onChange={onChange} onPick={(o) => onChange(o.label)} />;
}
