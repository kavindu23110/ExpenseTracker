import { useRef, useState } from "react";

const BUTTON = "min-h-11 rounded-[10px] border border-field bg-white px-3.5 text-sm font-semibold disabled:opacity-50";

/** One page of a list, and what the pager needs to move through it. */
export type Pages<T> = { rows: T[]; page: number; pageCount: number; size: number; total: number; goTo: (page: number) => void };

/**
 * Splits a list into pages. A new resetKey goes back to the first page. A new, non-null target goes to
 * the page of the row that isTarget picks out, once that row is in the list.
 */
export function usePages<T>(all: T[], { size = 10, resetKey = "", target = null, isTarget }: { size?: number; resetKey?: string; target?: unknown; isTarget?: (row: T) => boolean } = {}): Pages<T> {
  const [state, setState] = useState({ page: 1, resetKey });
  const [reached, setReached] = useState<unknown>(null);
  const wanted = target !== reached && target !== null && isTarget ? all.findIndex(isTarget) : -1;
  if (target === null && reached !== null) setReached(null);
  if (wanted >= 0) {
    setReached(target);
    setState({ page: Math.floor(wanted / size) + 1, resetKey });
  }
  const pageCount = Math.max(1, Math.ceil(all.length / size));
  // A list can get shorter while its last page is open.
  const page = Math.min(state.resetKey === resetKey ? state.page : 1, pageCount);
  return { rows: all.slice((page - 1) * size, page * size), page, pageCount, size, total: all.length, goTo: (next) => setState({ page: next, resetKey }) };
}

/** Shows a page of a list with its pager underneath; a list that fits on one page has no pager. */
export function Paged<T>({ label, pages, className = "", children }: { label: string; pages: Pages<T>; className?: string; children: React.ReactNode }) {
  const list = useRef<HTMLDivElement>(null);
  const { page, pageCount, size, total } = pages;
  const goTo = (next: number) => {
    pages.goTo(next);
    // The pager is below the list, so a long new page would otherwise open at its end.
    if (list.current && list.current.getBoundingClientRect().top < 0) list.current.scrollIntoView({ block: "start" });
  };
  return (
    <>
      <div ref={list} className={className}>{children}</div>
      {pageCount > 1 && (
        <nav aria-label={`${label} pages`} className="flex flex-wrap items-center justify-between gap-2 text-sm">
          <span role="status" className="text-muted">{(page - 1) * size + 1}–{Math.min(page * size, total)} of {total}</span>
          <span className="flex items-center gap-2">
            <button type="button" disabled={page === 1} onClick={() => goTo(page - 1)} className={BUTTON}>Previous</button>
            <select aria-label="Page" value={page} onChange={(e) => goTo(Number(e.target.value))} className="min-h-11 rounded-[10px] border border-field bg-white px-2 text-sm">
              {Array.from({ length: pageCount }, (_, i) => <option key={i} value={i + 1}>{i + 1} of {pageCount}</option>)}
            </select>
            <button type="button" disabled={page === pageCount} onClick={() => goTo(page + 1)} className={BUTTON}>Next</button>
          </span>
        </nav>
      )}
    </>
  );
}
