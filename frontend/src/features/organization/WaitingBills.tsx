import { useQuery } from "@tanstack/react-query";
import { Card } from "@/components/ui/Card";
import { HEADING } from "@/features/household/ui";
import { money2, shortDate } from "@/lib/format";
import { Decide } from "./Decide";
import { organizationApi } from "./organizationApi";
import { useOrganization } from "./useOrganization";

/** The bills waiting for the owner or an approver. */
export function WaitingBills({ onOpen }: { onOpen: (id: number) => void }) {
  const { canApprove } = useOrganization();
  const { data } = useQuery({ queryKey: ["waiting-bills"], queryFn: organizationApi.waiting, enabled: canApprove });
  if (!canApprove || !data?.length) return null;
  return (
    <Card label="Waiting for approval" className="gap-3">
      <div className="flex flex-col gap-1">
        <h2 className={HEADING}>Waiting for approval</h2>
        <p className="text-[13px] text-muted">These are above the approval limit and count in no total until they are approved.</p>
      </div>
      <ul className="flex flex-col">
        {data.map((b) => (
          <li key={b.id} className="flex flex-wrap items-center justify-between gap-x-4 gap-y-2 border-b border-line-soft py-3 last:border-0 last:pb-0">
            <button type="button" onClick={() => onOpen(b.id)} aria-label={`Show the bill from ${b.merchant}`} className="flex min-h-11 min-w-0 flex-[1_1_220px] flex-col text-left hover:underline">
              <span className="font-semibold">{b.merchant} · <span className="font-figures">{money2(b.amount)}</span></span>
              <span className="text-sm text-muted">{b.category}, {shortDate(b.date)}{b.enteredBy && `, entered by ${b.enteredBy}`}</span>
            </button>
            {b.canDecide ? <Decide id={b.id} amount={b.amount} shop={b.merchant} /> : <span className="text-sm text-muted">Someone else has to approve your own bill.</span>}
          </li>
        ))}
      </ul>
    </Card>
  );
}
