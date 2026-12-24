import { useEffect, useId, useRef } from "react";

/** A window over the page; Escape closes it. */
export function Dialog({ title, note, onClose, children }: { title: string; note?: string; onClose: () => void; children: React.ReactNode }) {
  const dialog = useRef<HTMLDialogElement>(null);
  const titleId = useId();
  useEffect(() => { dialog.current?.showModal(); }, []);
  return (
    <dialog ref={dialog} aria-labelledby={titleId} onClose={onClose} className="m-auto w-[min(560px,calc(100vw-32px))] rounded-2xl border border-line bg-white p-5 text-ink backdrop:bg-ink/50">
      <div className="flex flex-col gap-3">
        <div className="flex flex-col gap-0.5">
          <h2 id={titleId} className="text-lg font-bold">{title}</h2>
          {note && <p className="text-sm text-muted">{note}</p>}
        </div>
        {children}
      </div>
    </dialog>
  );
}
