/** Switches between the views of a page or a small set of choices. */
export function Segments({ label, value, options, onChange }: {
  label: string;
  value: string;
  options: { value: string; label: string; lang?: string; count?: number }[];
  onChange: (value: string) => void;
}) {
  return (
    <div role="group" aria-label={label} className="flex max-w-full gap-1 self-start overflow-x-auto rounded-xl bg-line-soft p-1">
      {options.map((o) => (
        <button key={o.value} type="button" lang={o.lang} aria-pressed={value === o.value} onClick={() => onChange(o.value)} className={`inline-flex min-h-10 flex-none items-center gap-1.5 rounded-[9px] px-3.5 text-sm font-semibold ${value === o.value ? "bg-white text-ink shadow-[0_1px_3px_rgba(33,22,42,0.16)]" : "text-muted hover:text-ink"}`}>
          {o.label}
          {o.count ? <span className="rounded-full bg-accent-soft px-1.5 text-xs font-bold text-accent-ink">{o.count}</span> : null}
        </button>
      ))}
    </div>
  );
}
