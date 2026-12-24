import { Camera } from "lucide-react";
import { useState } from "react";
import { Segments } from "@/components/ui/Segments";
import { useFeature } from "@/features/household/useAccess";
import { BUTTON, PRIMARY } from "@/features/household/ui";

const LANGS = [
  { id: "auto", name: "Auto-detect", code: "en", hint: "English or Sinhala, detected automatically" },
  { id: "en", name: "English", code: "en", hint: "reading as English" },
  { id: "si", name: "සිංහල", code: "si", hint: "reading as Sinhala" },
];

/** The upload area and language choice. */
export function ScanIdle({ lang, onLang, flash, error, readerAvailable, onPick, onManual }: {
  lang: string;
  onLang: (lang: string) => void;
  flash: string;
  error: string;
  readerAvailable: boolean;
  onPick: (file: File) => void;
  onManual: () => void;
}) {
  const [over, setOver] = useState(false);
  const canScan = useFeature("scanBills");
  const current = LANGS.find((l) => l.id === lang) ?? LANGS[0];
  return (
    <div className="flex flex-1 flex-col gap-4">
      <div className="flex flex-col gap-1">
        <h2 className="text-lg font-bold">Add a bill</h2>
        <p className="text-[15px] text-muted">{canScan ? "Upload a photo or PDF. Every item, charge and the total is read for you to check before saving." : "Type in the shop, the items and what they cost."}</p>
      </div>
      {flash && <p role="status" className="rounded-[10px] bg-accent-soft px-4 py-3 text-sm font-semibold text-accent-ink">{flash}</p>}
      {error && <p role="alert" className="rounded-[10px] bg-warn-soft px-4 py-3 text-sm font-semibold text-warn">{error}</p>}
      {canScan && !readerAvailable && !error && <p className="rounded-[10px] bg-soft px-4 py-3 text-sm text-ink-2">Reading uploaded bills is not set up on this site yet. You can enter bills by hand.</p>}

      {canScan ? <><label
        data-file
        onDragOver={(e) => { e.preventDefault(); setOver(true); }}
        onDragLeave={() => setOver(false)}
        onDrop={(e) => { e.preventDefault(); setOver(false); const f = e.dataTransfer.files[0]; if (f) onPick(f); }}
        className={`flex min-h-40 flex-1 flex-col items-center justify-center gap-3 rounded-xl border-2 border-dashed p-5 text-center ${over ? "border-accent bg-accent-soft" : "border-field bg-soft hover:border-accent"}`}
      >
        <span className="inline-flex min-h-12 items-center gap-2.5 rounded-xl bg-accent px-5 text-[15px] font-semibold text-white"><Camera size={20} aria-hidden />Upload a bill</span>
        <span className="text-sm text-muted">or drop it here. JPG, PNG, WEBP or PDF, {current.hint}</span>
        <input className="sr-only" type="file" accept="image/jpeg,image/png,image/webp,application/pdf" onChange={(e) => { const f = e.target.files?.[0]; e.target.value = ""; if (f) onPick(f); }} />
      </label>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <Segments label="Bill language" value={lang} onChange={onLang} options={LANGS.map((l) => ({ value: l.id, label: l.name, lang: l.code }))} />
        <button type="button" onClick={onManual} className={BUTTON}>Enter a bill by hand</button>
      </div></> : <button type="button" onClick={onManual} className={`${PRIMARY} self-start`}>Enter a bill by hand</button>}
      <details className="text-sm text-muted">
        <summary className="cursor-pointer font-semibold text-ink-2">How categories are chosen</summary>
        <p className="mt-1.5">Shop names and items are matched against English and Sinhala words for each category, such as <span lang="si">සහල්</span> (rice) or <span lang="si">ෆාමසිය</span> (pharmacy). When you change a suggestion, that shop is remembered for next time.</p>
      </details>
    </div>
  );
}
