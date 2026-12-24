import { useQuery } from "@tanstack/react-query";
import { Download, Printer } from "lucide-react";
import { use, useState } from "react";
import { Card } from "@/components/ui/Card";
import { SelectField, TextField } from "@/components/ui/Field";
import { BUTTON, HEADING } from "@/features/household/ui";
import { ViewOnlyContext } from "@/features/organization/ViewOnly";
import { useFeature } from "@/features/household/useAccess";
import { localToday, longDate, money2, num2 } from "@/lib/format";
import { ReasonWindow } from "./ActionWindow";
import { cashApi, reportFile } from "./cashApi";
import { PrintSheet } from "./PrintSheet";
import type { CashLine, CashReport } from "./types";

const TH = "border-b border-line px-1.5 py-2 text-xs font-bold text-muted";
const TD = "border-b border-line-soft px-1.5 py-2 align-top";

function Table({ report, onUndo }: { report: CashReport; onUndo?: (line: CashLine) => void }) {
  return (
    <table className="w-full border-collapse text-sm">
      <thead>
        <tr className="text-left">
          <th scope="col" className={TH}>Date</th><th scope="col" className={TH}>No.</th><th scope="col" className={TH}>What</th>
          <th scope="col" className={`${TH} text-right`}>In</th><th scope="col" className={`${TH} text-right`}>Out</th><th scope="col" className={`${TH} text-right`}>Balance</th>
        </tr>
      </thead>
      <tbody>
        <tr><td className={TD} colSpan={5}>Opening balance</td><td className={`${TD} text-right font-figures`}>{num2(report.opening)}</td></tr>
        {report.lines.map((l, i) => (
          <tr key={i}>
            <td className={`${TD} whitespace-nowrap`}>{longDate(l.date)}</td>
            <td className={`${TD} font-figures`}>{l.voucher}</td>
            <td className={TD}>
              <span className="block font-semibold">{l.text}</span>
              {(l.note || l.by) && <span className="block text-[13px] text-muted">{[l.note, l.by && `by ${l.by}`].filter(Boolean).join(", ")}</span>}
              {onUndo && l.canReverse && <button type="button" aria-label={`Undo: ${l.text}, ${money2(Math.abs(l.amount))}`} onClick={() => onUndo(l)} className="min-h-9 text-[13px] font-semibold text-accent-ink underline">Undo</button>}
            </td>
            <td className={`${TD} text-right font-figures whitespace-nowrap`}>{l.amount > 0 && num2(l.amount)}</td>
            <td className={`${TD} text-right font-figures whitespace-nowrap`}>{l.amount < 0 && num2(-l.amount)}</td>
            <td className={`${TD} text-right font-figures whitespace-nowrap`}>{num2(l.balance)}</td>
          </tr>
        ))}
      </tbody>
      <tfoot>
        <tr className="font-bold"><td className="px-1.5 py-2" colSpan={3}>Closing balance</td><td className="px-1.5 py-2 text-right font-figures">{num2(report.moneyIn)}</td><td className="px-1.5 py-2 text-right font-figures">{num2(report.moneyOut)}</td><td className="px-1.5 py-2 text-right font-figures">{num2(report.closing)}</td></tr>
      </tfoot>
    </table>
  );
}

function OtherVouchers({ report }: { report: CashReport }) {
  if (report.otherVouchers.length === 0) return null;
  return <p className="pt-2 text-sm">Vouchers not in this box&apos;s totals: {report.otherVouchers.map((v) => `${v.voucher} (${v.state.toLowerCase()})`).join(", ")}</p>;
}

/** Everything that moved a box's cash in a period, on screen, on paper and as a file. */
export function CashReportCard({ boxes, boxId, onBox }: { boxes: { id: number; name: string }[]; boxId: number; onBox: (id: number) => void }) {
  const [from, setFrom] = useState(() => `${localToday().slice(0, 7)}-01`);
  const [to, setTo] = useState("");
  const [printing, setPrinting] = useState(false);
  const [undoing, setUndoing] = useState<CashLine | null>(null);
  const canExport = useFeature("exportBills");
  const onlyViewing = use(ViewOnlyContext);
  const { data, isError } = useQuery({ queryKey: ["cash-report", boxId, from, to], queryFn: () => cashApi.report(boxId, from, to) });
  const period = `${from ? longDate(from) : "Start"} to ${to ? longDate(to) : "today"}`;
  return (
    <Card label="Report" className="gap-3">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 className={HEADING}>Report</h2>
        <span className="flex flex-wrap gap-2">
          <button type="button" disabled={!data} onClick={() => setPrinting(true)} className={`${BUTTON} inline-flex items-center gap-2`}><Printer size={17} aria-hidden />Print</button>
          {canExport && <a href={reportFile(boxId, from, to)} download className={`${BUTTON} inline-flex items-center gap-2 text-ink`}><Download size={17} aria-hidden />Download CSV</a>}
        </span>
      </div>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
        <SelectField id="report-box" label="Box" value={String(boxId)} onChange={(v) => onBox(Number(v))} options={boxes.map((b) => ({ value: String(b.id), label: b.name }))} />
        <TextField id="report-from" label="From" type="date" value={from} onChange={(e) => setFrom(e.target.value)} />
        <TextField id="report-to" label="To" type="date" value={to} onChange={(e) => setTo(e.target.value)} />
      </div>
      {isError && <p role="alert" className="text-sm text-warn">The report could not be loaded.</p>}
      {data && <div className="overflow-x-auto"><Table report={data} onUndo={onlyViewing ? undefined : setUndoing} /></div>}
      {data && <OtherVouchers report={data} />}
      {undoing && <ReasonWindow title={`Undo: ${undoing.text}`} note={`An opposite entry of ${money2(Math.abs(undoing.amount))} is added, so both stay in the records.`} action="Undo entry" submit={(reason) => cashApi.reverse(undoing.movementId!, reason)} onClose={() => setUndoing(null)} />}
      {printing && data && <PrintSheet title={`Petty cash: ${data.box}, ${period}`} onDone={() => setPrinting(false)}><Table report={data} /><OtherVouchers report={data} /></PrintSheet>}
    </Card>
  );
}
