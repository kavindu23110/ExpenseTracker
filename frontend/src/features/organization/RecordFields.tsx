import { useQuery } from "@tanstack/react-query";
import { SelectField, TextField } from "@/components/ui/Field";
import { cashApi } from "@/features/cash/cashApi";
import { recordsApi } from "@/features/records/recordsApi";
import { useDebounced } from "@/features/expenses/useDebounced";
import { BUTTON } from "@/features/household/ui";
import { longDate, money2 } from "@/lib/format";
import type { BillCharge } from "@/lib/types";
import type { BillExtras, BillRecord, MoneySource, PaidFrom } from "./types";
import { useOrganization } from "./useOrganization";

/** Where money came from, in words. */
export const PAID_FROM: Record<PaidFrom, string> = { pettyCash: "Petty cash", ownMoney: "Own money", bankOrCard: "Bank or card" };

const NO_EXTRAS: BillExtras = { dueOn: null, billNo: null, tax: null, projectId: null, accountCode: null, currency: null, foreignAmount: null, rate: null };
export const NO_SOURCE: MoneySource = { paidFrom: null, cashBoxId: null, advanceId: null, recipient: "", note: "", extra: NO_EXTRAS };

/** What a new scanned bill starts with. */
export const scannedSource = (billNo: string | null): MoneySource => ({ ...NO_SOURCE, extra: { ...NO_EXTRAS, billNo } });

/** What an organization recorded about a saved bill. */
export const sourceOf = (r: BillRecord | null): MoneySource => r ? { paidFrom: r.paidFrom, cashBoxId: r.cashBoxId, advanceId: r.advanceId, recipient: r.recipient ?? "", note: r.note ?? "", extra: r.extra } : NO_SOURCE;

/** The open cash boxes and advances to pick from. */
export function useCashOptions() {
  const { has } = useOrganization();
  return useQuery({ queryKey: ["cash-options"], queryFn: cashApi.options, enabled: has("pettyCash") }).data;
}

/** The projects and departments. */
export function useProjects() {
  const { has, isViewOnly } = useOrganization();
  return useQuery({ queryKey: ["projects"], queryFn: recordsApi.projects, enabled: has("projects") || isViewOnly("projects") }).data;
}

const number = (text: string) => (text.trim() === "" ? null : Number(text));
const inDays = (date: string, days: number) => {
  const day = new Date(`${date}T00:00:00Z`);
  day.setUTCDate(day.getUTCDate() + days);
  return day.toISOString().slice(0, 10);
};
const TAX_WORDS = /\b(vat|tax|gst|sscl)\b|වැට්|බදු/i;

type Props = {
  id: string;
  value: MoneySource;
  onChange: (value: MoneySource) => void;
  shop: string;
  date: string;
  total: number;
  charges?: BillCharge[];
  saved?: { id: number; record: BillRecord | null };
  /** Uses the rupees worked out from another currency as the bill's price. */
  onRupees?: (rupees: number) => void;
};

