import { longDate, money2 } from "@/lib/format";
import type { BillRecord } from "@/features/organization/types";
import type { BillDetail } from "@/lib/types";
import { PrintSheet } from "./PrintSheet";

type Payment = BillRecord["payments"][number];

/** A petty cash voucher on paper, with lines to sign. A supplier bill has one for each cash payment. */
export function Voucher({ bill, payment, onDone }: { bill: BillDetail; payment?: Payment; onDone: () => void }) {
  const r = bill.record!;
  const facts: [string, string | null][] = [
    ["Voucher no.", String(payment?.voucherNo ?? r.voucherNo)],
    ["Date", longDate(payment?.date ?? bill.date)],
    ["Cash box", payment?.cashBox ?? r.cashBox],
    ["Paid to", r.recipient ?? bill.merchant],
    ["Shop", r.recipient ? bill.merchant : null],
    ["Purpose", r.note ?? bill.items.map((i) => i.name).join(", ")],
    ["Category", bill.category],
    ["Bill no.", bill.billNo],
    ["Entered by", r.enteredBy],
    ["Approved by", r.status === "counted" ? r.decidedBy : null],
  ];
  return (
    <PrintSheet title="Petty cash voucher" onDone={onDone}>
      {r.status !== "counted" && <p className="pb-3 font-bold">{r.status === "waiting" ? "Not approved yet" : "Rejected"}</p>}
      <table className="w-full border-collapse">
        <tbody>
          {facts.filter(([, v]) => v).map(([label, v]) => <tr key={label} className="border-b border-gray-300 align-top"><th scope="row" className="w-40 py-2 text-left font-semibold">{label}</th><td className="py-2">{v}</td></tr>)}
          <tr className="border-b-2 border-black text-lg font-bold"><th scope="row" className="py-3 text-left">Amount</th><td className="py-3">{money2(payment?.amount ?? bill.amount)}{payment ? payment.amount !== bill.amount && <span className="text-sm font-normal"> of a bill of {money2(bill.amount)}</span> : r.refunded > 0 && <span className="text-sm font-normal"> after {money2(r.refunded)} was given back</span>}</td></tr>
        </tbody>
      </table>
      <div className="flex gap-8 pt-20">
        {["Received by", "Paid by", "Approved by"].map((who) => <p key={who} className="flex-1 border-t border-black pt-1 text-sm">{who}</p>)}
      </div>
    </PrintSheet>
  );
}
