import { SlidersHorizontal } from "lucide-react";
import { useState } from "react";
import { SelectField, TextField } from "@/components/ui/Field";
import { useQuery } from "@tanstack/react-query";
import { householdApi } from "@/features/household/householdApi";
import { PAID_FROM, useProjects } from "@/features/organization/RecordFields";
import { useOrganization } from "@/features/organization/useOrganization";
import type { Project } from "@/features/records/types";
import { useAccess } from "@/features/household/useAccess";
import { BUTTON } from "@/features/household/ui";
import { NO_FILTERS, type Dashboard, type Filters } from "@/lib/types";
import { ShopMergeWindow } from "./ShopMergeWindow";

const PAID_FROMS = [...Object.entries(PAID_FROM).map(([value, label]) => ({ value, label })), { value: "none", label: "Not recorded" }];
const STATUSES = [{ value: "waiting", label: "Waiting for approval" }, { value: "rejected", label: "Rejected" }, { value: "unpaid", label: "Not fully paid" }, { value: "overdue", label: "Overdue" }];

/** Describes the active filters for the status line. */
function describe(f: Filters, data: Dashboard, projects: Project[] | undefined) {
  const active: string[] = [];
  if (f.q.trim()) active.push(`“${f.q.trim()}”`);
  if (f.period === "custom") active.push(data.periodLabel);
  else if (f.period !== "all") active.push(data.periods.find((p) => p.value === f.period)?.label ?? f.period);
  if (f.shop) active.push(f.shop);
  if (f.lang) active.push(f.lang === "si" ? "Sinhala bills" : "English bills");
  if (f.source) active.push(f.source === "scanned" ? "read from bill" : "entered by hand");
  if (f.category) active.push(f.category);
  if (f.paidFrom) active.push(`paid from ${PAID_FROMS.find((o) => o.value === f.paidFrom)?.label.toLowerCase()}`);
  if (f.status) active.push(STATUSES.find((o) => o.value === f.status)?.label.toLowerCase() ?? f.status);
  if (f.project) active.push(projects?.find((p) => String(p.id) === f.project)?.name ?? "project");
  if (f.enteredBy) active.push(`entered by ${f.enteredBy}`);
  return active;
}

