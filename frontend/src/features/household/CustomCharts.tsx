import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { Card } from "@/components/ui/Card";
import { useDebounced } from "@/features/expenses/useDebounced";
import { money } from "@/lib/format";
import { api } from "@/lib/api";
import { NO_FILTERS } from "@/lib/types";
import { householdApi } from "./householdApi";
import { useAccess } from "./useAccess";
import type { ChartDesign, ChartPoint, CustomChart } from "./types";
import { BUTTON, HEADING, INPUT, LABEL, PRIMARY } from "./ui";

const MEASURES = [["amount", "Money spent"], ["bills", "Number of bills"], ["qty", "Quantity bought"]] as const;
const GROUPS = [["category", "Category"], ["shop", "Shop"], ["item", "Item"], ["month", "Month"], ["paidBy", "Who paid"]] as const;
const PERIODS = [["thisMonth", "This month"], ["lastMonth", "Last month"], ["last3Months", "Last 3 months"], ["last6Months", "Last 6 months"], ["last12Months", "Last 12 months"], ["thisYear", "This year"], ["all", "All time"]] as const;
const TYPES = [["bar", "Bars"], ["pie", "Pie"], ["line", "Line"], ["table", "Table"]] as const;

// Categorical order validated for colour-blind separation; Other is always neutral grey.
const SLICES = ["#2a78d6", "#eb6834", "#1baf7a", "#eda100", "#e87ba4", "#6250d6"];
const OTHER = "#9ca3af";
const MAX_SLICES = 6;

const NEW_CHART: ChartDesign = { title: "", measure: "amount", groupBy: "category", period: "last3Months", chartType: "bar", category: null, shop: null, top: 10 };

const labelOf = (groupBy: string, label: string) =>
  groupBy === "month" ? new Date(`${label}-01T00:00:00`).toLocaleDateString("en-US", { month: "short", year: "2-digit" }) : label;

const valueOf = (measure: string, v: number) => (measure === "amount" ? money(v) : v.toLocaleString("en-US", { maximumFractionDigits: 3 }));

function BarsView({ points, measure, groupBy }: { points: ChartPoint[]; measure: string; groupBy: string }) {
  const top = Math.max(...points.map((p) => p.value), 1);
  return (
    <ul className="flex flex-col gap-2">
      {points.map((p) => (
        <li key={p.label} className="group flex flex-col gap-1" title={`${labelOf(groupBy, p.label)}: ${valueOf(measure, p.value)}`}>
          <div className="flex justify-between gap-3 text-sm">
            <span className="min-w-0 font-semibold">{labelOf(groupBy, p.label)}</span>
            <span className="flex-none font-figures">{valueOf(measure, p.value)}</span>
          </div>
          <div className="h-2.5 rounded-r bg-line-soft">
            <div className={`h-2.5 rounded-r ${p.label === "Other" ? "bg-[#9ca3af]" : "bg-accent"} group-hover:opacity-80`} style={{ width: `${Math.max((p.value / top) * 100, p.value > 0 ? 1 : 0)}%` }} />
          </div>
        </li>
      ))}
    </ul>
  );
}

