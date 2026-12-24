import { useEffect, useRef, useState } from "react";
import { Card } from "@/components/ui/Card";
import type { BillDraft } from "@/lib/types";
import { ManualBillForm } from "./ManualBillForm";
import { ScanIdle } from "./ScanIdle";
import { ScanProgress } from "./ScanProgress";
import { ScanReview } from "./ScanReview";
import type { useBillScan } from "./useBillScan";

/** Shows the current stage of the scan flow. */
export function ScanPanel({ addRequest, scan, lang, onLang, flash, shops, categories, readerAvailable, onPick, onSaved }: {
  /** Counts presses of "Add a bill"; each one brings this panel into view. */
  addRequest: number;
  scan: ReturnType<typeof useBillScan>;
  lang: string;
  onLang: (lang: string) => void;
  flash: string;
  shops: string[];
  categories: string[];
  readerAvailable: boolean;
  onPick: (file: File) => void;
  onSaved: (id: number, message: string) => void;
}) {
  const draft: BillDraft | null = scan.draft;
  const [manual, setManual] = useState(false);
  const panel = useRef<HTMLDivElement>(null);
  useEffect(() => {
    if (addRequest > 0) panel.current?.scrollIntoView({ block: "center" });
  }, [addRequest]);
  // Filling in or checking a bill needs the full width; choosing one does not.
  const working = manual || scan.stage !== "idle";
  const wrap = (content: React.ReactNode) => <div ref={panel} className={`grid min-w-0 scroll-mt-4 ${working ? "order-first xl:col-span-2" : ""}`}>{content}</div>;
  if (manual && scan.stage === "idle") {
    return wrap(<Card label="Enter a bill by hand"><ManualBillForm shops={shops} categories={categories} onCancel={() => setManual(false)} onSaved={(id, message) => { setManual(false); onSaved(id, message); }} /></Card>);
  }
  return wrap(
    <Card label="Scan a bill" className="gap-5">
      {scan.stage === "idle" && <ScanIdle lang={lang} onLang={onLang} flash={flash} error={scan.error} readerAvailable={readerAvailable} onPick={onPick} onManual={() => setManual(true)} />}
      {scan.stage === "scanning" && <ScanProgress fileName={scan.fileName} step={scan.step} lang={lang} />}
      {scan.stage === "review" && draft && <ScanReview draft={draft} onChange={scan.setDraft} file={scan.file} previewUrl={scan.previewUrl} categories={categories} onDiscard={scan.reset} onSaved={onSaved} />}
    </Card>,
  );
}
