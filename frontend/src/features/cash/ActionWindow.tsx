import { useState } from "react";
import { Dialog } from "@/components/ui/Dialog";
import { TextField } from "@/components/ui/Field";
import { BUTTON, PRIMARY } from "@/features/household/ui";
import { useSaveAction } from "@/features/household/useSaveAction";

/** A window with one form that saves and closes. */
export function ActionWindow({ title, note, action, submit, onClose, children }: { title: string; note?: string; action: string; submit: () => Promise<unknown>; onClose: () => void; children?: React.ReactNode }) {
  const save = useSaveAction(submit, onClose);
  return (
    <Dialog title={title} note={note} onClose={onClose}>
      <form className="flex flex-col gap-3" onSubmit={(e) => { e.preventDefault(); save.run(undefined); }}>
        {children}
        {save.error && <p role="alert" className="rounded-[10px] bg-warn-soft px-4 py-3 text-sm font-semibold text-warn">{save.error}</p>}
        <div className="flex flex-wrap justify-end gap-2 pt-1">
          <button type="button" onClick={onClose} className={BUTTON}>Cancel</button>
          <button type="submit" disabled={save.busy} className={PRIMARY}>{save.busy ? "Saving…" : action}</button>
        </div>
      </form>
    </Dialog>
  );
}

/** Asks for the reason before undoing or refusing something. */
export function ReasonWindow({ title, note, action, submit, onClose }: { title: string; note?: string; action: string; submit: (reason: string) => Promise<unknown>; onClose: () => void }) {
  const [reason, setReason] = useState("");
  return (
    <ActionWindow title={title} note={note} action={action} submit={() => submit(reason)} onClose={onClose}>
      <TextField id="action-reason" label="Reason" required autoFocus maxLength={300} autoComplete="off" value={reason} onChange={(e) => setReason(e.target.value)} />
    </ActionWindow>
  );
}
