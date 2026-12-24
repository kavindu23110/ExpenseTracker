import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { Badge } from "@/components/ui/Badge";
import { Card } from "@/components/ui/Card";
import { PageHeader } from "@/components/ui/PageHeader";
import { Paged, usePages } from "@/components/ui/Paged";
import { HEADING, PRIMARY } from "@/features/household/ui";
import { useAccess } from "@/features/household/useAccess";
import { longDate, money2 } from "@/lib/format";
import { PayWindow } from "./PayWindow";
import { recordsApi } from "./recordsApi";
import type { UnpaidBill } from "./types";

const AGES = [["notDue", "Not due yet"], ["to30", "Up to 30 days late"], ["to60", "31 to 60 days late"], ["older", "Later than that"]] as const;

function List({ bills }: { bills: UnpaidBill[] }) {
  const { canEdit } = useAccess("expenses");
  const [paying, setPaying] = useState<UnpaidBill | null>(null);
  const pages = usePages(bills);
  return (
    <Card label="Bills to pay" className="gap-2">
      <h2 className={HEADING}>Bills to pay</h2>
      <Paged label="Bills to pay" pages={pages}>
        <ul className="flex flex-col">
          {pages.rows.map((b) => (
            <li key={b.id} className="flex flex-wrap items-center justify-between gap-x-4 gap-y-2 border-b border-line-soft py-3 last:border-0">
              <span className="flex min-w-0 flex-[1_1_120px] flex-col gap-0.5">
                <span className="flex flex-wrap items-center gap-2 font-semibold">{b.supplier}{b.age !== "notDue" && <Badge tone="bad">Overdue</Badge>}</span>
                <span className="text-sm text-muted">Due {longDate(b.dueOn)}{b.billNo && `, no. ${b.billNo}`}</span>
              </span>
              <span className="flex flex-col items-end"><span className="font-figures font-semibold">{money2(b.unpaid)}</span>{b.unpaid !== b.amount && <span className="text-[13px] text-muted">of {money2(b.amount)}</span>}</span>
              {canEdit && <button type="button" aria-label={`Pay ${b.supplier}, ${money2(b.unpaid)}`} onClick={() => setPaying(b)} className={PRIMARY}>Pay</button>}
            </li>
          ))}
        </ul>
      </Paged>
      {paying && <PayWindow bill={paying} onClose={() => setPaying(null)} />}
    </Card>
  );
}

/** The supplier bills that still have to be paid, by how late they are. */
export function ToPayPage() {
  const { data, isError } = useQuery({ queryKey: ["unpaid"], queryFn: recordsApi.unpaid });
  const total = (age?: string) => data?.filter((b) => !age || b.age === age).reduce((sum, b) => sum + b.unpaid, 0) ?? 0;
  return (
    <>
      <PageHeader title="To pay" note="Add a bill and choose “Not paid yet” under “Paid from”. It counts as spending on its own date." />
      {isError && <p role="alert" className="text-sm font-semibold text-warn">The bills could not be loaded.</p>}
      {data?.length === 0 && <Card><p className="text-[15px] text-muted">Nothing to pay.</p></Card>}
      {!!data?.length && (
        <>
          <Card label="Totals" className="gap-3">
            <p><span className="text-sm text-muted">To pay in total</span><br /><strong className="font-figures text-[28px] leading-tight">{money2(total())}</strong></p>
            <dl className="grid grid-cols-2 gap-3 lg:grid-cols-4">
              {AGES.map(([age, name]) => <div key={age}><dt className="text-[13px] text-muted">{name}</dt><dd className={`font-figures font-semibold ${age !== "notDue" && total(age) > 0 ? "text-warn" : ""}`}>{money2(total(age))}</dd></div>)}
            </dl>
          </Card>
          <List bills={data} />
        </>
      )}
    </>
  );
}
