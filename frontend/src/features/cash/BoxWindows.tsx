import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { SelectField, TextField } from "@/components/ui/Field";
import { householdApi } from "@/features/household/householdApi";
import { localToday, money2, num2 } from "@/lib/format";
import { ActionWindow } from "./ActionWindow";
import { cashApi } from "./cashApi";
import type { CashBox } from "./types";

type Props = { box: CashBox; onClose: () => void };
type AmountProps = { id: string; label?: string; value: string; onChange: (value: string) => void; min?: string; required?: boolean };

const optional = (text: string) => (text.trim() === "" ? null : Number(text));
const toFixed = (box: CashBox) => Math.max(0, Math.round((box.fixedAmount - box.balance) * 100) / 100);

/** An amount of money to type in. */
export function AmountField({ id, label = "Amount (Rs)", value, onChange, min = "0.01", required = true }: AmountProps) {
  return <TextField id={id} label={label} type="number" min={min} step="any" required={required} mono value={value} onChange={(e) => onChange(e.target.value)} />;
}

/** Picks a member of the organization. */
export function MemberSelect({ id, label, value, onChange, except }: { id: string; label: string; value: string; onChange: (name: string) => void; except?: string }) {
  const { data } = useQuery({ queryKey: ["members"], queryFn: householdApi.members });
  return <SelectField id={id} label={label} value={value} onChange={onChange} options={[{ value: "", label: "Choose a member" }, ...(data ?? []).filter((m) => m.name !== except).map((m) => ({ value: m.name, label: m.name }))]} />;
}

/** Opens a box, or changes one. */
export function BoxWindow({ box, onClose }: { box?: CashBox; onClose: () => void }) {
  const [name, setName] = useState(box?.name ?? "");
  const [holder, setHolder] = useState(box?.holder ?? "");
  const [fixed, setFixed] = useState(box ? String(box.fixedAmount) : "");
  const [limit, setLimit] = useState(box?.approvalLimit?.toString() ?? "");
  const [low, setLow] = useState(box?.lowAt?.toString() ?? "");
  const submit = () => {
    const saved = { name, holder, fixedAmount: Number(fixed), approvalLimit: optional(limit), lowAt: optional(low) };
    return box ? cashApi.changeBox(box.id, saved) : cashApi.addBox(saved);
  };
  return (
    <ActionWindow title={box ? `Edit ${box.name}` : "New cash box"} note={box ? undefined : "Its holder records money in and out, advances and counts."} action={box ? "Save box" : "Add box"} submit={submit} onClose={onClose}>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <TextField id="box-name" label="Name" required autoFocus data-capitalise maxLength={50} autoComplete="off" placeholder="Front Desk" value={name} onChange={(e) => setName(e.target.value)} />
        {!box && <MemberSelect id="box-holder" label="Holder" value={holder} onChange={setHolder} />}
        <AmountField id="box-fixed" label="Fixed amount (Rs)" value={fixed} onChange={setFixed} />
        <AmountField id="box-limit" label="Needs approval above (Rs)" min="0" required={false} value={limit} onChange={setLimit} />
        <AmountField id="box-low" label="Warn when it falls to (Rs)" min="0" required={false} value={low} onChange={setLow} />
      </div>
      <p className="text-[13px] text-muted">The fixed amount is what a top-up brings the box back to. Leave the other two blank for no limit and no warning.</p>
    </ActionWindow>
  );
}

const MONEY = { opening: "Opening cash", topUp: "Top-up", returnedToBank: "Returned to the bank", transfer: "Move to another box" };
type Kind = keyof typeof MONEY;

/** Puts money into a box, takes it out, or moves it to another one. */
export function MoneyWindow({ box, boxes, onClose }: Props & { boxes: { id: number; name: string }[] }) {
  const others = boxes.filter((b) => b.id !== box.id);
  const kinds = (Object.keys(MONEY) as Kind[]).filter((k) => (k !== "opening" || !box.hasOpening) && (k !== "transfer" || others.length > 0));
  const [kind, setKind] = useState<Kind>(kinds[0]);
  const [amount, setAmount] = useState("");
  const [to, setTo] = useState(String(others[0]?.id ?? ""));
  const [date, setDate] = useState(localToday);
  const [note, setNote] = useState("");
  const submit = () => kind === "transfer"
    ? cashApi.transfer(box.id, { toBoxId: Number(to), amount: Number(amount), date, note })
    : cashApi.money(box.id, { kind, amount: Number(amount), date, note });
  const short = toFixed(box);
  return (
    <ActionWindow title={`Money in or out: ${box.name}`} note={`It should hold ${money2(box.balance)} now.`} action="Save" submit={submit} onClose={onClose}>
      <SelectField id="money-kind" label="What for" value={kind} onChange={(k) => setKind(k as Kind)} options={kinds.map((k) => ({ value: k, label: MONEY[k] }))} />
      {kind === "transfer" && <SelectField id="money-to" label="To" value={to} onChange={setTo} options={others.map((b) => ({ value: String(b.id), label: b.name }))} />}
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <AmountField id="money-amount" value={amount} onChange={setAmount} />
        <TextField id="money-date" label="Date" type="date" required value={date} onChange={(e) => setDate(e.target.value)} />
      </div>
      {(kind === "topUp" || kind === "opening") && short > 0 && <button type="button" onClick={() => setAmount(String(short))} className="min-h-11 self-start text-sm font-semibold text-accent-ink underline">Top up to the fixed amount: {money2(short)}</button>}
      {kind === "topUp" && <SpentSince box={box} />}
      <TextField id="money-note" label="Note (optional)" maxLength={300} autoComplete="off" value={note} onChange={(e) => setNote(e.target.value)} />
    </ActionWindow>
  );
}

