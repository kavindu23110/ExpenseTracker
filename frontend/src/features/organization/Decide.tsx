import { useState } from "react";
import { BUTTON, INPUT, LABEL, PRIMARY } from "@/features/household/ui";
import { useSaveAction } from "@/features/household/useSaveAction";
import { organizationApi } from "./organizationApi";

/** Approves a waiting bill, or rejects it with a reason. */
export function Decide({ id, amount, shop }: { id: number; amount: number; shop: string }) {
  const [reason, setReason] = useState<string | null>(null);
  const approve = useSaveAction(() => organizationApi.approve(id, amount));
  const reject = useSaveAction(() => organizationApi.reject(id, reason ?? ""));
  const busy = approve.busy || reject.busy;
  const error = approve.error || reject.error;
  return (
    <div className="flex flex-col gap-2">
      {reason === null ? (
        <div className="flex flex-wrap gap-2">
          <button type="button" disabled={busy} aria-label={`Approve the bill from ${shop}`} onClick={() => approve.run(undefined)} className={PRIMARY}>{approve.busy ? "Approving…" : "Approve"}</button>
          <button type="button" disabled={busy} aria-label={`Reject the bill from ${shop}`} onClick={() => setReason("")} className={BUTTON}>Reject</button>
        </div>
      ) : (
        <form className="flex flex-wrap items-end gap-2" onSubmit={(e) => { e.preventDefault(); reject.run(undefined); }}>
          <label className={`${LABEL} flex-[1_1_200px]`}>Reason for rejecting<input required autoFocus maxLength={300} autoComplete="off" value={reason} onChange={(e) => setReason(e.target.value)} className={INPUT} /></label>
          <button type="submit" disabled={busy || !reason.trim()} className={PRIMARY}>{reject.busy ? "Rejecting…" : "Reject bill"}</button>
          <button type="button" disabled={busy} onClick={() => setReason(null)} className={BUTTON}>Cancel</button>
        </form>
      )}
      {error && <p role="alert" className="text-sm font-semibold text-warn">{error}</p>}
    </div>
  );
}
