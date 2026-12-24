import { useQuery } from "@tanstack/react-query";
import { Lock } from "lucide-react";
import { useState } from "react";
import { Badge } from "@/components/ui/Badge";
import { Card } from "@/components/ui/Card";
import { PageHeader } from "@/components/ui/PageHeader";
import { Paged, usePages } from "@/components/ui/Paged";
import { ActionWindow, ReasonWindow } from "@/features/cash/ActionWindow";
import { BUTTON, PRIMARY } from "@/features/household/ui";
import { useOrganization } from "@/features/organization/useOrganization";
import { longDate, money2 } from "@/lib/format";
import { recordsApi } from "./recordsApi";
import type { Month } from "./types";

const nameOf = (month: string) => new Date(`${month}-01T00:00:00Z`).toLocaleDateString("en-GB", { month: "long", year: "numeric", timeZone: "UTC" });

function unfinished({ checks: c }: Month) {
  if (!c) return [];
  return [
    c.waiting > 0 && `${c.waiting} ${c.waiting === 1 ? "bill is" : "bills are"} waiting for approval`,
    c.openAdvances > 0 && `${c.openAdvances} ${c.openAdvances === 1 ? "advance is" : "advances are"} still open`,
    c.uncountedBoxes.length > 0 && `Cash not counted: ${c.uncountedBoxes.join(", ")}`,
    c.openBankLines > 0 && `${c.openBankLines} bank ${c.openBankLines === 1 ? "line is" : "lines are"} not matched`,
  ].filter((x) => x !== false);
}

function CloseWindow({ month, onClose }: { month: Month; onClose: () => void }) {
  const left = unfinished(month);
  return (
    <ActionWindow title={`Close ${nameOf(month.month)}`} note="Nothing dated in this month can be added, changed or deleted after that. You can open it again with a reason." action={left.length > 0 ? "Close anyway" : "Close month"} submit={() => recordsApi.closeMonth(month.month)} onClose={onClose}>
      {left.length > 0 ? (
        <div className="rounded-[10px] bg-warn-soft px-4 py-3 text-sm text-warn">
          <p className="font-semibold">Still unfinished:</p>
          <ul className="list-disc pl-5">{left.map((t) => <li key={t}>{t}</li>)}</ul>
        </div>
      ) : <p className="rounded-[10px] bg-good-soft px-4 py-3 text-sm font-semibold text-good">Everything in this month is finished.</p>}
    </ActionWindow>
  );
}

/** Lets the owner lock finished months. */
export function MonthsPage() {
  const { data, isError } = useQuery({ queryKey: ["months"], queryFn: recordsApi.months });
  const { has } = useOrganization();
  const [closing, setClosing] = useState<Month | null>(null);
  const [opening, setOpening] = useState<Month | null>(null);
  const pages = usePages(data ?? []);
  return (
    <>
      <PageHeader title="Month closing" note="Lock a month once its bills and cash are checked, so its figures can't change." />
      {isError && <p role="alert" className="text-sm font-semibold text-warn">The months could not be loaded.</p>}
      {data && (
        <Card label="Months">
          {data.length === 0 && <p className="text-[15px] text-muted">No month with records is over yet.</p>}
          <Paged label="Months" pages={pages}>
            <ul className="flex flex-col">
              {pages.rows.map((m) => {
                const left = unfinished(m);
                return (
                  <li key={m.month} className="flex flex-wrap items-center justify-between gap-3 border-b border-line-soft py-3 last:border-0">
                    <span className="flex min-w-0 flex-[1_1_240px] flex-col gap-0.5">
                      <span className="flex items-center gap-2 font-semibold">{nameOf(m.month)}{m.isClosed && <Badge tone="good"><Lock size={12} aria-hidden className="mr-1 inline" />Closed</Badge>}</span>
                      <span className="text-sm text-muted">{m.bills} {m.bills === 1 ? "bill" : "bills"}, {money2(m.total)}</span>
                      {left.length > 0 && <span className="text-sm text-warn">{left.join(". ")}</span>}
                      {m.history.map((h) => <span key={h.closedOn} className="text-[13px] text-muted">Closed by {h.closedBy} on {longDate(h.closedOn.slice(0, 10))}{h.reopenedOn && `. Opened again by ${h.reopenedBy} on ${longDate(h.reopenedOn.slice(0, 10))}: ${h.reason}`}</span>)}
                    </span>
                    {m.isClosed
                      ? <button type="button" aria-label={`Open ${nameOf(m.month)} again`} onClick={() => setOpening(m)} className={BUTTON}>Open again</button>
                      : has("monthClosing") && <button type="button" aria-label={`Close ${nameOf(m.month)}`} onClick={() => setClosing(m)} className={PRIMARY}>Close</button>}
                  </li>
                );
              })}
            </ul>
          </Paged>
        </Card>
      )}
      {closing && <CloseWindow month={closing} onClose={() => setClosing(null)} />}
      {opening && <ReasonWindow title={`Open ${nameOf(opening.month)} again`} note="The reason is kept with the month." action="Open month" submit={(reason) => recordsApi.reopenMonth(opening.month, reason)} onClose={() => setOpening(null)} />}
    </>
  );
}
