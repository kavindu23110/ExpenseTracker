import { FileText, Paperclip, X } from "lucide-react";
import { BUTTON, ICON_BUTTON } from "@/features/household/ui";
import { useSaveAction } from "@/features/household/useSaveAction";
import { recordsApi } from "./recordsApi";
import type { Attachment } from "./types";

const MAX_FILES = 5;

/** The extra files of a bill or subscription. */
export function AttachmentList({ kind, id, files, canEdit }: { kind: "bills" | "subscriptions"; id: number; files: Attachment[]; canEdit: boolean }) {
  const add = useSaveAction((file: File) => recordsApi.addFile(kind, id, file));
  const remove = useSaveAction((file: number) => recordsApi.removeFile(kind, file));
  if (files.length === 0 && !canEdit) return null;
  return (
    <div className="flex flex-col gap-1.5 text-sm">
      <span className="text-xs font-semibold text-muted">Files</span>
      {files.length > 0 && (
        <ul aria-label="Files" className="flex flex-col">
          {files.map((f) => (
            <li key={f.id} className="flex items-center justify-between gap-2 border-b border-line-soft last:border-0">
              <a href={`/api/files/${f.id}`} target="_blank" rel="noreferrer" className="flex min-h-11 min-w-0 items-center gap-2 font-semibold"><FileText size={17} aria-hidden className="flex-none" /><span className="min-w-0 break-all">{f.fileName}</span></a>
              {canEdit && <button type="button" aria-label={`Delete the file ${f.fileName}`} disabled={remove.busy} onClick={() => { if (window.confirm(`Delete ${f.fileName}? This can't be undone.`)) remove.run(f.id); }} className={ICON_BUTTON}><X size={17} aria-hidden /></button>}
            </li>
          ))}
        </ul>
      )}
      {canEdit && files.length < MAX_FILES && (
        <label data-file className={`${BUTTON} inline-flex items-center gap-2 self-start`}>
          <Paperclip size={17} aria-hidden />{add.busy ? "Adding…" : "Add a file"}
          <input type="file" accept="image/jpeg,image/png,image/webp,application/pdf" className="sr-only" disabled={add.busy} onChange={(e) => { const file = e.target.files?.[0]; if (file) add.run(file); e.target.value = ""; }} />
        </label>
      )}
      {(add.error || remove.error) && <p role="alert" className="font-semibold text-warn">{add.error || remove.error}</p>}
    </div>
  );
}
