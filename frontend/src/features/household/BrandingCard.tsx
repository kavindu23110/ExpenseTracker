import { useState } from "react";
import { Card } from "@/components/ui/Card";
import { resolveTheme } from "@/lib/theme";
import { householdApi } from "./householdApi";
import { ThemePicker } from "./ThemePicker";
import type { Branding } from "./types";
import { BUTTON, HEADING, INPUT, LABEL, PRIMARY } from "./ui";
import { APP_NAME, useBranding } from "./useBranding";
import { useSaveAction } from "./useSaveAction";

const LOGO_EDGE = 512;

/** Shrinks a picture to logo size, keeping see-through parts. */
async function toLogo(file: File) {
  const bitmap = await createImageBitmap(file).catch(() => { throw new Error("That file could not be read as a picture. Choose a JPG, PNG or WEBP."); });
  const scale = Math.min(1, LOGO_EDGE / Math.max(bitmap.width, bitmap.height));
  const canvas = document.createElement("canvas");
  canvas.width = Math.max(1, Math.round(bitmap.width * scale));
  canvas.height = Math.max(1, Math.round(bitmap.height * scale));
  canvas.getContext("2d")!.drawImage(bitmap, 0, 0, canvas.width, canvas.height);
  return new Promise<Blob>((resolve, reject) => canvas.toBlob((b) => (b ? resolve(b) : reject(new Error("That picture could not be used."))), "image/png"));
}

function BrandingForm({ saved }: { saved: Branding }) {
  const [name, setName] = useState(saved.name === APP_NAME ? "" : saved.name);
  const [theme, setTheme] = useState(resolveTheme(undefined, saved.theme));
  const [note, setNote] = useState("");
  const save = useSaveAction(() => householdApi.saveBranding(name, theme), () => setNote("Branding saved."));
  const logo = useSaveAction(async (file: File | null) => (file ? householdApi.saveLogo(await toLogo(file)) : householdApi.removeLogo()));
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
        <label className={LABEL}>Household name<input maxLength={40} autoComplete="off" placeholder={APP_NAME} value={name} onChange={(e) => setName(e.target.value)} className={INPUT} /></label>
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
    <Card label="Household branding" className="gap-4">
      <div className="flex flex-col gap-1">
        <h2 className={HEADING}>Household branding</h2>
        <p className="text-[15px] text-muted">Shown to everyone, on the sign-in page and in invitations. Members who chose their own theme keep it.</p>
      </div>
      {data && <BrandingForm saved={data} />}
    </Card>
  );
}