/** What only an organization records about a bill: where the money came from, when it is due, tax, project and more, each when its part is on. */
export function RecordFields({ id, value, onChange, shop, date, total, charges = [], saved, onRupees }: Props) {
  const { isOrganization, hasParts, has } = useOrganization();
  const cash = useCashOptions();
  const projects = useProjects();
  const record = saved?.record ?? null;
  const { extra } = value;
  const billNo = useDebounced(extra.billNo?.trim() ?? "");
  const { data: same } = useQuery({ queryKey: ["same-invoice", shop, billNo, saved?.id], queryFn: () => recordsApi.sameInvoice(shop.trim(), billNo, saved?.id), enabled: isOrganization && !!shop.trim() && !!billNo });
  if (!isOrganization) return null;
  const set = (patch: Partial<BillExtras>) => onChange({ ...value, extra: { ...extra, ...patch } });

  const picked = extra.dueOn ? "later" : value.advanceId ? `advance:${value.advanceId}` : value.cashBoxId ? `box:${value.cashBoxId}` : value.paidFrom ?? "";
  const options = [
    { value: "", label: "Not recorded" },
    { value: "bankOrCard", label: PAID_FROM.bankOrCard },
    { value: "ownMoney", label: PAID_FROM.ownMoney },
    ...(cash?.boxes ?? []).map((b) => ({ value: `box:${b.id}`, label: `Cash: ${b.name}` })),
    ...(cash?.advances ?? []).map((a) => ({ value: `advance:${a.id}`, label: `Advance: ${a.name}` })),
    ...(has("supplierBills") ? [{ value: "later", label: "Not paid yet" }] : []),
  ];
  // A closed box, a settled advance or a part that is off can't be picked again, but the bill keeps it.
  if (!options.some((o) => o.value === picked)) options.push({ value: picked, label: picked === "later" ? "Not paid yet" : `${value.advanceId ? "Advance from" : "Cash"}: ${record?.cashBox ?? PAID_FROM.pettyCash}` });
  const pick = (v: string) => {
    const [kind, no] = v.split(":");
    onChange({
      ...value,
      paidFrom: no ? "pettyCash" : v === "later" ? null : ((kind || null) as PaidFrom | null),
      cashBoxId: kind === "box" ? Number(no) : null,
      advanceId: kind === "advance" ? Number(no) : null,
      extra: { ...extra, dueOn: v === "later" ? extra.dueOn ?? inDays(date, 30) : null },
    });
  };
  const paidInParts = !!record && (record.hasSeveralPayments || (!!record.extra.dueOn && record.payments.length > 0));
  const taxFound = Math.round(charges.filter((c) => TAX_WORDS.test(`${c.label} ${c.labelSi ?? ""}`)).reduce((sum, c) => sum + c.amount, 0) * 100) / 100;
  const rupees = extra.currency && extra.foreignAmount && extra.rate ? Math.round(extra.foreignAmount * extra.rate * 100) / 100 : null;
  const cashSpend = value.paidFrom === "pettyCash";
  return (
    <>
      {(hasParts || picked !== "") && (paidInParts
        ? <p className="self-end pb-3 text-[13px] text-muted">This bill has payments, so where it was paid from is changed on the bill itself.</p>
        : <SelectField id={`${id}-paid-from`} label="Paid from" value={picked} onChange={pick} options={options} />)}
      {extra.dueOn && <TextField id={`${id}-due`} label="Due on" type="date" required min={date} value={extra.dueOn} onChange={(e) => e.target.value && set({ dueOn: e.target.value })} />}
      <div className="flex min-w-0 flex-col gap-1.5">
        <TextField id={`${id}-bill-no`} label="Bill no. (optional)" maxLength={100} autoComplete="off" value={extra.billNo ?? ""} onChange={(e) => set({ billNo: e.target.value || null })} />
        {!!same?.length && <p role="alert" className="text-[13px] font-semibold text-warn">This number is already saved for {shop.trim()}: {same.map((s) => `${longDate(s.date)}, ${money2(s.amount)}`).join("; ")}.</p>}
      </div>
      {has("taxAndSuppliers") && (
        <div className="flex min-w-0 flex-col gap-1.5">
          <TextField id={`${id}-tax`} label="Tax in the total (Rs)" type="number" min="0" max={total || undefined} step="any" mono value={extra.tax ?? ""} onChange={(e) => set({ tax: number(e.target.value) })} />
          {taxFound > 0 && extra.tax !== taxFound && <button type="button" onClick={() => set({ tax: taxFound })} className="min-h-9 self-start text-[13px] font-semibold text-accent-ink underline">Use {money2(taxFound)} from the bill</button>}
        </div>
      )}
      {has("projects") && <SelectField id={`${id}-project`} label="Project" value={extra.projectId ? String(extra.projectId) : ""} onChange={(v) => set({ projectId: v ? Number(v) : null })}
        options={[{ value: "", label: "No project" }, ...(projects ?? []).filter((p) => !p.isHidden || p.id === extra.projectId).map((p) => ({ value: String(p.id), label: p.name }))]} />}
      {has("accountCodes") && <TextField id={`${id}-account`} label="Account code (optional)" placeholder="The category's code" maxLength={30} autoComplete="off" value={extra.accountCode ?? ""} onChange={(e) => set({ accountCode: e.target.value || null })} />}
      {(cashSpend || value.recipient) && <TextField id={`${id}-recipient`} label="Paid to (optional)" data-capitalise maxLength={100} autoComplete="off" value={value.recipient} onChange={(e) => onChange({ ...value, recipient: e.target.value })} />}
      {(cashSpend || value.note || has("notesAndFiles")) && <TextField id={`${id}-note`} label={cashSpend ? "Purpose (optional)" : "Note (optional)"} maxLength={500} autoComplete="off" value={value.note} onChange={(e) => onChange({ ...value, note: e.target.value })} />}
      {has("foreignCurrency") && (
        <>
          <TextField id={`${id}-currency`} label="Other currency (optional)" placeholder="USD" maxLength={3} autoComplete="off" value={extra.currency ?? ""} onChange={(e) => set(e.target.value ? { currency: e.target.value.toUpperCase() } : { currency: null, foreignAmount: null, rate: null })} />
          {extra.currency && (
            <>
              <TextField id={`${id}-foreign`} label={`Amount in ${extra.currency}`} type="number" min="0.01" step="any" required mono value={extra.foreignAmount ?? ""} onChange={(e) => set({ foreignAmount: number(e.target.value) })} />
              <TextField id={`${id}-rate`} label={`Rupees for 1 ${extra.currency}`} type="number" min="0.000001" step="any" required mono value={extra.rate ?? ""} onChange={(e) => set({ rate: number(e.target.value) })} />
              {rupees !== null && (onRupees && rupees !== total
                ? <button type="button" onClick={() => onRupees(rupees)} className={`${BUTTON} self-end`}>Use {money2(rupees)} as the total</button>
                : <p className={`self-end pb-3 text-[13px] ${rupees === total ? "text-muted" : "font-semibold text-warn"}`}>{money2(rupees)} in rupees{rupees !== total && `, but the total is ${money2(total)}`}</p>)}
            </>
          )}
        </>
      )}
    </>
  );
}
