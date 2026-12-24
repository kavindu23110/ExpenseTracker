import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { Card } from "@/components/ui/Card";
import { householdApi } from "./householdApi";
import type { EmailSettings } from "./types";
import { BUTTON, HEADING, INPUT, LABEL, PRIMARY } from "./ui";
import { useSaveAction } from "./useSaveAction";

function EmailForm({ saved }: { saved: EmailSettings }) {
  const [form, setForm] = useState({ host: saved.host ?? "smtp.gmail.com", port: String(saved.port ?? 587), address: saved.address ?? "", password: "", site: saved.site || window.location.origin });
  const [note, setNote] = useState("");
  const save = useSaveAction(() => householdApi.saveEmailSettings({ ...form, port: Number(form.port) }), () => { setForm((f) => ({ ...f, password: "" })); setNote("Email account saved."); });
  const clear = useSaveAction(() => householdApi.clearEmailSettings(), () => setNote("Email account removed."));
  const test = useSaveAction(() => householdApi.testEmail(), () => setNote(`Test email sent to ${saved.address}.`));
  const start = (action: { run: (input: undefined) => void }) => {
    setNote("");
    [save, clear, test].forEach((a) => a.reset());
    action.run(undefined);
  };
  const busy = save.busy || clear.busy || test.busy;
  const error = save.error || clear.error || test.error;
  const field = (key: keyof typeof form) => ({ value: form[key], onChange: (e: React.ChangeEvent<HTMLInputElement>) => setForm({ ...form, [key]: e.target.value }), className: INPUT });
  return (
    <>
      <form className="flex flex-col gap-3" onSubmit={(e) => { e.preventDefault(); start(save); }}>
        <label className={LABEL}>Email address<input required type="email" autoComplete="off" {...field("address")} /></label>
        <label className={LABEL}>Email password<input required={!saved.configured} type="password" autoComplete="new-password" placeholder={saved.configured ? "Leave blank to keep" : undefined} {...field("password")} /></label>
        <div className="grid grid-cols-[minmax(0,1fr)_6rem] gap-2">
          <label className={LABEL}>Mail server<input required autoComplete="off" {...field("host")} /></label>
          <label className={LABEL}>Port<input required type="number" min="1" max="65535" {...field("port")} /></label>
        </div>
        <label className={LABEL}>Site address<input required type="url" autoComplete="off" {...field("site")} /></label>
        <p className="text-[13px] text-muted">Links in emails open this address, so it must be one that everyone can reach.</p>
        <p className="text-sm text-ink-2">For Gmail, use an app password from your Google account&apos;s security page, not your normal password.</p>
        <button type="submit" disabled={busy} className={`${PRIMARY} self-start`}>{save.busy ? "Saving…" : "Save email account"}</button>
      </form>
      {saved.configured && (
        <div className="flex flex-wrap gap-2">
          <button type="button" disabled={busy} onClick={() => start(test)} className={BUTTON}>{test.busy ? "Sending…" : "Send test email"}</button>
          <button type="button" disabled={busy} onClick={() => { if (window.confirm("Remove the email account? Invitations and forgotten password links can no longer be sent.")) start(clear); }} className={BUTTON}>Remove email account</button>
        </div>
      )}
      {note && <p role="status" className="text-sm font-semibold text-good">{note}</p>}
      {error && <p role="alert" className="text-sm font-semibold text-warn">{error}</p>}
    </>
  );
}

/** Lets the owner choose the account that emails are sent from. */
export function EmailSettingsCard() {
  const { data } = useQuery({ queryKey: ["email-settings"], queryFn: householdApi.emailSettings });
  return (
    <Card label="Email account" className="gap-3">
      <h2 className={HEADING}>Email</h2>
      <p className="text-[15px] text-muted">Invitations and links for forgotten passwords are sent from this account.</p>
      {data && <EmailForm saved={data} />}
    </Card>
  );
}
