import { useState } from "react";
import { CategoryIcon } from "@/components/ui/CategoryIcon";
import { money } from "@/lib/format";
import type { Dashboard } from "@/lib/types";

const SHOWN = 5;

/** The total for the current filters and the categories it went to; choosing a category filters by it. */
export function SpendingPanel({ data, category, onCategory }: { data: Dashboard; category: string; onCategory: (category: string) => void }) {
  const [all, setAll] = useState(false);
  const { summary, breakdown } = data;
  const rows = all ? breakdown : breakdown.slice(0, SHOWN);
  return (
    <section aria-label="Summary" className="flex flex-col gap-5 rounded-2xl bg-brand p-5 text-white sm:p-6">
      <div className="flex flex-col gap-1">
        <p className="text-[15px] text-white/80">Total spent · {data.periodLabel}</p>
        <p className="font-figures text-[40px] leading-none font-bold tracking-[-0.02em] break-words sm:text-[52px]">{money(summary.total)}</p>
        <p className="mt-1 text-sm text-white/80">{summary.count} {summary.count === 1 ? "bill" : "bills"}{summary.sinhalaCount > 0 && `, ${summary.sinhalaCount} in Sinhala`}</p>
      </div>
      {rows.length > 0 && (
        <ul aria-label="Spending by category" className="-mx-2 flex flex-col">
          {rows.map((b) => (
            <li key={b.name}>
              {/* A category that only items use has no bills of its own to filter by. */}
              <button type="button" aria-pressed={category === b.name} disabled={!data.categories.includes(b.name)} onClick={() => onCategory(category === b.name ? "" : b.name)} className={`flex w-full items-center gap-3 rounded-[10px] px-2 py-2 text-left ${category === b.name ? "bg-white/15" : "enabled:hover:bg-white/10"} disabled:opacity-100`}>
                <span className="text-sun"><CategoryIcon category={b.name} /></span>
                <span className="flex min-w-0 flex-1 flex-col gap-1.5">
                  <span className="flex justify-between gap-3 text-sm">
                    <span className="min-w-0 font-semibold">{b.name}</span>
                    <span className="flex-none font-figures">{money(b.amount)} <span className="inline-block w-10 text-right text-white/70">{b.share}%</span></span>
                  </span>
                  <span className="h-1.5 overflow-hidden rounded-full bg-white/15"><span className="block h-full rounded-full bg-sun" style={{ width: `${b.percent}%` }} /></span>
                </span>
              </button>
            </li>
          ))}
        </ul>
      )}
      {breakdown.length > SHOWN && <button type="button" onClick={() => setAll(!all)} className="min-h-11 self-start rounded-[10px] border border-white/35 px-3.5 text-sm font-semibold text-white hover:bg-white/10">{all ? "Show fewer" : `Show all ${breakdown.length} categories`}</button>}
    </section>
  );
}
