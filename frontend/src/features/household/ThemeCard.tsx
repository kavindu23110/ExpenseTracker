import { useEffect, useState } from "react";
import { Card } from "@/components/ui/Card";
import { applyTheme, resolveTheme } from "@/lib/theme";
import { householdApi } from "./householdApi";
import { ThemePicker } from "./ThemePicker";
import type { Member } from "./types";
import { BUTTON, HEADING, PRIMARY } from "./ui";
import { useBranding } from "./useBranding";
import { useSaveAction } from "./useSaveAction";

/** Lets a member choose their own colours, trying them on the page before saving. */
export function ThemeCard({ user }: { user: Member }) {
  const { data: branding } = useBranding();
  const saved = resolveTheme(user.theme, branding?.theme);
  const [draft, setDraft] = useState<{ main: string; highlight: string } | null>(null);
  const value = draft ?? saved;
  const save = useSaveAction((theme: { main: string | null; highlight: string | null }) => householdApi.saveTheme(theme));
  const { main, highlight } = saved;
  useEffect(() => {
    if (!draft) return;
    applyTheme(draft, false);
    // Leaving without saving, or saving, goes back to what is stored.
    return () => applyTheme({ main, highlight }, false);
  }, [draft, main, highlight]);
  const own = user.theme.main !== null || user.theme.highlight !== null;
  const changed = draft !== null && (draft.main !== main || draft.highlight !== highlight);
  return (
    <Card label="Your theme" className="gap-4">
      <div className="flex flex-col gap-1">
        <h2 className={HEADING}>Your theme</h2>
        <p className="text-[15px] text-muted">Only you see this, on every device you sign in on.</p>
      </div>
      <ThemePicker value={value} onChange={setDraft} />
      <div className="flex flex-wrap gap-2">
        <button type="button" disabled={!changed || save.busy} onClick={() => save.run(value)} className={PRIMARY}>{save.busy ? "Saving…" : "Save theme"}</button>
        {changed && <button type="button" onClick={() => setDraft(null)} className={BUTTON}>Undo</button>}
        {own && !changed && <button type="button" disabled={save.busy} onClick={() => { setDraft(null); save.run({ main: null, highlight: null }); }} className={BUTTON}>Use the organization&apos;s theme</button>}
      </div>
      {save.error && <p role="alert" className="text-sm font-semibold text-warn">{save.error}</p>}
    </Card>
  );
}
