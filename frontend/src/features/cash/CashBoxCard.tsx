import { useState } from "react";
import { Badge } from "@/components/ui/Badge";
import { Card } from "@/components/ui/Card";
import { BUTTON, HEADING, PRIMARY } from "@/features/household/ui";
import { useSaveAction } from "@/features/household/useSaveAction";
import { longDate, money2 } from "@/lib/format";
import { cashApi } from "./cashApi";
import { AdvanceWindow, AskTopUpWindow, BoxWindow, CountWindow, HandoverWindow, MoneyWindow } from "./BoxWindows";
import type { CashBox } from "./types";

type Window = "money" | "count" | "advance" | "ask" | "edit" | "handover";

/** One cash box: what it should hold, and what its holder and the owner can do with it. */
export function CashBoxCard({ box, boxes, me, isOwner, canApprove, onReport }: { box: CashBox; boxes: { id: number; name: string }[]; me: string; isOwner: boolean; canApprove: boolean; onReport: () => void }) {
  const [open, setOpen] = useState<Window | null>(null);
  const act = useSaveAction((action: () => Promise<unknown>) => action());
  const close = () => setOpen(null);
  const button = (window: Window, text: string, style = BUTTON) => <button type="button" onClick={() => setOpen(window)} aria-label={`${text}: ${box.name}`} className={style}>{text}</button>;
  const taking = box.handoverTo === me;
  return (
    <Card label={box.name} className="gap-3">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div className="min-w-0">
          <h2 className={`${HEADING} break-words`}>{box.name}</h2>
          <p className="text-sm text-muted">Held by {box.holder}</p>
        </div>
        {box.isClosed ? <Badge tone="neutral" large>Closed</Badge> : box.isLow && <Badge tone="bad" large>Low on cash</Badge>}
      </div>
      <div>
        <p className="font-figures text-[28px] leading-tight font-bold">{money2(box.balance)}</p>
        <p className="text-sm text-muted">Fixed amount {money2(box.fixedAmount)}{box.approvalLimit !== null && `, approval above ${money2(box.approvalLimit)}`}</p>
      </div>
      {box.waiting > 0 && <p className="text-sm font-semibold text-warn">{money2(box.waiting)} is waiting for approval.</p>}
      <p className="text-sm text-muted">{box.lastCount ? `Counted ${longDate(box.lastCount.date)} by ${box.lastCount.by}${box.lastCount.difference !== 0 ? `, ${money2(Math.abs(box.lastCount.difference))} ${box.lastCount.difference < 0 ? "missing" : "too much"}` : ", correct"}` : "Not counted yet"}</p>

      {box.handoverTo && (
        <div role="status" className="flex flex-col gap-2 rounded-[10px] bg-warn-soft px-4 py-3 text-sm">
          <p>{box.handoverCount
            ? <><strong>Being handed to {box.handoverTo}.</strong> {box.handoverCount.by} counted {money2(box.handoverCount.counted)}. {taking ? "Count it yourself before you agree." : `${box.handoverTo} has to agree.`}</>
            : <><strong>Being handed to {box.handoverTo}.</strong> The cash has to be counted first.</>}</p>
          <div className="flex flex-wrap gap-2">
            {taking && box.handoverCount && <button type="button" disabled={act.busy} onClick={() => act.run(() => cashApi.confirmHandover(box.id, box.handoverCount!.counted))} className={PRIMARY}>I agree, take over the box</button>}
            {isOwner && <button type="button" disabled={act.busy} onClick={() => act.run(() => cashApi.cancelHandover(box.id))} className={BUTTON}>Stop handover</button>}
          </div>
        </div>
      )}

      <div className="mt-auto flex flex-wrap gap-2 pt-1">
        {!box.isClosed && box.canManage && button("money", "Money in or out", PRIMARY)}
        {!box.isClosed && box.canManage && button("count", "Count cash")}
        {!box.isClosed && (box.canManage || canApprove) && button("advance", "Give an advance")}
        {!box.isClosed && box.canManage && !canApprove && button("ask", "Ask for a top-up")}
        <button type="button" onClick={onReport} aria-label={`Report: ${box.name}`} className={BUTTON}>Report</button>
      </div>
      {isOwner && (
        <div className="flex flex-wrap gap-2 border-t border-line-soft pt-3">
          {!box.isClosed && button("edit", "Edit")}
          {!box.isClosed && !box.handoverTo && button("handover", "Hand over")}
          {box.isClosed
            ? <button type="button" disabled={act.busy} aria-label={`Open again: ${box.name}`} onClick={() => act.run(() => cashApi.reopenBox(box.id))} className={BUTTON}>Open again</button>
            : <button type="button" disabled={act.busy} aria-label={`Close box: ${box.name}`} onClick={() => { if (window.confirm(`Close ${box.name}? Its records are kept.`)) act.run(() => cashApi.closeBox(box.id)); }} className={BUTTON}>Close box</button>}
          {!box.hasOpening && box.sinceTopUp.length === 0 && !box.lastCount && <button type="button" disabled={act.busy} aria-label={`Delete box: ${box.name}`} onClick={() => { if (window.confirm(`Delete ${box.name}?`)) act.run(() => cashApi.removeBox(box.id)); }} className={`${BUTTON} text-warn`}>Delete</button>}
        </div>
      )}
      {act.error && <p role="alert" className="text-sm font-semibold text-warn">{act.error}</p>}
      {open === "money" && <MoneyWindow box={box} boxes={boxes} onClose={close} />}
      {open === "count" && <CountWindow box={box} onClose={close} />}
      {open === "advance" && <AdvanceWindow box={box} onClose={close} />}
      {open === "ask" && <AskTopUpWindow box={box} onClose={close} />}
      {open === "edit" && <BoxWindow box={box} onClose={close} />}
      {open === "handover" && <HandoverWindow box={box} onClose={close} />}
    </Card>
  );
}
