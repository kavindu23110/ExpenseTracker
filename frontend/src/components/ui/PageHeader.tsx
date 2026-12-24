/** A page's title, a line about it, and its main actions. */
export function PageHeader({ title, note, children }: { title: string; note?: React.ReactNode; children?: React.ReactNode }) {
  return (
    <header className="flex flex-wrap items-end justify-between gap-x-6 gap-y-3">
      <div className="flex min-w-0 flex-col gap-1">
        <h1 className="text-[28px] leading-tight font-bold tracking-[-0.02em] sm:text-[32px]">{title}</h1>
        {note && <p className="max-w-[68ch] text-[15px] text-muted">{note}</p>}
      </div>
      {children}
    </header>
  );
}
