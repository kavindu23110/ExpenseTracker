import { useQuery } from "@tanstack/react-query";
import { Download, Printer } from "lucide-react";
import { useState } from "react";
import { Card } from "@/components/ui/Card";
import { SelectField, TextField } from "@/components/ui/Field";
import { PageHeader } from "@/components/ui/PageHeader";
import { PrintSheet } from "@/features/cash/PrintSheet";
import { BUTTON, HEADING } from "@/features/household/ui";
import { useFeature } from "@/features/household/useAccess";
import { api } from "@/lib/api";
import { localToday, longDate, num2 } from "@/lib/format";
import { NO_FILTERS } from "@/lib/types";
import { recordsApi, reportFile } from "./recordsApi";
import type { Report, ReportKind } from "./types";

const KINDS: Record<ReportKind, { name: string; note: string }> = {
  member: { name: "Spending by member", note: "Who paid, whatever they paid from." },
  project: { name: "Spending by project", note: "Bills in the period, by project or department." },
  tax: { name: "Tax by month", note: "The tax recorded on bills in the period." },
  supplier: { name: "Supplier statement", note: "What a supplier billed and what was paid, with what is still owed." },
  unpaid: { name: "Unpaid bills by age", note: "Everything owed today, whatever the period." },
  account: { name: "Spending by account", note: "Bills in the period, by account code." },
  accounting: { name: "Accounting file", note: "Debits and credits to import into accounting software. Check a few entries with your accountant before the first import." },
};
const SHOWN = 200;

function Table({ report, limit }: { report: Report; limit?: number }) {
  const cell = (value: string | number | null, i: number) => (report.columns[i].isMoney ? num2(Number(value)) : value);
  const style = (i: number) => (report.columns[i].isMoney ? "text-right font-figures whitespace-nowrap" : "");
  return (
    <table className="w-full border-collapse text-sm">
      <thead><tr>{report.columns.map((c, i) => <th key={c.name} scope="col" className={`border-b border-line px-1.5 py-2 text-left text-xs font-bold text-muted ${c.isMoney ? "text-right" : ""} ${style(i)}`}>{c.name}</th>)}</tr></thead>
      <tbody>{report.rows.slice(0, limit).map((row, r) => <tr key={r}>{row.map((v, i) => <td key={i} className={`border-b border-line-soft px-1.5 py-2 ${style(i)}`}>{cell(v, i)}</td>)}</tr>)}</tbody>
      {report.total && <tfoot><tr className="font-bold">{report.total.map((v, i) => <td key={i} className={`px-1.5 py-2 ${style(i)}`}>{cell(v, i)}</td>)}</tr></tfoot>}
    </table>
  );
}

/** An organization's reports, on screen, on paper and as files. */
export function ReportsPage() {
  const { data: kinds } = useQuery({ queryKey: ["report-kinds"], queryFn: recordsApi.reportKinds });
  const { data: dashboard } = useQuery({ queryKey: ["dashboard", NO_FILTERS], queryFn: () => api.dashboard(NO_FILTERS) });
  const [picked, setPicked] = useState<ReportKind | null>(null);
  const [from, setFrom] = useState(() => `${localToday().slice(0, 4)}-01-01`);
  const [to, setTo] = useState("");
  const [shop, setShop] = useState("");
  const [printing, setPrinting] = useState(false);
  const canExport = useFeature("exportBills");
  const kind = picked ?? kinds?.[0];
  const supplier = shop || dashboard?.shops[0] || "";
  const filter = { from, to, shop: kind === "supplier" ? supplier : "" };
  const ready = !!kind && (kind !== "supplier" || !!supplier);
  const { data, isError } = useQuery({ queryKey: ["report", kind, filter], queryFn: () => recordsApi.report(kind!, filter), enabled: ready });
  return (
    <>
      <PageHeader title="Reports" />
      <Card label="Selected report" className="gap-4">
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <SelectField id="rep-kind" label="Report" value={kind ?? ""} onChange={(k) => setPicked(k as ReportKind)} options={(kinds ?? []).map((k) => ({ value: k, label: KINDS[k].name }))} />
          {kind === "supplier" && <SelectField id="rep-shop" label="Supplier" value={supplier} onChange={setShop} options={(dashboard?.shops ?? []).map((s) => ({ value: s, label: s }))} />}
          {kind !== "unpaid" && <TextField id="rep-from" label="From" type="date" value={from} onChange={(e) => setFrom(e.target.value)} />}
          {kind !== "unpaid" && <TextField id="rep-to" label="To" type="date" value={to} onChange={(e) => setTo(e.target.value)} />}
        </div>
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div className="min-w-0 flex-[1_1_260px]"><h2 className={HEADING}>{data?.title ?? (kind ? KINDS[kind].name : "")}</h2>{kind && <p className="text-[13px] text-muted">{KINDS[kind].note}</p>}</div>
          <span className="flex flex-wrap gap-2">
            <button type="button" disabled={!data} onClick={() => setPrinting(true)} className={`${BUTTON} inline-flex items-center gap-2`}><Printer size={17} aria-hidden />Print</button>
            {canExport && ready && <a href={reportFile(kind, filter)} download className={`${BUTTON} inline-flex items-center gap-2 text-ink`}><Download size={17} aria-hidden />Download CSV</a>}
          </span>
        </div>
        {isError && <p role="alert" className="text-sm text-warn">The report could not be loaded.</p>}
        {data && (data.rows.length === 0 ? <p className="text-[15px] text-muted">Nothing in this period.</p> : <div className="overflow-x-auto"><Table report={data} limit={SHOWN} /></div>)}
        {data && data.rows.length > SHOWN && <p className="text-sm text-muted">The first {SHOWN} of {data.rows.length} lines. The file and the printout have all of them.</p>}
      </Card>
      {printing && data && <PrintSheet title={kind === "unpaid" ? data.title : `${data.title}, ${from ? longDate(from) : "start"} to ${to ? longDate(to) : "today"}`} onDone={() => setPrinting(false)}><Table report={data} /></PrintSheet>}
    </>
  );
}
