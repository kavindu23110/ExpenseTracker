import { useQuery } from "@tanstack/react-query";
import { Dialog } from "@/components/ui/Dialog";
import { BUTTON } from "@/features/household/ui";
import { useSaveAction } from "@/features/household/useSaveAction";
import { money2, shortDate } from "@/lib/format";
import { moment } from "./BillRecordInfo";
import { organizationApi } from "./organizationApi";

/** A window with the deleted bills, for the owner to restore or delete for good. */
export function BillBin({ onClose }: { onClose: () => void }) {
  const { data } = useQuery({ queryKey: ["bin"], queryFn: organizationApi.bin });
  const restore = useSaveAction(organizationApi.restore);
  const erase = useSaveAction(organizationApi.erase);
  const busy = restore.busy || erase.busy;
  const error = restore.error || erase.error;
  return (
    <Dialog title="Deleted bills" note="They count in no total, and stay here until you restore them or delete them for good." onClose={onClose}>
      {data?.length === 0 && <p className="text-[15px] text-muted">No deleted bills.</p>}
      <ul className="flex max-h-[60vh] flex-col overflow-y-auto">
        {data?.map((b) => (
          <li key={b.id} className="flex flex-wrap items-center justify-between gap-2 border-b border-line-soft py-3 last:border-0">
            <span className="flex min-w-0 flex-col">
              <span className="font-semibold">{b.merchant} · <span className="font-figures">{money2(b.amount)}</span></span>
              <span className="text-sm text-muted">{shortDate(b.date)} {b.date.slice(0, 4)}. Deleted by {b.deletedBy ?? "the app"}, {moment(b.deletedOn)}</span>
            </span>
            <span className="flex flex-wrap gap-2">
              <button type="button" disabled={busy} aria-label={`Restore the bill from ${b.merchant}`} onClick={() => restore.run(b.id)} className={BUTTON}>Restore</button>
              <button type="button" disabled={busy} aria-label={`Delete the bill from ${b.merchant} for good`} onClick={() => { if (window.confirm(`Delete the bill from ${b.merchant} for good? This can't be undone.`)) erase.run(b.id); }} className={`${BUTTON} text-warn`}>Delete for good</button>
            </span>
          </li>
        ))}
      </ul>
      {error && <p role="alert" className="text-sm font-semibold text-warn">{error}</p>}
      <button type="button" onClick={onClose} className={`${BUTTON} self-end`}>Close</button>
    </Dialog>
  );
}
