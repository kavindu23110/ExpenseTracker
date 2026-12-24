import { useState } from "react";
import { SelectField, TextField } from "@/components/ui/Field";
import { ActionWindow } from "@/features/cash/ActionWindow";
import { AmountField } from "@/features/cash/BoxWindows";
import { useCashOptions } from "@/features/organization/RecordFields";
import { localToday, money2 } from "@/lib/format";
import { recordsApi } from "./recordsApi";

type Props = { bill: { id: number; supplier: string; unpaid: number }; onClose: () => void };

/** Records a payment to a supplier, in full or in part. */
export function PayWindow({ bill, onClose }: Props) {
  const cash = useCashOptions();
  const [amount, setAmount] = useState(String(bill.unpaid));
  const [date, setDate] = useState(localToday);
  const [from, setFrom] = useState("bankOrCard");
  const submit = () => recordsApi.pay(bill.id, { amount: Number(amount), date, from: from === "bankOrCard" ? from : "pettyCash", cashBoxId: from === "bankOrCard" ? null : Number(from) });
  return (
    <ActionWindow title={`Pay ${bill.supplier}`} note={`${money2(bill.unpaid)} still has to be paid. Pay less to record a part payment.`} action="Record payment" submit={submit} onClose={onClose}>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <AmountField id="pay-amount" value={amount} onChange={setAmount} />
        <TextField id="pay-date" label="Date" type="date" required value={date} onChange={(e) => setDate(e.target.value)} />
        <SelectField id="pay-from" label="Paid from" value={from} onChange={setFrom} options={[{ value: "bankOrCard", label: "Bank or card" }, ...(cash?.boxes ?? []).map((b) => ({ value: String(b.id), label: `Cash: ${b.name}` }))]} />
      </div>
    </ActionWindow>
  );
}

/** Records a credit note, which lowers what is owed and what was spent. */
export function CreditWindow({ bill, onClose }: Props) {
  const [amount, setAmount] = useState("");
  const [date, setDate] = useState(localToday);
  const [number, setNumber] = useState("");
  return (
    <ActionWindow title={`Credit note from ${bill.supplier}`} note={`It lowers the ${money2(bill.unpaid)} still owed, and the spending.`} action="Record credit note" submit={() => recordsApi.credit(bill.id, { amount: Number(amount), date, number })} onClose={onClose}>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <AmountField id="credit-amount" value={amount} onChange={setAmount} />
        <TextField id="credit-date" label="Date" type="date" required value={date} onChange={(e) => setDate(e.target.value)} />
        <TextField id="credit-number" label="Credit note no. (optional)" maxLength={50} autoComplete="off" value={number} onChange={(e) => setNumber(e.target.value)} />
      </div>
    </ActionWindow>
  );
}