function PieView({ points, measure, groupBy }: { points: ChartPoint[]; measure: string; groupBy: string }) {
  // More slices than colours fold into Other, so every slice keeps a distinct colour.
  const sorted = points.filter((p) => p.value > 0);
  const named = sorted.filter((p) => p.label !== "Other").slice(0, MAX_SLICES);
  const restTotal = sorted.filter((p) => !named.includes(p)).reduce((s, p) => s + p.value, 0);
  const slices = [...named.map((p, i) => ({ ...p, color: SLICES[i] })), ...(restTotal > 0 ? [{ label: "Other", value: restTotal, color: OTHER }] : [])];
  const total = slices.reduce((s, p) => s + p.value, 0) || 1;
  const [hover, setHover] = useState<string | null>(null);
  let angle = -Math.PI / 2;
  const arc = (value: number) => {
    const start = angle;
    angle += (value / total) * Math.PI * 2;
    const end = angle;
    const large = end - start > Math.PI ? 1 : 0;
    const p = (a: number, r: number) => `${60 + r * Math.cos(a)} ${60 + r * Math.sin(a)}`;
    if (end - start >= Math.PI * 2 - 1e-6) return "M 60 4 A 56 56 0 1 1 59.99 4 L 59.99 30 A 30 30 0 1 0 60 30 Z";
    return `M ${p(start, 56)} A 56 56 0 ${large} 1 ${p(end, 56)} L ${p(end, 30)} A 30 30 0 ${large} 0 ${p(start, 30)} Z`;
  };
  const shown = slices.find((s) => s.label === hover);
  return (
    <div className="flex flex-wrap items-center gap-6">
      <svg viewBox="0 0 120 120" className="size-40 flex-none" role="img" aria-label={slices.map((s) => `${labelOf(groupBy, s.label)} ${valueOf(measure, s.value)}`).join(", ")}>
        {slices.map((s) => (
          <path key={s.label} d={arc(s.value)} fill={s.color} stroke="#fff" strokeWidth={2} opacity={hover && hover !== s.label ? 0.45 : 1}
            onMouseEnter={() => setHover(s.label)} onMouseLeave={() => setHover(null)}>
            <title>{`${labelOf(groupBy, s.label)}: ${valueOf(measure, s.value)} (${Math.round((s.value / total) * 100)}%)`}</title>
          </path>
        ))}
        <text x="60" y="57" textAnchor="middle" className="fill-[#4b5563] text-[7px]">{shown ? labelOf(groupBy, shown.label).slice(0, 14) : "Total"}</text>
        <text x="60" y="68" textAnchor="middle" className="fill-[#111827] text-[8px] font-bold">{valueOf(measure, shown ? shown.value : total)}</text>
      </svg>
      <ul className="flex min-w-0 flex-1 flex-col gap-1.5 text-sm">
        {slices.map((s) => (
          <li key={s.label} className="flex items-center justify-between gap-3" onMouseEnter={() => setHover(s.label)} onMouseLeave={() => setHover(null)}>
            <span className="flex min-w-0 items-center gap-2"><span aria-hidden className="size-3 flex-none rounded-sm" style={{ background: s.color }} /><span className="min-w-0 font-semibold">{labelOf(groupBy, s.label)}</span></span>
            <span className="flex-none font-figures">{valueOf(measure, s.value)} · {Math.round((s.value / total) * 100)}%</span>
          </li>
        ))}
      </ul>
    </div>
  );
}

function LineView({ points, measure, groupBy }: { points: ChartPoint[]; measure: string; groupBy: string }) {
  const [hover, setHover] = useState<number | null>(null);
  const W = 600, H = 200, L = 8, R = 8, T = 12, B = 28;
  const top = Math.max(...points.map((p) => p.value), 1);
  const x = (i: number) => L + (points.length <= 1 ? (W - L - R) / 2 : (i * (W - L - R)) / (points.length - 1));
  const y = (v: number) => T + (1 - v / top) * (H - T - B);
  const step = Math.ceil(points.length / 8);
  const h = hover == null ? null : points[hover];
  return (
    <div className="flex flex-col gap-2">
      <p className="h-5 text-sm" aria-live="polite">{h ? <><strong>{labelOf(groupBy, h.label)}</strong>: <span className="font-figures">{valueOf(measure, h.value)}</span></> : <span className="text-muted">Highest: {valueOf(measure, top)}</span>}</p>
      <svg viewBox={`0 0 ${W} ${H}`} className="w-full" role="img" aria-label={points.map((p) => `${labelOf(groupBy, p.label)} ${valueOf(measure, p.value)}`).join(", ")} onMouseLeave={() => setHover(null)}>
        <line x1={L} x2={W - R} y1={y(0)} y2={y(0)} stroke="#dde2e8" />
        <line x1={L} x2={W - R} y1={y(top)} y2={y(top)} stroke="#eef0f2" />
        {h && <line x1={x(hover!)} x2={x(hover!)} y1={T} y2={y(0)} stroke="#c9d1d9" />}
        <polyline fill="none" className="stroke-accent" strokeWidth={2} strokeLinejoin="round" points={points.map((p, i) => `${x(i)},${y(p.value)}`).join(" ")} />
        {points.map((p, i) => (
          <g key={p.label}>
            <circle cx={x(i)} cy={y(p.value)} r={hover === i ? 5 : 4} className="fill-accent" stroke="#fff" strokeWidth={2} />
            {i % step === 0 && <text x={x(i)} y={H - 8} textAnchor="middle" className="fill-[#4b5563] text-[11px]">{labelOf(groupBy, p.label).slice(0, 10)}</text>}
            <rect x={x(i) - (W - L - R) / Math.max(points.length, 1) / 2} y={0} width={(W - L - R) / Math.max(points.length, 1)} height={H} fill="transparent" onMouseEnter={() => setHover(i)} />
          </g>
        ))}
      </svg>
    </div>
  );
}

