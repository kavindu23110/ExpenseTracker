import { useQuery, useQueryClient } from "@tanstack/react-query";
import { Upload } from "lucide-react";
import { useState } from "react";
import { Card } from "@/components/ui/Card";
import { Dialog } from "@/components/ui/Dialog";
import { SelectField, TextField } from "@/components/ui/Field";
import { PageHeader } from "@/components/ui/PageHeader";
import { Paged, usePages } from "@/components/ui/Paged";
import { ActionWindow, ReasonWindow } from "@/features/cash/ActionWindow";
import { BUTTON, HEADING, PRIMARY } from "@/features/household/ui";
import { useAccess } from "@/features/household/useAccess";
import { useSaveAction } from "@/features/household/useSaveAction";
import { useOrganization } from "@/features/organization/useOrganization";
import { api } from "@/lib/api";
import { longDate, money2 } from "@/lib/format";
import { NO_FILTERS } from "@/lib/types";
import { recordsApi } from "./recordsApi";
import { guessFormat, readLines, readStatement, type Statement, type StatementFormat } from "./statement";
import type { BankLine, BankTarget } from "./types";

// Remembered on this device for each kind of statement, by its headings.
const remembered = (s: Statement) => `statement:${s.header.join("|")}`;
function formatFor(s: Statement): StatementFormat {
  try {
    return { ...guessFormat(s), ...JSON.parse(localStorage.getItem(remembered(s)) ?? "{}") };
  } catch {
    return guessFormat(s);
  }
}

function UploadWindow({ statement, onClose, onDone }: { statement: Statement; onClose: () => void; onDone: (result: { added: number; skipped: number }) => void }) {
  const [format, setFormat] = useState(() => formatFor(statement));
  const [twoColumns, setTwoColumns] = useState(format.amount < 0);
  const { lines, leftOut } = readLines(statement, format);
  const set = (patch: Partial<StatementFormat>) => setFormat({ ...format, ...patch });
  const column = (id: string, label: string, key: "date" | "description" | "amount" | "out" | "in") => (
    <SelectField id={id} label={label} value={String(format[key])} onChange={(v) => set({ [key]: Number(v) })} options={[...(format[key] < 0 ? [{ value: "-1", label: "Choose a column" }] : []), ...statement.header.map((h, i) => ({ value: String(i), label: h }))]} />
  );
  const submit = async () => {
    const result = await recordsApi.uploadBankLines(lines);
    try { localStorage.setItem(remembered(statement), JSON.stringify(format)); } catch { /* Only a convenience. */ }
    onDone(result);
  };
  return (
    <ActionWindow title="Add a bank statement" note="Check the columns. The file stays on this device; only the lines below are saved." action={lines.length === 1 ? "Add 1 line" : `Add ${lines.length} lines`} submit={submit} onClose={onClose}>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        {column("st-date", "Date", "date")}
        <SelectField id="st-order" label="Dates are written" value={format.order} onChange={(order) => set({ order: order as StatementFormat["order"] })} options={[{ value: "dmy", label: "Day, month, year" }, { value: "mdy", label: "Month, day, year" }]} />
        {column("st-text", "Description", "description")}
        <SelectField id="st-kind" label="Amounts are in" value={twoColumns ? "two" : "one"} onChange={(v) => { setTwoColumns(v === "two"); if (v === "two") set({ amount: -1 }); else set({ out: -1, in: -1 }); }} options={[{ value: "one", label: "One column" }, { value: "two", label: "Two columns, out and in" }]} />
        {twoColumns ? <>{column("st-out", "Money out", "out")}{column("st-in", "Money in", "in")}</> : column("st-amount", "Amount", "amount")}
      </div>
      {!twoColumns && <label className="flex min-h-11 items-center gap-3 text-sm"><input type="checkbox" className="size-5 flex-none" checked={format.outIsPositive} onChange={(e) => set({ outIsPositive: e.target.checked })} />Money out is shown without a minus</label>}
      <div className="overflow-x-auto">
        <table aria-label="First lines" className="w-full text-sm">
          <tbody>{lines.slice(0, 5).map((l, i) => <tr key={i} className="border-b border-line-soft"><td className="py-1.5 pr-3 whitespace-nowrap">{longDate(l.date)}</td><td className="py-1.5 pr-3">{l.description}</td><td className="py-1.5 text-right font-figures whitespace-nowrap">{money2(l.amount)}</td></tr>)}</tbody>
        </table>
      </div>
      <p className="text-[13px] text-muted">Money out has a minus.{leftOut > 0 && ` ${leftOut} ${leftOut === 1 ? "row has" : "rows have"} no date or amount and ${leftOut === 1 ? "is" : "are"} left out.`}</p>
    </ActionWindow>
  );
}

