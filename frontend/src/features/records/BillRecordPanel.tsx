import { Printer, X } from "lucide-react";
import { useState } from "react";
import { Voucher } from "@/features/cash/Voucher";
import { BUTTON, ICON_BUTTON, PRIMARY } from "@/features/household/ui";
import { useSaveAction } from "@/features/household/useSaveAction";
import { PAID_FROM } from "@/features/organization/RecordFields";
import { RefundWindow } from "@/features/organization/RefundWindow";
import type { BillRecord } from "@/features/organization/types";
import { useOrganization } from "@/features/organization/useOrganization";
import { longDate, money2 } from "@/lib/format";
import type { BillDetail } from "@/lib/types";
import { AttachmentList } from "./AttachmentList";
import { CreditWindow, PayWindow } from "./PayWindow";
import { recordsApi } from "./recordsApi";

/** A bill's payments and files, and what can be done with them. */
export function BillRecordPanel({ bill, record, canEdit }: { bill: BillDetail; record: BillRecord; canEdit: boolean }) {
  const [open, setOpen] = useState<"pay" | "credit" | "refund" | "print" | null>(null);
  const [voucher, setVoucher] = useState<BillRecord["payments"][number] | null>(null);
  const { has } = useOrganization();
  const remove = useSaveAction((payment: number) => recordsApi.removePayment(bill.id, payment));
  const close = () => setOpen(null);
  const counted = record.status === "counted";
  const owed = { id: bill.id, supplier: bill.merchant, unpaid: record.unpaid };
  const canPay = canEdit && counted && record.unpaid > 0 && has("supplierBills");
  const paid = record.payments.some((p) => p.amount > 0) || !record.extra.dueOn;
  return (
    <div className="flex flex-col gap-3">
      {record.extra.dueOn && <p role="status" className={`rounded-[10px] px-4 py-3 text-sm font-semibold ${record.unpaid > 0 ? "bg-warn-soft text-warn" : "bg-good-soft text-good"}`}>{record.unpaid > 0 ? `${money2(record.unpaid)} still to pay, due ${longDate(record.extra.dueOn)}` : "Paid in full"}</p>}
      {(record.extra.dueOn ? record.payments.length > 0 : record.payments.length > 1) && (
        <ul aria-label="Payments" className="flex flex-col text-sm">
          {record.payments.map((p) => (
            <li key={p.id} className="flex min-h-11 items-center justify-between gap-3 border-b border-line-soft last:border-0">
              <span>{longDate(p.date)}, {p.amount < 0 ? "refund to" : "from"} {p.cashBox ?? PAID_FROM[p.from].toLowerCase()}{p.voucherNo && `, voucher ${p.voucherNo}`}</span>
              <span className="flex items-center gap-1 font-figures">{money2(p.amount)}
                {record.extra.dueOn && p.voucherNo && p.amount > 0 && <button type="button" aria-label={`Print voucher ${p.voucherNo}`} onClick={() => setVoucher(p)} className={ICON_BUTTON}><Printer size={17} aria-hidden /></button>}
                {canEdit && has("supplierBills") && record.extra.dueOn && p.amount > 0 && <button type="button" aria-label={`Remove the payment of ${money2(p.amount)}`} disabled={remove.busy} onClick={() => { if (window.confirm(`Remove the payment of ${money2(p.amount)}?`)) remove.run(p.id); }} className={ICON_BUTTON}><X size={17} aria-hidden /></button>}
              </span>
            </li>
          ))}
        </ul>
      )}
      {remove.error && <p role="alert" className="text-sm font-semibold text-warn">{remove.error}</p>}
      <div className="flex flex-wrap gap-2 empty:hidden">
        {canPay && <button type="button" onClick={() => setOpen("pay")} className={PRIMARY}>Record a payment</button>}
        {canPay && <button type="button" onClick={() => setOpen("credit")} className={BUTTON}>Credit note</button>}
        {canEdit && counted && paid && bill.amount > 0 && <button type="button" onClick={() => setOpen("refund")} className={BUTTON}>Record a refund</button>}
        {record.voucherNo && !record.extra.dueOn && <button type="button" onClick={() => setOpen("print")} className={`${BUTTON} inline-flex items-center gap-2`}><Printer size={17} aria-hidden />Print voucher</button>}
      </div>
      {has("notesAndFiles") || record.files.length > 0 ? <AttachmentList kind="bills" id={bill.id} files={record.files} canEdit={canEdit && has("notesAndFiles")} /> : null}
      {open === "pay" && <PayWindow bill={owed} onClose={close} />}
      {open === "credit" && <CreditWindow bill={owed} onClose={close} />}
      {open === "refund" && <RefundWindow bill={bill} onClose={close} />}
      {voucher && <Voucher bill={bill} payment={voucher} onDone={() => setVoucher(null)} />}
      {open === "print" && <Voucher bill={bill} onDone={close} />}
    </div>
  );
}