function TableView({ points, measure, groupBy }: { points: ChartPoint[]; measure: string; groupBy: string }) {
  const group = GROUPS.find(([k]) => k === groupBy)?.[1] ?? "Group";
  const what = MEASURES.find(([k]) => k === measure)?.[1] ?? "Value";
  return (
    <table className="w-full text-sm">
      <thead><tr className="border-b border-line text-left text-muted"><th scope="col" className="py-1.5 font-semibold">{group}</th><th scope="col" className="py-1.5 text-right font-semibold">{what}</th></tr></thead>
      <tbody>{points.map((p) => <tr key={p.label} className="border-b border-line-soft"><td className="py-1.5">{labelOf(groupBy, p.label)}</td><td className="py-1.5 text-right font-figures">{valueOf(measure, p.value)}</td></tr>)}</tbody>
    </table>
  );
}

/** Draws a chart's points in its chosen form. */
export function ChartView({ type, measure, groupBy, points }: { type: string; measure: string; groupBy: string; points: ChartPoint[] }) {
  if (points.length === 0 || points.every((p) => p.value === 0)) return <p className="text-[15px] text-muted">No bills match this chart yet.</p>;
  const props = { points, measure, groupBy };
  if (type === "pie") return <PieView {...props} />;
  if (type === "line") return <LineView {...props} />;
  if (type === "table") return <TableView {...props} />;
  return <BarsView {...props} />;
}

function Select({ label, value, options, onChange }: { label: string; value: string; options: readonly (readonly [string, string])[]; onChange: (v: string) => void }) {
  return <label className={LABEL}>{label}<select value={value} onChange={(e) => onChange(e.target.value)} className={INPUT}>{options.map(([k, v]) => <option key={k} value={k}>{v}</option>)}</select></label>;
}

function Builder({ initial, id, onDone }: { initial: ChartDesign; id: number | null; onDone: () => void }) {
  const queryClient = useQueryClient();
  const [d, setD] = useState(initial);
  const { data: dashboard } = useQuery({ queryKey: ["dashboard", NO_FILTERS], queryFn: () => api.dashboard(NO_FILTERS) });
  const set = (patch: Partial<ChartDesign>) => setD((old) => {
    const next = { ...old, ...patch };
    if (next.measure === "qty") next.groupBy = "item";
    return next;
  });
  const debounced = useDebounced(d, 300);
  const preview = useQuery({ queryKey: ["chart-preview", { ...debounced, title: "" }], queryFn: () => householdApi.previewChart({ ...debounced, title: debounced.title || "Preview" }), retry: false });
  const save = useMutation({
    mutationFn: async () => { if (id == null) await householdApi.addChart(d); else await householdApi.updateChart(id, d); },
    onSuccess: async () => { await queryClient.invalidateQueries({ queryKey: ["charts"] }); onDone(); },
  });
  const groups = d.measure === "qty" ? GROUPS.filter(([k]) => k === "item") : GROUPS;
  return (
    <form className="flex flex-col gap-4 rounded-[10px] border border-line-soft bg-soft p-4" onSubmit={(e) => { e.preventDefault(); save.mutate(); }}>
      <label className={LABEL}>Title<input required data-capitalise maxLength={80} placeholder="Groceries by shop" value={d.title} onChange={(e) => set({ title: e.target.value })} className={INPUT} /></label>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
        <Select label="Measure" value={d.measure} options={MEASURES} onChange={(v) => set({ measure: v })} />
        <Select label="Group by" value={d.groupBy} options={groups} onChange={(v) => set({ groupBy: v })} />
        <Select label="Period" value={d.period} options={PERIODS} onChange={(v) => set({ period: v })} />
        <Select label="Chart" value={d.chartType} options={TYPES} onChange={(v) => set({ chartType: v })} />
        <label className={LABEL}>Only category<select value={d.category ?? ""} onChange={(e) => set({ category: e.target.value || null })} className={INPUT}><option value="">All categories</option>{dashboard?.allCategories.map((c) => <option key={c}>{c}</option>)}</select></label>
        <label className={LABEL}>Only shop<input placeholder="All shops" value={d.shop ?? ""} onChange={(e) => set({ shop: e.target.value || null })} className={INPUT} /></label>
        {d.groupBy !== "month" && <label className={LABEL}>Show top<input type="number" min={1} max={25} value={d.top} onChange={(e) => set({ top: Math.min(25, Math.max(1, Number(e.target.value) || 1)) })} className={`${INPUT} w-24`} /></label>}
      </div>
      <div className="rounded-[10px] border border-line bg-white p-4">
        <p className="mb-3 text-[13px] font-semibold text-ink-2">Preview</p>
        {preview.isError ? <p role="alert" className="text-sm font-semibold text-warn">{(preview.error as Error).message}</p>
          : preview.data ? <ChartView type={d.chartType} measure={debounced.measure} groupBy={debounced.groupBy} points={preview.data} />
          : <p role="status" className="text-sm text-muted">Working it out…</p>}
      </div>
      <div className="flex flex-wrap gap-2">
        <button type="submit" disabled={save.isPending} className={PRIMARY}>{id == null ? "Save chart" : "Save changes"}</button>
        <button type="button" onClick={onDone} className={BUTTON}>Cancel</button>
      </div>
      {save.isError && <p role="alert" className="text-sm font-semibold text-warn">{save.error.message}</p>}
    </form>
  );
}