function BillWindow({ line, onClose }: { line: BankLine; onClose: () => void }) {
  const { data } = useQuery({ queryKey: ["dashboard", NO_FILTERS], queryFn: () => api.dashboard(NO_FILTERS) });
  const [form, setForm] = useState({ shop: line.description, item: "", category: "Other" });
  return (
    <ActionWindow title="Add the missing bill" note={`${money2(-line.amount)} from the bank on ${longDate(line.date)}.`} action="Add bill" submit={() => recordsApi.billFromBankLine(line.id, form)} onClose={onClose}>
      <TextField id="bank-shop" label="Shop or supplier" required autoFocus data-capitalise maxLength={200} list="bank-shops" autoComplete="off" value={form.shop} onChange={(e) => setForm({ ...form, shop: e.target.value })} />
      <datalist id="bank-shops">{data?.shops.map((s) => <option key={s} value={s} />)}</datalist>
      <TextField id="bank-item" label="What was it for? (optional)" data-capitalise maxLength={200} autoComplete="off" value={form.item} onChange={(e) => setForm({ ...form, item: e.target.value })} />
      <SelectField id="bank-category" label="Category" value={form.category} onChange={(category) => setForm({ ...form, category })} options={(data?.allCategories ?? ["Other"]).map((c) => ({ value: c, label: c }))} />
    </ActionWindow>
  );
}

function MatchWindow({ line, targets, onClose }: { line: BankLine; targets: BankTarget[]; onClose: () => void }) {
  const match = useSaveAction((t: BankTarget) => recordsApi.matchBankLine(line.id, t), onClose);
  return (
    <Dialog title="Choose the payment" note={`${line.description}, ${money2(line.amount)} on ${longDate(line.date)}`} onClose={onClose}>
      <ul className="flex flex-col gap-2">
        {targets.map((t) => <li key={`${t.kind}${t.id}`}><button type="button" disabled={match.busy} onClick={() => match.run(t)} className={`${BUTTON} w-full text-left`}>{t.text}, {longDate(t.date)}</button></li>)}
      </ul>
      {match.error && <p role="alert" className="pt-3 text-sm font-semibold text-warn">{match.error}</p>}
    </Dialog>
  );
}

function LineRow({ line: l, canDecide }: { line: BankLine; canDecide: boolean }) {
  const [open, setOpen] = useState<"choose" | "bill" | "ignore" | null>(null);
  const act = useSaveAction((action: () => Promise<unknown>) => action());
  const [best] = l.suggestions;
  const close = () => setOpen(null);
  return (
    <li className="flex flex-col gap-2 border-b border-line-soft py-3 last:border-0">
      <div className="flex items-start justify-between gap-3">
        <span className="flex min-w-0 flex-col"><span className="font-semibold break-words">{l.description || "No description"}</span><span className="text-sm text-muted">{longDate(l.date)}</span></span>
        <span className={`font-figures font-semibold whitespace-nowrap ${l.amount > 0 ? "text-good" : ""}`}>{money2(l.amount)}</span>
      </div>
      {l.match && <p className="text-sm">Matched to {l.match.text}, {longDate(l.match.date)}{l.by && `, by ${l.by}`}</p>}
      {l.reason && <p className="text-sm">Set aside{l.by && ` by ${l.by}`}: {l.reason}</p>}
      {canDecide && (
        <div className="flex flex-wrap items-center gap-2">
          {l.state === "open" && best && l.suggestions.length === 1 && <button type="button" disabled={act.busy} onClick={() => act.run(() => recordsApi.matchBankLine(l.id, best))} className={PRIMARY}>Match to {best.text}, {longDate(best.date)}</button>}
          {l.state === "open" && l.suggestions.length > 1 && <button type="button" onClick={() => setOpen("choose")} className={PRIMARY}>Choose from {l.suggestions.length} payments</button>}
          {l.state === "open" && l.amount < 0 && <button type="button" onClick={() => setOpen("bill")} className={BUTTON}>Add the bill</button>}
          {l.state === "open" && <button type="button" onClick={() => setOpen("ignore")} className={BUTTON}>Set aside</button>}
          {l.state !== "open" && <button type="button" disabled={act.busy} onClick={() => act.run(() => recordsApi.clearBankLine(l.id))} className={BUTTON}>Undo</button>}
        </div>
      )}
      {act.error && <p role="alert" className="text-sm font-semibold text-warn">{act.error}</p>}
      {open === "choose" && <MatchWindow line={l} targets={l.suggestions} onClose={close} />}
      {open === "bill" && <BillWindow line={l} onClose={close} />}
      {open === "ignore" && <ReasonWindow title="Set this line aside" note="For lines with no bill, such as bank fees or a transfer between your own accounts." action="Set aside" submit={(reason) => recordsApi.ignoreBankLine(l.id, reason)} onClose={close} />}
    </li>
  );
}

