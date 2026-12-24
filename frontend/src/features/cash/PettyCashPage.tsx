import { useQuery } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { use, useRef, useState } from "react";
import { Card } from "@/components/ui/Card";
import { PageHeader } from "@/components/ui/PageHeader";
import type { Member } from "@/features/household/types";
import { PRIMARY } from "@/features/household/ui";
import { useCashOptions } from "@/features/organization/RecordFields";
import { useOrganization } from "@/features/organization/useOrganization";
import { ViewOnlyContext } from "@/features/organization/ViewOnly";
import { BoxWindow } from "./BoxWindows";
import { CashAdvances } from "./CashAdvances";
import { cashApi } from "./cashApi";
import { CashBoxCard } from "./CashBoxCard";
import { CashReportCard } from "./CashReportCard";
import { TopUpRequests } from "./TopUpRequests";
import { ToPayBack } from "./ToPayBack";
import type { CashPage } from "./types";

/** The page without anything that changes it, for when the plan no longer includes petty cash. */
const toView = (page: CashPage): CashPage => ({
  ...page, paysFromBank: false,
  boxes: page.boxes.map((b) => ({ ...b, canManage: false, handoverTo: null })),
  advances: page.advances.map((a) => ({ ...a, canManage: false })),
  requests: page.requests.map((r) => ({ ...r, canDecide: false, isMine: false })),
});

/** The organization's cash boxes, advances, money to pay back and reports. */
export function PettyCashPage({ user }: { user: Member }) {
  const onlyViewing = use(ViewOnlyContext);
  const { data, isError } = useQuery({ queryKey: ["cash"], queryFn: cashApi.page, select: onlyViewing ? toView : undefined });
  const { canApprove } = useOrganization();
  // Every open box, as cash can also go to a box somebody else holds.
  const openBoxes = useCashOptions()?.boxes ?? [];
  const [adding, setAdding] = useState(false);
  const [reportOn, setReportOn] = useState<number | null>(null);
  const report = useRef<HTMLDivElement>(null);
  const boxes = data?.boxes ?? [];
  const reported = boxes.find((b) => b.id === reportOn) ?? boxes[0];
  const nothing = data && boxes.length === 0 && data.advances.length === 0 && data.owed.length === 0;
  return (
    <>
      <PageHeader title="Petty cash" note="Record cash spending as a normal bill and pick the box under “Paid from”. The balances follow from the records.">
        {user.isOwner && <button type="button" onClick={() => setAdding(true)} className={`${PRIMARY} inline-flex items-center gap-2`}><Plus size={18} aria-hidden />New cash box</button>}
      </PageHeader>
      {isError && <p role="alert" className="text-sm font-semibold text-warn">Petty cash could not be loaded.</p>}
      {!data && !isError && <p role="status" className="text-sm text-muted">Loading…</p>}
      {nothing && <Card label="No cash boxes"><p className="text-[15px] text-muted">{user.isOwner ? "No cash boxes yet. Add the first one, then record its opening cash." : "Nothing here for you yet. You see a box when you look after it, and your own advances and money to get back."}</p></Card>}
      {data && <TopUpRequests page={data} />}
      {boxes.length > 0 && (
        <div className="grid grid-cols-1 gap-5 lg:grid-cols-2">
          {boxes.map((b) => <CashBoxCard key={b.id} box={b} boxes={openBoxes} me={user.name} isOwner={user.isOwner} canApprove={canApprove} onReport={() => { setReportOn(b.id); report.current?.scrollIntoView({ behavior: "smooth" }); }} />)}
        </div>
      )}
      {data && <CashAdvances advances={data.advances} />}
      {data && <ToPayBack page={data} />}
      {reported && <div ref={report}><CashReportCard boxes={boxes} boxId={reported.id} onBox={setReportOn} /></div>}
      {adding && <BoxWindow onClose={() => setAdding(false)} />}
    </>
  );
}
