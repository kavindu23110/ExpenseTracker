import { useState } from "react";
import { Card } from "@/components/ui/Card";
import { SelectField, TextField } from "@/components/ui/Field";
import { BUTTON, HEADING } from "@/features/household/ui";
import { localToday, money2 } from "@/lib/format";
import { ActionWindow } from "./ActionWindow";
import { AmountField } from "./BoxWindows";
import { cashApi } from "./cashApi";
import type { CashPage } from "./types";

type Owed = CashPage["owed"][number];

function PayBackWindow({ owed, sources, onClose }: { owed: Owed; sources: { value: string; label: string }[]; onClose: () => void }) {
  const [amount, setAmount] = useState(String(owed.amount));
  const [from, setFrom] = useState(sources[0].value);
  const [date, setDate] = useState(localToday);
  return (
    <ActionWindow title={`Pay ${owed.member} back`} note="Their bills stay as they are, so nothing is counted twice." action="Record payment" submit={() => cashApi.payBack({ member: owed.member, amount: Number(amount), boxId: from ? Number(from) : null, date })} onClose={onClose}>
      <SelectField id="back-from" label="Paid from" value={from} onChange={setFrom} options={sources} />
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <AmountField id="back-amount" value={amount} onChange={setAmount} />
        <TextField id="back-date" label="Date" type="date" required value={date} onChange={(e) => setDate(e.target.value)} />
      </div>
    </ActionWindow>
  );
}

/** What the organization owes members who paid with their own money. */
export function ToPayBack({ page }: { page: CashPage }) {
  const [paying, setPaying] = useState<Owed | null>(null);
  if (page.owed.length === 0) return null;
  const sources = [...page.boxes.filter((b) => b.canManage && !b.isClosed).map((b) => ({ value: String(b.id), label: `Cash: ${b.name}` })), ...(page.paysFromBank ? [{ value: "", label: "Bank" }] : [])];
  return (
    <Card label="To pay back" className="gap-2">
      <h2 className={HEADING}>To pay back</h2>
      <p className="text-[13px] text-muted">Bills members paid with their own money, and advances they overspent.</p>
      <ul className="flex flex-col">
        {page.owed.map((o) => (
          <li key={o.member} className="flex min-h-14 flex-wrap items-center justify-between gap-3 border-b border-line-soft py-2 last:border-0">
            <span><span className="font-semibold">{o.member}</span>{o.amount < 0 && <span className="text-sm text-warn"> got too much back</span>}</span>
            <span className="flex items-center gap-3">
              <span className="font-figures font-semibold">{money2(Math.abs(o.amount))}</span>
              {o.amount > 0 && sources.length > 0 && <button type="button" aria-label={`Pay ${o.member} back`} onClick={() => setPaying(o)} className={BUTTON}>Pay back</button>}
            </span>
          </li>
        ))}
      </ul>
      {paying && <PayBackWindow owed={paying} sources={sources} onClose={() => setPaying(null)} />}
    </Card>
  );
}
