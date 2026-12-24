import { ChevronDown } from "lucide-react";
import { useState } from "react";
import { TextField } from "./Field";

export type ComboboxOption = { key: string; label: string; lang?: string; detail?: string };

/** A text input with a searchable dropdown of suggestions; any other text can still be typed. */
export function Combobox<T extends ComboboxOption>({ id, label, listLabel, placeholder, value, matches, emptyText, onChange, onPick, className = "" }: {
  id: string;
  label: string;
  listLabel: string;
  placeholder?: string;
  value: string;
  /** The options that match the typed text. */
  matches: T[];
  /** Shown when nothing matches. */
  emptyText: string;
  onChange: (value: string) => void;
  onPick: (option: T) => void;
  className?: string;
}) {
  const [open, setOpen] = useState(false);
  const [active, setActive] = useState(-1);
  const close = () => {
    setOpen(false);
    setActive(-1);
  };
  const pick = (option: T) => {
    close();
    onPick(option);
  };
  const onKeyDown = (e: React.KeyboardEvent) => {
    if (e.key === "Escape") close();
    else if (e.key === "ArrowDown" || e.key === "ArrowUp") {
      e.preventDefault();
      setOpen(true);
      if (matches.length) setActive((a) => (a + (e.key === "ArrowDown" ? 1 : matches.length - 1 + (a < 0 ? 1 : 0))) % matches.length);
    } else if (e.key === "Enter" && open && matches[active]) {
      e.preventDefault();
      pick(matches[active]);
    }
  };
  return (
    <div className={`relative min-w-0 ${className}`}>
      <TextField id={id} label={label} required data-capitalise role="combobox" aria-expanded={open} aria-controls={`${id}-options`} aria-autocomplete="list" aria-activedescendant={open && active >= 0 ? `${id}-option-${active}` : undefined} autoComplete="off" placeholder={placeholder} value={value} onFocus={() => setOpen(true)} onClick={() => setOpen(true)} onBlur={close} onKeyDown={onKeyDown} onChange={(e) => { onChange(e.target.value); setOpen(true); setActive(-1); }} className="[&_input]:pr-10" />
      <ChevronDown size={18} aria-hidden className="pointer-events-none absolute right-3 bottom-[13px] text-muted" />
      {open && (
        <ul id={`${id}-options`} role="listbox" aria-label={listLabel} className="absolute top-full z-20 mt-1 max-h-64 w-full overflow-y-auto rounded-[10px] border border-line bg-white shadow-lg">
          {matches.length === 0 && <li className="px-3 py-2.5 text-sm text-muted">{emptyText}</li>}
          {matches.map((o, i) => (
            <li key={o.key} id={`${id}-option-${i}`} ref={i === active ? (el) => el?.scrollIntoView({ block: "nearest" }) : undefined} role="option" aria-selected={i === active} onMouseDown={(e) => e.preventDefault()} onClick={() => pick(o)} className={`flex min-h-11 cursor-pointer flex-col justify-center border-b border-line-soft px-3 py-1.5 text-sm last:border-0 ${i === active ? "bg-soft" : "hover:bg-soft"}`}>
              <span lang={o.lang} className="font-semibold">{o.label}</span>
              {o.detail && <span className="text-xs text-muted">{o.detail}</span>}
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
