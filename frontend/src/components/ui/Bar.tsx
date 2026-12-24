/** A rounded horizontal bar. */
export function Bar({ percent, warn }: { percent: number; warn?: boolean }) {
  return (
    <div className="h-2 overflow-hidden rounded-full bg-line-soft">
      <div className={`h-2 rounded-full ${warn ? "bg-[#d9560f]" : "bg-accent"}`} style={{ width: `${percent}%` }} />
    </div>
  );
}