/** What was spent from a box since its last top-up. */
export function SpentSince({ box }: { box: CashBox }) {
  if (box.sinceTopUp.length === 0) return null;
  return (
    <details className="text-sm">
      <summary className="cursor-pointer py-3 font-semibold">{money2(-box.sinceTopUp.reduce((sum, l) => sum + l.amount, 0))} out since the last top-up</summary>
      <ul className="flex max-h-60 flex-col overflow-y-auto">
        {box.sinceTopUp.map((l, i) => <li key={i} className="flex justify-between gap-3 border-b border-line-soft py-1.5 last:border-0"><span className="min-w-0 break-words">{l.voucher && `No. ${l.voucher}, `}{l.text}</span><span className="flex-none font-figures">{num2(-l.amount)}</span></li>)}
      </ul>
    </details>
  );
}

const NOTES = [5000, 1000, 500, 100, 50, 20, 10, 5, 2, 1];

/** Records what is really in a box, as a total or by notes and coins. */
export function CountWindow({ box, onClose }: Props) {
  const [pieces, setPieces] = useState<Record<number, string>>({});
  const [total, setTotal] = useState("");
  const [reason, setReason] = useState("");
  const setPiece = (note: number, count: string) => {
    const next = { ...pieces, [note]: count };
    setPieces(next);
    setTotal(String(NOTES.reduce((sum, n) => sum + n * (Number(next[n]) || 0), 0)));
  };
  const difference = total === "" ? 0 : Math.round((Number(total) - box.balance) * 100) / 100;
  return (
    <ActionWindow title={`Count the cash: ${box.name}`} note={`It should hold ${money2(box.balance)}.`} action="Save count" submit={() => cashApi.count(box.id, Number(total), reason)} onClose={onClose}>
      <details className="text-sm">
        <summary className="cursor-pointer py-3 font-semibold">Add up notes and coins</summary>
        <div className="grid grid-cols-2 gap-x-3 gap-y-2 pt-1 sm:grid-cols-3">
          {NOTES.map((n) => <TextField key={n} id={`count-${n}`} label={`Rs ${num2(n).slice(0, -3)} ×`} type="number" min="0" step="1" mono value={pieces[n] ?? ""} onChange={(e) => setPiece(n, e.target.value)} />)}
        </div>
      </details>
      <AmountField id="count-total" label="Cash in the box (Rs)" min="0" value={total} onChange={(v) => { setTotal(v); setPieces({}); }} />
      {difference !== 0 && (
        <>
          <p role="status" className="text-sm font-semibold text-warn">{difference < 0 ? `${money2(-difference)} is missing.` : `${money2(difference)} too much.`}</p>
          <TextField id="count-reason" label="Reason" required maxLength={300} autoComplete="off" value={reason} onChange={(e) => setReason(e.target.value)} />
        </>
      )}
    </ActionWindow>
  );
}

/** Gives cash to a member to spend. */
export function AdvanceWindow({ box, onClose }: Props) {
  const [member, setMember] = useState("");
  const [amount, setAmount] = useState("");
  const [date, setDate] = useState(localToday);
  const [purpose, setPurpose] = useState("");
  return (
    <ActionWindow title={`Give an advance from ${box.name}`} note="The member adds the receipts as bills paid from this advance, then hands back the change." action="Give advance" submit={() => cashApi.giveAdvance(box.id, { member, amount: Number(amount), date, purpose })} onClose={onClose}>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <MemberSelect id="advance-member" label="To" value={member} onChange={setMember} />
        <AmountField id="advance-amount" value={amount} onChange={setAmount} />
        <TextField id="advance-purpose" label="What for" required maxLength={300} autoComplete="off" value={purpose} onChange={(e) => setPurpose(e.target.value)} />
        <TextField id="advance-date" label="Date" type="date" required value={date} onChange={(e) => setDate(e.target.value)} />
      </div>
    </ActionWindow>
  );
}

/** Asks the owner or an approver for more cash. */
export function AskTopUpWindow({ box, onClose }: Props) {
  const [amount, setAmount] = useState(() => String(toFixed(box) || ""));
  const [note, setNote] = useState("");
  return (
    <ActionWindow title={`Ask for a top-up: ${box.name}`} note={`It holds ${money2(box.balance)} of its fixed ${money2(box.fixedAmount)}.`} action="Send request" submit={() => cashApi.askTopUp(box.id, Number(amount), note)} onClose={onClose}>
      <AmountField id="ask-amount" value={amount} onChange={setAmount} />
      <TextField id="ask-note" label="Note (optional)" maxLength={300} autoComplete="off" value={note} onChange={(e) => setNote(e.target.value)} />
      <SpentSince box={box} />
    </ActionWindow>
  );
}

/** Picks who looks after a box next. */
export function HandoverWindow({ box, onClose }: Props) {
  const [to, setTo] = useState("");
  return (
    <ActionWindow title={`Hand over ${box.name}`} note={`The cash has to be counted next. ${box.holder} stays the holder until the new one agrees with the count.`} action="Start handover" submit={() => cashApi.startHandover(box.id, to)} onClose={onClose}>
      <MemberSelect id="handover-to" label="New holder" value={to} onChange={setTo} except={box.holder} />
    </ActionWindow>
  );
}
