import { useState } from "react";
import { Card } from "@/components/ui/Card";
import { shrinkPicture } from "@/lib/shrinkPicture";
import { resolveTheme } from "@/lib/theme";
import { householdApi } from "./householdApi";
import { ThemePicker } from "./ThemePicker";
import type { Branding } from "./types";
import { BUTTON, HEADING, INPUT, LABEL, PRIMARY } from "./ui";
import { APP_NAME, useBranding } from "./useBranding";
import { useSaveAction } from "./useSaveAction";

function BrandingForm({ saved }: { saved: Branding }) {
  const [name, setName] = useState(saved.name === APP_NAME ? "" : saved.name);
  const [theme, setTheme] = useState(resolveTheme(undefined, saved.theme));
  const [note, setNote] = useState("");
  const save = useSaveAction(() => householdApi.saveBranding(name, theme), () => setNote("Branding saved."));
  const logo = useSaveAction(async (file: File | null) => (file ? householdApi.saveLogo(await shrinkPicture(file, 512, "image/png")) : householdApi.removeLogo()));
  const error = save.error || logo.error;
  return (
    <>
      <div className="flex flex-wrap items-center gap-3">
        {/* eslint-disable-next-line @next/next/no-img-element */}
        {saved.logo && <span className="flex size-16 items-center justify-center rounded-xl bg-brand p-2"><img src={saved.logo} alt="Current logo" className="max-h-full max-w-full" /></span>}
        <label data-file className={`${BUTTON} inline-flex items-center`}>{logo.busy ? "Saving…" : saved.logo ? "Change logo" : "Add a logo"}<input type="file" accept="image/png,image/jpeg,image/webp" disabled={logo.busy} onChange={(e) => { const file = e.target.files?.[0]; e.target.value = ""; if (file) logo.run(file); }} className="sr-only" /></label>
        {saved.logo && <button type="button" disabled={logo.busy} onClick={() => { if (window.confirm("Remove the logo?")) logo.run(null); }} className={BUTTON}>Remove logo</button>}
      </div>
      <form className="flex flex-col gap-4" onSubmit={(e) => { e.preventDefault(); setNote(""); save.run(undefined); }}>
        <label className={LABEL}>Organization name<input data-capitalise maxLength={40} autoComplete="off" placeholder={APP_NAME} value={name} onChange={(e) => setName(e.target.value)} className={INPUT} /></label>
        <ThemePicker value={theme} onChange={setTheme} />
        <button type="submit" disabled={save.busy} className={`${PRIMARY} self-start`}>{save.busy ? "Saving…" : "Save branding"}</button>
      </form>
      {note && <p role="status" className="text-sm font-semibold text-good">{note}</p>}
      {error && <p role="alert" className="text-sm font-semibold text-warn">{error}</p>}
    </>
  );
}

/** Lets the owner set the name, logo and colours everyone starts with. */
export function BrandingCard() {
  const { data } = useBranding();
  return (
    <Card label="Organization branding" className="gap-4">
      <div className="flex flex-col gap-1">
        <h2 className={HEADING}>Organization branding</h2>
        <p className="text-[15px] text-muted">Shown to every member and in emails. Members also type the name to sign in, so tell them when it changes. Members who chose their own theme keep it.</p>
      </div>
      {data && <BrandingForm saved={data} />}
    </Card>
  );
}
