import { useState } from "react";
import { Card } from "@/components/ui/Card";
import { BUTTON, HEADING, PRIMARY } from "@/features/household/ui";
import { useSaveAction } from "@/features/household/useSaveAction";
import { money2 } from "@/lib/format";
import { ReasonWindow } from "./ActionWindow";
import { SpentSince } from "./BoxWindows";
import { cashApi } from "./cashApi";
import type { CashPage, TopUpRequest } from "./types";

/** Requests for more cash, with the spending behind them. */
export function TopUpRequests({ page }: { page: CashPage }) {
  const [refusing, setRefusing] = useState<TopUpRequest | null>(null);
  const act = useSaveAction((action: () => Promise<unknown>) => action());
  if (page.requests.length === 0) return null;
  return (
    <Card label="Top-up requests" className="gap-2">
      <h2 className={HEADING}>Top-up requests</h2>
      <ul className="flex flex-col">
        {page.requests.map((r) => {
          const box = page.boxes.find((b) => b.id === r.boxId);
          return (
            <li key={r.id} className="flex flex-wrap items-start justify-between gap-x-4 gap-y-2 border-b border-line-soft py-3 last:border-0">
              <div className="flex min-w-0 flex-[1_1_240px] flex-col">
                <span className="font-semibold">{money2(r.amount)} for {r.box}</span>
                <span className="text-sm text-muted">Asked for by {r.by}. The box holds {money2(r.balance)}.</span>
                {r.note && <span className="text-sm break-words">{r.note}</span>}
                {box && <SpentSince box={box} />}
              </div>
              <span className="flex flex-wrap gap-2">
                {r.canDecide && <button type="button" disabled={act.busy} aria-label={`Accept the top-up for ${r.box}`} onClick={() => act.run(() => cashApi.acceptTopUp(r.id))} className={PRIMARY}>Accept, the cash is in</button>}
                {r.canDecide && <button type="button" disabled={act.busy} aria-label={`Refuse the top-up for ${r.box}`} onClick={() => setRefusing(r)} className={BUTTON}>Refuse</button>}
                {r.isMine && <button type="button" disabled={act.busy} aria-label={`Take back the request for ${r.box}`} onClick={() => act.run(() => cashApi.takeBackTopUp(r.id))} className={BUTTON}>Take back</button>}
              </span>
            </li>
          );
        })}
      </ul>
      {act.error && <p role="alert" className="text-sm font-semibold text-warn">{act.error}</p>}
      {refusing && <ReasonWindow title={`Refuse the top-up for ${refusing.box}`} action="Refuse request" submit={(reason) => cashApi.refuseTopUp(refusing.id, reason)} onClose={() => setRefusing(null)} />}
    </Card>
  );
}
