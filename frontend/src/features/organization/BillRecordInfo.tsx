import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import type { BillDetail } from "@/lib/types";
import { Decide } from "./Decide";
import { organizationApi } from "./organizationApi";
import type { BillRecord } from "./types";

/** Formats a moment as "3 Nov 2026, 14:05". */
export const moment = (iso: string) => new Date(iso).toLocaleString("en-GB", { day: "numeric", month: "short", year: "numeric", hour: "2-digit", minute: "2-digit" });

/** Whether a bill counts yet, with the buttons to decide. */
export function BillDecision({ bill, record }: { bill: BillDetail; record: BillRecord }) {
  if (record.status === "waiting") {
    return (
      <div role="status" className="flex flex-col gap-2 rounded-[10px] bg-warn-soft px-4 py-3 text-sm text-ink">
        <p><strong className="text-warn">Waiting for approval.</strong> It counts in no total until then.</p>
        {record.canDecide && <Decide id={bill.id} amount={bill.amount} shop={bill.merchant} />}
      </div>
    );
  }
  if (record.status === "rejected") return <p role="status" className="rounded-[10px] bg-warn-soft px-4 py-3 text-sm text-ink"><strong className="text-warn">Rejected by {record.decidedBy}:</strong> {record.rejectedReason} Editing the bill sends it for approval again.</p>;
  if (record.decidedBy && record.decidedOn) return <p className="text-sm text-muted">Approved by {record.decidedBy}, {moment(record.decidedOn)}</p>;
  return null;
}

/** Who did what to a bill, loaded when opened. */
export function BillHistory({ id }: { id: number }) {
  const [open, setOpen] = useState(false);
  const { data, isError } = useQuery({ queryKey: ["bill-history", id], queryFn: () => organizationApi.history(id), enabled: open });
  return (
    <details open={open} onToggle={(e) => setOpen(e.currentTarget.open)} className="border-t border-line-soft pt-2 text-sm">
      <summary className="cursor-pointer py-3 font-semibold">History</summary>
      {isError && <p role="alert" className="text-warn">The history could not be loaded.</p>}
      {data?.length === 0 && <p className="text-muted">Nothing was recorded before this feature was added.</p>}
      <ol aria-label="History" className="flex flex-col gap-3">
        {data?.map((c, i) => (
          <li key={i} className="flex flex-col gap-0.5">
            <span><strong className="font-semibold">{c.action}</strong> <span className="text-muted">by {c.by ?? "the app"}, {moment(c.on)}</span></span>
            {c.details?.split("\n").map((line) => <span key={line} className="break-words text-ink-2">{line}</span>)}
          </li>
        ))}
      </ol>
    </details>
  );
}
