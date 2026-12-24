import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { Badge } from "@/components/ui/Badge";
import { Card } from "@/components/ui/Card";
import { householdApi } from "./householdApi";
import { goTo } from "./useHash";
import { BUTTON, HEADING, INPUT, LABEL, PRIMARY } from "./ui";
import { useSaveAction } from "./useSaveAction";

const day = (value: string) => new Date(value).toLocaleDateString(undefined, { day: "numeric", month: "short" });

/** Lets the owner approve people who registered, and invite others by email. */
export function JoinCard() {
  const { data: requests } = useQuery({ queryKey: ["join-requests"], queryFn: householdApi.joinRequests });
  const { data: invites } = useQuery({ queryKey: ["invites"], queryFn: householdApi.invites });
  const { data: account } = useQuery({ queryKey: ["email-settings"], queryFn: householdApi.emailSettings });
  const [email, setEmail] = useState("");
  const [sentTo, setSentTo] = useState("");
  const approve = useSaveAction((id: number) => householdApi.approveRequest(id));
  const decline = useSaveAction((id: number) => householdApi.declineRequest(id));
  const cancel = useSaveAction((id: number) => householdApi.cancelInvite(id));
  const invite = useSaveAction(() => householdApi.invite(email), () => { setSentTo(email); setEmail(""); });
  const error = approve.error || decline.error || cancel.error || invite.error;
  const deciding = approve.busy || decline.busy;
  return (
    <Card label="Joining" className="gap-3">
      {!!requests?.length && (
        <>
          <h2 className={HEADING}>Waiting to join</h2>
          <p className="text-[13px] text-muted">Approve only people you know. They can see and edit everything until you change their access.</p>
          {requests.map((r) => (
            <div key={r.id} className="flex flex-wrap items-center justify-between gap-2 border-b border-line-soft pb-3 text-[15px]">
              <span className="min-w-0 break-words"><strong className="font-semibold">{r.name}</strong> <span className="text-sm text-muted">registered {day(r.requestedOn)}</span></span>
              <span className="flex gap-2">
                <button type="button" aria-label={`Approve ${r.name}`} disabled={deciding} onClick={() => approve.run(r.id)} className={PRIMARY}>Approve</button>
                <button type="button" aria-label={`Decline ${r.name}`} disabled={deciding} onClick={() => { if (window.confirm(`Decline ${r.name}?`)) decline.run(r.id); }} className={BUTTON}>Decline</button>
              </span>
            </div>
          ))}
        </>
      )}
      <h2 className={HEADING}>Invite by email</h2>
      <p className="text-[13px] text-muted">They get a link to create their own account. It works once, for 7 days, with no approval needed.</p>
      {account?.configured && (
        <form className="flex flex-wrap items-end gap-2" onSubmit={(e) => { e.preventDefault(); setSentTo(""); invite.run(undefined); }}>
          <label className={`${LABEL} flex-1 basis-56`}>Email address<input required type="email" autoComplete="off" value={email} onChange={(e) => setEmail(e.target.value)} className={INPUT} /></label>
          <button type="submit" disabled={invite.busy} className={PRIMARY}>{invite.busy ? "Sending…" : "Send invitation"}</button>
        </form>
      )}
      {account && !account.configured && (
        <div className="flex flex-wrap items-center gap-3 text-sm text-ink-2">
          <span>First choose the email account to send from.</span>
          <button type="button" onClick={() => goTo("settings/email")} className={BUTTON}>Set up email</button>
        </div>
      )}
      {sentTo && <p role="status" className="text-sm font-semibold text-good">Invitation sent to {sentTo}.</p>}
      {error && <p role="alert" className="text-sm font-semibold text-warn">{error}</p>}
      {invites?.map((i) => (
        <div key={i.id} className="flex flex-wrap items-center justify-between gap-2 border-t border-line-soft pt-3 text-sm">
          <span className="flex min-w-0 flex-wrap items-center gap-2"><span className="break-all">{i.email}</span>{i.expired ? <Badge tone="bad">Expired</Badge> : <span className="text-muted">open until {day(i.expiresOn)}</span>}</span>
          <button type="button" aria-label={`Cancel invitation to ${i.email}`} disabled={cancel.busy} onClick={() => cancel.run(i.id)} className={BUTTON}>{i.expired ? "Remove" : "Cancel"}</button>
        </div>
      ))}
    </Card>
  );
}
