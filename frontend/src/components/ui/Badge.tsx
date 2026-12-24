const TONES = {
  si: "bg-warn-soft text-si",
  scan: "bg-soft text-muted",
  bad: "bg-warn-soft text-warn",
  good: "bg-good-soft text-good",
  neutral: "bg-soft text-ink-2",
};

/** A small coloured label. */
export function Badge({ tone, lang, children, large }: { tone: keyof typeof TONES; lang?: string; large?: boolean; children: React.ReactNode }) {
  return <span lang={lang} className={`inline-block rounded-md font-semibold ${large ? "px-2 py-0.5 text-[13px]" : "px-1.5 py-0.5 text-xs"} ${TONES[tone]}`}>{children}</span>;
}
