import { Check } from "lucide-react";
import { PRESETS, coloursOf } from "@/lib/theme";
import { LABEL } from "./ui";

type Colours = { main: string; highlight: string };

/** Ready-made themes, and the two colours to make your own. */
export function ThemePicker({ value, onChange }: { value: Colours; onChange: (theme: Colours) => void }) {
  const adjusted = (["main", "highlight"] as const).some((key) => {
    const used = coloursOf(value)[key === "main" ? "--color-brand" : "--color-sun"];
    return used !== undefined && used !== value[key];
  });
  const colour = (key: keyof Colours, label: string) => (
    <label className={LABEL}>{label}<input type="color" value={value[key]} onChange={(e) => onChange({ ...value, [key]: e.target.value })} className="h-11 w-full cursor-pointer rounded-[10px] border border-field bg-white p-1" /></label>
  );
  return (
    <div className="flex flex-col gap-3">
      <div role="group" aria-label="Ready-made themes" className="grid grid-cols-2 gap-2 sm:grid-cols-3">
        {PRESETS.map((p) => {
          const on = p.main === value.main && p.highlight === value.highlight;
          return (
            <button key={p.name} type="button" aria-pressed={on} onClick={() => onChange({ main: p.main, highlight: p.highlight })} className={`flex min-h-12 items-center gap-2.5 rounded-[10px] border px-3 text-sm font-semibold ${on ? "border-accent bg-accent-soft" : "border-field bg-white hover:bg-soft"}`}>
              <span aria-hidden className="flex flex-none overflow-hidden rounded-full"><span className="h-6 w-3" style={{ background: p.main }} /><span className="h-6 w-3" style={{ background: p.highlight }} /></span>
              {p.name}
              {on && <Check size={16} aria-hidden className="ml-auto" />}
            </button>
          );
        })}
      </div>
      <div className="grid grid-cols-2 gap-2">
        {colour("main", "Main colour")}
        {colour("highlight", "Highlight colour")}
      </div>
      {adjusted && <p className="text-[13px] text-muted">Shown a little darker or lighter than you chose, so text stays easy to read.</p>}
    </div>
  );
}
