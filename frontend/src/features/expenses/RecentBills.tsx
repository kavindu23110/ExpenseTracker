import { ChevronDown, Download, Trash2 } from "lucide-react";
import { Fragment, useState } from "react";
import { Badge } from "@/components/ui/Badge";
import { Card } from "@/components/ui/Card";
import { CategoryIcon } from "@/components/ui/CategoryIcon";
import { Paged, usePages } from "@/components/ui/Paged";
import { useFeature } from "@/features/household/useAccess";
import { BUTTON, HEADING } from "@/features/household/ui";
import { BillBin } from "@/features/organization/BillBin";
import { useOrganization } from "@/features/organization/useOrganization";
import { dayLabel, money } from "@/lib/format";
import type { Dashboard } from "@/lib/types";
import { BillDetails } from "./BillDetails";
import { ExportBills } from "./ExportBills";

/** The bills by day, newest first; each bill expands in place. */
export function RecentBills({ data, filterKey, openId, onToggle }: {
  data: Dashboard;
  /** Changes with the filters, which starts again from the first page. */
  filterKey: string;
  openId: number | null;
  onToggle: (id: number) => void;
}) {
  const canExport = useFeature("exportBills");
  const { isOrganization, isOwner } = useOrganization();
  const [showBin, setShowBin] = useState(false);
  const [exporting, setExporting] = useState(false);
  const pages = usePages(data.bills, { resetKey: filterKey, target: openId, isTarget: (b) => b.id === openId });
  return (
    <Card label="Recent bills" className="gap-3">
      <div className="flex items-center justify-between gap-3">
        <h2 className={HEADING}>Recent bills</h2>
        <span className="flex flex-wrap justify-end gap-2">
        {isOrganization && isOwner && <button type="button" onClick={() => setShowBin(true)} className={`${BUTTON} inline-flex items-center gap-2`}><Trash2 size={17} aria-hidden />Deleted bills</button>}
        {canExport && data.allCount > 0 && <button type="button" onClick={() => setExporting(true)} className={`${BUTTON} inline-flex items-center gap-2`}><Download size={17} aria-hidden />Export</button>}
        </span>
      </div>
      {showBin && <BillBin onClose={() => setShowBin(false)} />}
      {exporting && <ExportBills onClose={() => setExporting(false)} />}
      <Paged label="Recent bills" pages={pages}>
        <ul className="flex flex-col">
          {pages.rows.map((b, i) => {
            const open = b.id === openId;
            return (
              <Fragment key={b.id}>
                {b.date !== pages.rows[i - 1]?.date && <li className="border-b border-line-soft pt-4 pb-1.5 text-[13px] font-semibold text-muted first:pt-0">{dayLabel(b.date, data.today)}</li>}
                <li className="border-b border-line-soft last:border-0">
                  <button type="button" onClick={() => onToggle(b.id)} aria-expanded={open} aria-label={`${open ? "Collapse" : "Expand"} bill from ${b.merchant}`} aria-describedby={`bill-${b.id}`} className="-mx-2 flex min-h-16 w-[calc(100%+16px)] items-center gap-3 rounded-[10px] px-2 py-2.5 text-left hover:bg-soft">
                    <span className="flex size-10 flex-none items-center justify-center rounded-[10px] bg-accent-soft text-accent"><CategoryIcon category={b.category} /></span>
                    <span className="flex min-w-0 flex-1 flex-col gap-0.5">
                      <strong className="font-semibold">{b.merchant}</strong>
                      <span className="flex flex-wrap items-center gap-x-2 gap-y-1 text-sm text-muted">{b.category}, {b.itemCount} {b.itemCount === 1 ? "item" : "items"}{b.lang === "si" && <Badge tone="si" lang="si">සිංහල</Badge>}{b.scanned && <Badge tone="scan">Scanned</Badge>}{b.status !== "counted" && <Badge tone="bad">{b.status === "waiting" ? "Waiting for approval" : "Rejected"}</Badge>}{b.unpaid > 0 && b.status === "counted" && <Badge tone="bad">{b.unpaid < b.amount ? "Partly paid" : "Not paid"}</Badge>}</span>
                    </span>
                    <span id={`bill-${b.id}`} className="flex-none font-figures text-base font-semibold">{money(b.amount)}</span>
                    <ChevronDown size={18} aria-hidden className={`flex-none text-muted ${open ? "rotate-180" : ""}`} />
                  </button>
                  {open && <div className="pt-1 pb-4"><BillDetails id={b.id} categories={data.allCategories} onClose={() => onToggle(b.id)} /></div>}
                </li>
              </Fragment>
            );
          })}
        </ul>
      </Paged>
      {data.bills.length === 0 && <p className="text-[15px] text-muted">{data.allCount === 0 ? "No bills yet." : "No bills match these filters."}</p>}
    </Card>
  );
}
