import { useState } from "react";
import { Card } from "@/components/ui/Card";
import { BUTTON, HEADING } from "@/features/household/ui";
import { longDate, money2 } from "@/lib/format";
import { ActionWindow, ReasonWindow } from "./ActionWindow";
import { AmountField } from "./BoxWindows";
import { cashApi } from "./cashApi";
import type { CashAdvance } from "./types";

function SettleWindow({ advance: a, onClose }: { advance: CashAdvance; onClose: () => void }) {
  const left = Math.max(0, Math.round((a.amount - a.spent) * 100) / 100);
  const [returned, setReturned] = useState(String(left));
  const note = a.spent > a.amount ? `${a.member} spent ${money2(a.spent - a.amount)} more than the advance. It goes to "To pay back".` : `The receipts add up to ${money2(a.spent)}, so ${money2(left)} should come back.`;
  return (
    <ActionWindow title={`Settle ${a.member}'s advance`} note={note} action="Settle advance" submit={() => cashApi.settleAdvance(a.id, Number(returned))} onClose={onClose}>
      <AmountField id="settle-returned" label="Change returned (Rs)" min="0" value={returned} onChange={setReturned} />
    </ActionWindow>
  );
}

function Row({ advance: a, children }: { advance: CashAdvance; children?: React.ReactNode }) {
  return (
    <li className="flex flex-wrap items-center justify-between gap-x-4 gap-y-2 border-b border-line-soft py-3 last:border-0">
      <span className="flex min-w-0 flex-[1_1_240px] flex-col">
        <span className="font-semibold break-words">{a.member}: {a.purpose}</span>
        <span className="text-sm text-muted">{money2(a.amount)} from {a.box}, {longDate(a.date)}</span>
        <span className="text-sm">{money2(a.spent)} spent{a.settledOn ? `, settled ${longDate(a.settledOn)}` : `, ${money2(Math.max(0, a.amount - a.spent))} left`}</span>
        {a.waiting > 0 && <span className="text-sm font-semibold text-warn">{money2(a.waiting)} is waiting for approval</span>}
      </span>
      {children}
    </li>
  );
}

/** Cash given to members, and the settled advances below. */
export function CashAdvances({ advances }: { advances: CashAdvance[] }) {
  const [settling, setSettling] = useState<CashAdvance | null>(null);
  const [reopening, setReopening] = useState<CashAdvance | null>(null);
  if (advances.length === 0) return null;
  const open = advances.filter((a) => !a.settledOn);
  const settled = advances.filter((a) => a.settledOn);
  return (
    <Card label="Advances" className="gap-2">
      <h2 className={HEADING}>Advances</h2>
      <p className="text-[13px] text-muted">Add each receipt as a bill and pick the advance under &quot;Paid from&quot;.</p>
      {open.length === 0 && <p className="text-sm text-muted">No open advances.</p>}
      <ul className="flex flex-col">
        {open.map((a) => <Row key={a.id} advance={a}>{a.canManage && <button type="button" aria-label={`Settle ${a.member}'s advance for ${a.purpose}`} onClick={() => setSettling(a)} className={BUTTON}>Settle</button>}</Row>)}
      </ul>
      {settled.length > 0 && (
        <details>
          <summary className="cursor-pointer py-3 text-sm font-semibold">Settled advances ({settled.length})</summary>
          <ul className="flex flex-col">
            {settled.map((a) => <Row key={a.id} advance={a}>{a.canManage && <button type="button" aria-label={`Open ${a.member}'s advance for ${a.purpose} again`} onClick={() => setReopening(a)} className={BUTTON}>Open again</button>}</Row>)}
          </ul>
        </details>
      )}
      {settling && <SettleWindow advance={settling} onClose={() => setSettling(null)} />}
      {reopening && <ReasonWindow title={`Open ${reopening.member}'s advance again`} note="The change that was handed in goes back out of the box." action="Open again" submit={(reason) => cashApi.reopenAdvance(reopening.id, reason)} onClose={() => setReopening(null)} />}
    </Card>
  );
}