function SavedChart({ chart }: { chart: CustomChart }) {
  const queryClient = useQueryClient();
  const [editing, setEditing] = useState(false);
  const { canEdit } = useAccess("expenses");
  const remove = useMutation({ mutationFn: () => householdApi.removeChart(chart.id), onSuccess: () => queryClient.invalidateQueries({ queryKey: ["charts"] }) });
  const period = PERIODS.find(([k]) => k === chart.period)?.[1];
  if (editing) return <Builder initial={chart} id={chart.id} onDone={() => setEditing(false)} />;
  return (
    <section aria-label={chart.title} className="flex flex-col gap-3 border-t border-line-soft pt-4 first:border-0 first:pt-0">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div className="flex min-w-0 flex-col gap-0.5">
          <h3 className="text-lg font-bold">{chart.title}</h3>
          <p className="text-[13px] text-muted">{period}{chart.category ? ` · ${chart.category}` : ""}{chart.shop ? ` · ${chart.shop}` : ""}{chart.createdBy ? ` · made by ${chart.createdBy}` : ""}</p>
        </div>
        {canEdit && <span className="flex gap-1.5">
          <button type="button" aria-label={`Edit ${chart.title}`} onClick={() => setEditing(true)} className={BUTTON}>Edit</button>
          <button type="button" aria-label={`Delete ${chart.title}`} disabled={remove.isPending} onClick={() => { if (window.confirm(`Delete the chart "${chart.title}"?`)) remove.mutate(); }} className={BUTTON}>Delete</button>
        </span>}
      </div>
      <ChartView type={chart.chartType} measure={chart.measure} groupBy={chart.groupBy} points={chart.points} />
      {remove.isError && <p role="alert" className="text-sm font-semibold text-warn">{remove.error.message}</p>}
    </section>
  );
}

/** Charts the organization designs for itself. */
export function CustomCharts() {
  const { data } = useQuery({ queryKey: ["charts"], queryFn: householdApi.charts });
  const [adding, setAdding] = useState(false);
  const { canEdit } = useAccess("expenses");
  return (
    <Card label="My charts" className="gap-4">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div className="flex flex-col gap-0.5">
          <h2 className={HEADING}>My charts</h2>
          <p className="text-[13px] text-muted">Make your own statistics. Every member sees saved charts, and they update as bills come in.</p>
        </div>
        {canEdit && !adding && <button type="button" onClick={() => setAdding(true)} className={PRIMARY}>New chart</button>}
      </div>
      {adding && <Builder initial={NEW_CHART} id={null} onDone={() => setAdding(false)} />}
      {data?.length === 0 && !adding && <p className="text-[15px] text-muted">No charts yet.{canEdit && " Choose New chart to make one."}</p>}
      {data?.map((c) => <SavedChart key={c.id} chart={c} />)}
    </Card>
  );
}
