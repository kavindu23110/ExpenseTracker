import { useState } from "react";
import { SelectField, TextField } from "@/components/ui/Field";
import { ActionWindow } from "@/features/cash/ActionWindow";
import { localToday, money2 } from "@/lib/format";
import type { BillDetail } from "@/lib/types";
import { PAID_FROM, useCashOptions } from "./RecordFields";
import { organizationApi } from "./organizationApi";
import type { PaidFrom } from "./types";

/** Records money a shop gave back for a bill. */
export function RefundWindow({ bill, onClose }: { bill: BillDetail; onClose: () => void }) {
  const record = bill.record!;
  const cash = useCashOptions();
  const back = record.advanceId ? "advance" : record.cashBoxId ? `box:${record.cashBoxId}` : record.paidFrom ?? "";
  const [amount, setAmount] = useState("");
  const [date, setDate] = useState(localToday);
  const [to, setTo] = useState(back || (record.payments.length > 0 ? "bankOrCard" : ""));
  const options = [
    ...(record.advanceId ? [{ value: "advance", label: `The advance from ${record.cashBox}` }] : []),
    { value: "bankOrCard", label: PAID_FROM.bankOrCard },
    ...(record.paidFrom === "ownMoney" ? [{ value: "ownMoney", label: `Back to ${bill.paidBy}` }] : []),
    ...(cash?.boxes ?? []).map((b) => ({ value: `box:${b.id}`, label: `Cash: ${b.name}` })),
  ];
  const submit = () => organizationApi.refund(bill.id, {
    amount: Number(amount), date,
    to: to === "" ? null : to === "advance" || to.startsWith("box:") ? "pettyCash" : (to as PaidFrom),
    cashBoxId: to === "advance" ? record.cashBoxId : to.startsWith("box:") ? Number(to.slice(4)) : null,
  });
  return (
    <ActionWindow title="Record a refund" note={`Money ${bill.merchant} gave back. It lowers the spending on this bill of ${money2(bill.amount)}.`} action="Record refund" submit={submit} onClose={onClose}>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <TextField id="refund-amount" label="Amount (Rs)" type="number" min="0.01" max={bill.amount} step="any" required mono autoFocus value={amount} onChange={(e) => setAmount(e.target.value)} />
        <TextField id="refund-date" label="Date" type="date" required value={date} onChange={(e) => setDate(e.target.value)} />
      </div>
      {(back || record.payments.length > 0) && <SelectField id="refund-to" label="Where the money went" value={to} onChange={setTo} options={options} />}
    </ActionWindow>
  );
}