const VIEWS = [["open", "Not matched"], ["matched", "Matched"], ["ignored", "Set aside"]] as const;

/** Bank statement lines, each to be matched by a person to a payment that was recorded. */
export function BankPage() {
  const { data, isError } = useQuery({ queryKey: ["bank"], queryFn: recordsApi.bank });
  const { canEdit } = useAccess("expenses");
  const { canApprove } = useOrganization();
  const client = useQueryClient();
  const [view, setView] = useState<BankLine["state"]>("open");
  const [statement, setStatement] = useState<Statement | null>(null);
  const [note, setNote] = useState("");
  const [fileError, setFileError] = useState("");
  const remove = useSaveAction((no: number) => recordsApi.removeBankUpload(no), () => setNote("Upload deleted."));
  const shown = (data?.lines ?? []).filter((l) => l.state === view);
  const pages = usePages(shown, { resetKey: view });
  const missing = usePages(data?.missing ?? []);
  const canDecide = canEdit && canApprove;
  const choose = async (file: File) => {
    setNote("");
    const read = readStatement(await file.text());
    setFileError(read ? "" : "No dates and amounts were found. Download the statement from your bank as a CSV file.");
    setStatement(read);
  };
  return (
    <>
      <PageHeader title="Bank" note="Check your bank statement against the payments you recorded. You confirm every match.">
        {canDecide && (
          <label data-file className={`${PRIMARY} inline-flex items-center gap-2`}>
            <Upload size={18} aria-hidden />Add a statement
            <input type="file" accept=".csv,text/csv,text/plain" className="sr-only" onChange={(e) => { const file = e.target.files?.[0]; if (file) choose(file); e.target.value = ""; }} />
          </label>
        )}
      </PageHeader>
      {(isError || fileError) && <p role="alert" className="text-sm font-semibold text-warn">{fileError || "The bank lines could not be loaded."}</p>}
      {note && <p role="status" className="rounded-[10px] bg-good-soft px-4 py-3 text-sm font-semibold text-good">{note}</p>}
      <Card label="Bank lines" className="gap-3">
        <div role="group" aria-label="Show" className="flex flex-wrap gap-2">
          {VIEWS.map(([id, name]) => <button key={id} type="button" aria-pressed={view === id} onClick={() => setView(id)} className={view === id ? PRIMARY : BUTTON}>{name} ({data?.lines.filter((l) => l.state === id).length ?? 0})</button>)}
        </div>
        {data && shown.length === 0 && <p className="text-[15px] text-muted">{data.lines.length === 0 ? "No statement yet. Download one from your bank as a CSV file and add it here." : view === "open" ? "Every line is matched or set aside." : "Nothing here."}</p>}
        <Paged label="Bank lines" pages={pages}><ul className="flex flex-col">{pages.rows.map((l) => <LineRow key={l.id} line={l} canDecide={canDecide} />)}</ul></Paged>
      </Card>
      {!!data?.missing.length && (
        <Card label="Not in the bank" className="gap-2">
          <h2 className={HEADING}>Recorded, but not matched to the bank</h2>
          <p className="text-[13px] text-muted">These are dated within your statements. A payment can take a few days to show.</p>
          <Paged label="Payments not matched" pages={missing}>
            <ul className="flex flex-col">{missing.rows.map((t) => <li key={`${t.kind}${t.id}`} className="flex justify-between gap-3 border-b border-line-soft py-2 text-sm last:border-0"><span>{longDate(t.date)}, {t.text}</span><span className="font-figures">{money2(t.amount)}</span></li>)}</ul>
          </Paged>
        </Card>
      )}
      {!!data?.uploads.length && canDecide && (
        <Card label="Uploads" className="gap-2">
          <h2 className={HEADING}>Uploads</h2>
          <ul className="flex flex-col">
            {data.uploads.map((u) => (
              <li key={u.no} className="flex flex-wrap items-center justify-between gap-2 border-b border-line-soft py-2 text-sm last:border-0">
                <span>{longDate(u.on.slice(0, 10))}, {u.by}: {u.lines} {u.lines === 1 ? "line" : "lines"}, {u.open} not matched</span>
                {u.open === u.lines && <button type="button" disabled={remove.busy} onClick={() => { if (window.confirm(`Delete the ${u.lines} lines of this upload?`)) remove.run(u.no); }} className={BUTTON}>Delete upload</button>}
              </li>
            ))}
          </ul>
          {remove.error && <p role="alert" className="text-sm font-semibold text-warn">{remove.error}</p>}
        </Card>
      )}
      {statement && <UploadWindow statement={statement} onClose={() => setStatement(null)} onDone={(r) => { setView("open"); setNote(`${r.added} ${r.added === 1 ? "line" : "lines"} added.${r.skipped > 0 ? ` ${r.skipped} already there, so skipped.` : ""}`); client.invalidateQueries(); }} />}
    </>
  );
}