/** Search and filter controls with the result count. */
export function FilterBar({ filters, onChange, data }: { filters: Filters; onChange: (f: Filters) => void; data: Dashboard }) {
  const set = (patch: Partial<Filters>) => onChange({ ...filters, ...patch });
  const { isOrganization, hasParts, has, isViewOnly } = useOrganization();
  const projects = useProjects();
  const { data: members } = useQuery({ queryKey: ["members"], queryFn: householdApi.members, enabled: isOrganization });
  const active = describe(filters, data, projects);
  const [more, setMore] = useState(false);
  const [merging, setMerging] = useState(false);
  const { canEdit } = useAccess("expenses");
  const hidden = [filters.lang, filters.source, filters.paidFrom, filters.status, filters.project, filters.enteredBy].filter(Boolean).length;
  const phoneHidden = hidden + [filters.period !== "all", filters.shop, filters.category].filter(Boolean).length;
  const onPhone = more ? "" : "max-sm:hidden";
  const count = (n: number, className: string) => n > 0 && !more && <span className={`rounded-full bg-accent-soft px-1.5 text-xs font-bold text-accent-ink ${className}`}>{n}</span>;
  return (
    <section aria-label="Filters" className="flex flex-col gap-3 rounded-2xl border border-line bg-white p-4">
      <div className="grid grid-cols-1 items-end gap-3 sm:grid-cols-3 lg:grid-cols-[minmax(0,1.6fr)_repeat(3,minmax(0,1fr))_auto]">
        <TextField id="flt-q" label="Search" type="search" placeholder="Shop, item or bill no." value={filters.q} onChange={(e) => set({ q: e.target.value })} className="sm:col-span-3 lg:col-span-1" />
        <SelectField id="flt-period" label="Period" value={filters.period} onChange={(period) => set(period === "custom" ? { period, from: `${data.today.slice(0, 7)}-01`, to: data.today } : { period, from: "", to: "" })} options={data.periods} className={onPhone} />
        <SelectField id="flt-shop" label="Shop" value={filters.shop} onChange={(shop) => set({ shop })} options={[{ value: "", label: "All shops" }, ...data.shops.map((s) => ({ value: s, label: s }))]} className={onPhone} />
        <SelectField id="flt-category" label="Category" value={filters.category} onChange={(category) => set({ category })} options={[{ value: "", label: "All categories" }, ...data.categories.map((c) => ({ value: c, label: c }))]} className={onPhone} />
        <button type="button" aria-expanded={more} onClick={() => setMore(!more)} className={`${BUTTON} inline-flex items-center justify-center gap-2 sm:justify-self-start`}>
          <SlidersHorizontal size={17} aria-hidden />
          {more ? "Fewer filters" : "More filters"}
          {count(phoneHidden, "sm:hidden")}
          {count(hidden, "max-sm:hidden")}
        </button>
      </div>
      {(more || filters.period === "custom") && (
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-4">
          {filters.period === "custom" && (
            <>
              <TextField id="flt-from" label="From" type="date" value={filters.from} onChange={(e) => set({ from: e.target.value })} />
              <TextField id="flt-to" label="To" type="date" value={filters.to} onChange={(e) => set({ to: e.target.value })} />
            </>
          )}
          {more && (
            <>
              <SelectField id="flt-lang" label="Bill language" value={filters.lang} onChange={(lang) => set({ lang })} options={[{ value: "", label: "All" }, { value: "en", label: "English" }, { value: "si", label: "සිංහල" }]} />
              <SelectField id="flt-src" label="Source" value={filters.source} onChange={(source) => set({ source })} options={[{ value: "", label: "All" }, { value: "scanned", label: "Read from bill" }, { value: "manual", label: "Entered by hand" }]} />
              {hasParts && <SelectField id="flt-paid-from" label="Paid from" value={filters.paidFrom} onChange={(paidFrom) => set({ paidFrom })} options={[{ value: "", label: "All" }, ...PAID_FROMS]} />}
              {isOrganization && <SelectField id="flt-status" label="Status" value={filters.status} onChange={(status) => set({ status })} options={[{ value: "", label: "All" }, ...STATUSES.filter((s) => has("supplierBills") || !["unpaid", "overdue"].includes(s.value))]} />}
              {(has("projects") || isViewOnly("projects")) && <SelectField id="flt-project" label="Project" value={filters.project} onChange={(project) => set({ project })} options={[{ value: "", label: "All projects" }, ...(projects ?? []).map((p) => ({ value: String(p.id), label: p.name }))]} />}
              {isOrganization && <SelectField id="flt-entered" label="Entered by" value={filters.enteredBy} onChange={(enteredBy) => set({ enteredBy })} options={[{ value: "", label: "Everyone" }, ...(members ?? []).map((m) => ({ value: m.name, label: m.name }))]} />}
            </>
          )}
        </div>
      )}
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p role="status" className="text-sm text-ink-2">
          Showing <strong>{data.bills.length}</strong> of {data.allCount} bills
          {active.length > 0 && <span className="text-muted"> · {active.join(" · ")}</span>}
        </p>
        <div className="flex flex-wrap gap-2">
          {active.length > 0 && <button type="button" onClick={() => onChange(NO_FILTERS)} className={BUTTON}>Clear filters</button>}
          {canEdit && data.shops.length > 0 && <button type="button" onClick={() => setMerging(true)} className={BUTTON}>Merge shops{data.similarShops.length > 0 && <>{" "}<span className="ml-1 rounded-full bg-accent-soft px-1.5 text-xs font-bold text-accent-ink">{data.similarShops.length} suggested</span></>}</button>}
        </div>
      </div>
      {merging && <ShopMergeWindow suggestions={data.similarShops} onClose={() => setMerging(false)} onMerged={(names, into) => { if (names.includes(filters.shop)) set({ shop: into }); }} />}
    </section>
  );
}
