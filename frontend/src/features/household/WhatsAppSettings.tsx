import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { Badge } from "@/components/ui/Badge";
import { Card } from "@/components/ui/Card";
import { householdApi } from "./householdApi";
import { BUTTON, HEADING, INPUT, LABEL, PRIMARY } from "./ui";
import { useSaveAction } from "./useSaveAction";

type Result = { ok: boolean; message: string };

function Outcome({ result }: { result: Result | null }) {
  if (!result) return null;
  return <p role="status" className={`rounded-[10px] px-4 py-3 text-sm font-semibold ${result.ok ? "bg-good-soft text-good" : "bg-warn-soft text-warn"}`}>{result.message}</p>;
}

function CallbackAddress({ address }: { address: string }) {
  const [copied, setCopied] = useState(false);
  return (
    <div className="flex flex-col gap-2 rounded-[10px] bg-soft px-4 py-3 text-sm text-ink-2">
      <p>In Meta, enter this callback URL with the same verify token, and subscribe to <code className="font-mono">messages</code>. Replace the start with your site&apos;s public address.</p>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <code className="min-w-0 font-mono break-all text-ink">{address}</code>
        <button type="button" onClick={() => navigator.clipboard.writeText(address).then(() => setCopied(true))} className={BUTTON}>{copied ? "Copied" : "Copy"}</button>
      </div>
    </div>
  );
}

const EMPTY_CONFIG = { verifyToken: "", appSecret: "", accessToken: "", phoneNumberId: "" };
const FIELDS = [
  { key: "verifyToken", label: "Verify token", secret: true },
  { key: "appSecret", label: "App secret", secret: true },
  { key: "accessToken", label: "Access token", secret: true },
  { key: "phoneNumberId", label: "Phone number ID", secret: false },
] as const;
const CHECK = "flex flex-col gap-2 border-t border-line-soft pt-4";

/** Lets the owner connect the WhatsApp number, and then check that it works. */
export function WhatsAppSettings() {
  const { data, isError, refetch } = useQuery({ queryKey: ["whatsapp-settings"], queryFn: householdApi.whatsAppStatus });
  const [number, setNumber] = useState("");
  const [config, setConfig] = useState(EMPTY_CONFIG);
  const [connection, setConnection] = useState<Result | null>(null);
  const [message, setMessage] = useState<Result | null>(null);
  const [note, setNote] = useState("");
  const saved = (text: string) => {
    setConfig(EMPTY_CONFIG);
    setConnection(null);
    setNote(text);
  };
  const saveConfig = useSaveAction(() => householdApi.saveWhatsAppConfig(config), () => saved("WhatsApp settings saved."));
  const clearConfig = useSaveAction(() => householdApi.clearWhatsAppConfig(), () => saved("WhatsApp settings removed."));
  const check = useSaveAction(() => householdApi.whatsAppCheck().then(setConnection));
  const send = useSaveAction(() => householdApi.whatsAppTestMessage(number).then(setMessage));
  if (isError) return <p role="alert" className="text-warn">This page could not be loaded.</p>;
  if (!data) return <p role="status" className="text-muted">Loading…</p>;
  const isSet = (label: string) => !!data.settings.find((s) => s.name === label)?.present;
  const failed = (error: string) => error && <p role="alert" className="text-sm font-semibold text-warn">{error}</p>;
  return (
    <>
      <Card label="WhatsApp settings" className="gap-4">
        <div className="flex flex-col gap-1">
          <span className="flex items-center justify-between gap-3"><h2 className={HEADING}>WhatsApp</h2><Badge tone={data.configured ? "good" : "scan"} large>{data.configured ? "Connected" : "Not set up"}</Badge></span>
          <p className="text-[15px] text-muted">Members send a photo of a bill to your WhatsApp number, and it is read and filed. You need a WhatsApp Business account with Meta.</p>
        </div>
        <CallbackAddress address={`https://your-hostname${data.webhookPath}`} />
        <form className="flex flex-col gap-3" onSubmit={(e) => { e.preventDefault(); setNote(""); saveConfig.run(undefined); }}>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            {FIELDS.map((f) => (
              <div key={f.key} className="flex min-w-0 flex-col gap-1">
                <label htmlFor={`wa-${f.key}`} className="text-[13px] font-semibold text-ink-2">{f.label}</label>
                <input id={`wa-${f.key}`} type={f.secret ? "password" : "text"} autoComplete="off" placeholder={isSet(f.label) ? "Saved. Leave blank to keep" : "Missing"} value={config[f.key]} onChange={(e) => setConfig({ ...config, [f.key]: e.target.value })} className={INPUT} />
              </div>
            ))}
          </div>
          <div className="flex flex-wrap gap-2">
            <button type="submit" disabled={saveConfig.busy} className={PRIMARY}>{saveConfig.busy ? "Saving…" : "Save settings"}</button>
            {data.settings.some((s) => s.present) && <button type="button" disabled={clearConfig.busy} onClick={() => { if (window.confirm("Remove the WhatsApp settings saved in the app?")) { setNote(""); clearConfig.run(undefined); } }} className={BUTTON}>Remove saved settings</button>}
          </div>
          {failed(saveConfig.error || clearConfig.error)}
          {note && <p role="status" className="text-sm font-semibold text-good">{note}</p>}
        </form>
      </Card>
      {data.configured && (
        <Card label="Check that it works" className="gap-4">
          <h2 className={HEADING}>Check that it works</h2>
          <div className="flex flex-col gap-2">
            <h3 className="text-[15px] font-bold">1. Connection</h3>
            <p className="text-sm text-muted">Asks Meta whether the access token and phone number ID work.</p>
            <button type="button" disabled={check.busy} onClick={() => check.run(undefined)} className={`${BUTTON} self-start`}>{check.busy ? "Checking…" : "Test connection"}</button>
            {failed(check.error)}
            <Outcome result={connection} />
          </div>
          <div className={CHECK}>
            <h3 className="text-[15px] font-bold">2. Receiving</h3>
            <p className="text-sm text-muted">Send the number a message from your phone, then refresh.</p>
            <p className="text-sm font-semibold">{data.lastReceived ? `Last received: ${new Date(data.lastReceived).toLocaleString()}` : "Nothing received since the app started."}</p>
            <button type="button" onClick={() => refetch()} className={`${BUTTON} self-start`}>Refresh</button>
          </div>
          <div className={CHECK}>
            <h3 className="text-[15px] font-bold">3. Sending</h3>
            <p className="text-sm text-muted">WhatsApp only allows this within 24 hours of a message from that phone.</p>
            <form className="flex flex-wrap items-end gap-2" onSubmit={(e) => { e.preventDefault(); send.run(undefined); }}>
              <label className={LABEL}>Send to<input required inputMode="tel" autoComplete="off" placeholder="94771234567" value={number} onChange={(e) => setNumber(e.target.value)} className={INPUT} /></label>
              <button type="submit" disabled={send.busy} className={BUTTON}>{send.busy ? "Sending…" : "Send test message"}</button>
            </form>
            {failed(send.error)}
            <Outcome result={message} />
          </div>
          <p className="border-t border-line-soft pt-4 text-sm text-ink-2"><strong>{data.linkedMembers}</strong> {data.linkedMembers === 1 ? "member has" : "members have"} a linked number. Add more under <a href="#members" className="font-semibold text-accent-ink underline">Members</a>.</p>
        </Card>
      )}
    </>
  );
}
