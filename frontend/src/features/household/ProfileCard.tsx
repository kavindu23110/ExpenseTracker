import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { Card } from "@/components/ui/Card";
import { useOrganization } from "@/features/organization/useOrganization";
import { shrinkPicture } from "@/lib/shrinkPicture";
import { Avatar } from "./Avatar";
import { householdApi } from "./householdApi";
import type { Member } from "./types";
import { BUTTON, HEADING, INPUT, LABEL, PRIMARY } from "./ui";
import { useSaveAction } from "./useSaveAction";

function Result({ note, error }: { note: string; error: string }) {
  if (error) return <p role="alert" className="text-sm font-semibold text-warn">{error}</p>;
  return note ? <p role="status" className="text-sm font-semibold text-good">{note}</p> : null;
}

function PhotoForm({ user }: { user: Member }) {
  const save = useSaveAction(async (file: File | null) => (file ? householdApi.savePhoto(await shrinkPicture(file, 512, "image/jpeg")) : householdApi.removePhoto()));
  return (
    <div className="flex flex-wrap items-center gap-3">
      <Avatar name={user.name} photo={user.photo} size="large" />
      <label data-file className={`${BUTTON} inline-flex items-center`}>{save.busy ? "Saving…" : user.photo ? "Change photo" : "Add a photo"}<input type="file" accept="image/png,image/jpeg,image/webp" disabled={save.busy} onChange={(e) => { const file = e.target.files?.[0]; e.target.value = ""; if (file) save.run(file); }} className="sr-only" /></label>
      {user.photo && <button type="button" disabled={save.busy} onClick={() => { if (window.confirm("Remove your photo?")) save.run(null); }} className={BUTTON}>Remove photo</button>}
      <Result note="" error={save.error} />
    </div>
  );
}

const HINT = "-mt-1.5 text-[13px] text-muted";

function DetailsForm({ user, savedEmail }: { user: Member; savedEmail: string }) {
  const [name, setName] = useState(user.name);
  const [number, setNumber] = useState(user.whatsAppNumber ?? "");
  const [email, setEmail] = useState(savedEmail);
  const [currentPassword, setCurrentPassword] = useState("");
  const [note, setNote] = useState("");
  const { isOrganization } = useOrganization();
  const save = useSaveAction(() => householdApi.saveProfile({ name, whatsAppNumber: number, email, currentPassword }), () => { setCurrentPassword(""); setNote("Profile saved."); });
  return (
    <form className="flex flex-col gap-3" onSubmit={(e) => { e.preventDefault(); setNote(""); save.run(undefined); }}>
      <label className={LABEL}>Your name<input required data-capitalise maxLength={50} autoComplete="username" value={name} onChange={(e) => setName(e.target.value)} className={INPUT} /></label>
      <p className={HINT}>You sign in with this name. Your earlier bills and payments show it too.</p>
      <label className={LABEL}>Your WhatsApp number<input inputMode="tel" autoComplete="off" placeholder="94771234567" value={number} onChange={(e) => setNumber(e.target.value)} className={INPUT} /></label>
      <p className={HINT}>For sending in bills and getting reminders.</p>
      <label className={LABEL}>Your email<input type="email" autoComplete="email" value={email} onChange={(e) => setEmail(e.target.value)} className={INPUT} /></label>
      <p className={HINT}>For choosing a new password if you forget yours{isOrganization && ", and for news about approvals"}. Other members can&apos;t see it.</p>
      {email.trim() !== savedEmail && <label className={LABEL}>Confirm with your password<input required type="password" autoComplete="current-password" value={currentPassword} onChange={(e) => setCurrentPassword(e.target.value)} className={INPUT} /></label>}
      <button type="submit" disabled={save.busy} className={`${PRIMARY} self-start`}>{save.busy ? "Saving…" : "Save profile"}</button>
      <Result note={note} error={save.error} />
    </form>
  );
}

const EMPTY = { current: "", next: "", repeat: "" };

function PasswordForm() {
  const [form, setForm] = useState(EMPTY);
  const [note, setNote] = useState("");
  const save = useSaveAction(async () => {
    if (form.next !== form.repeat) throw new Error("The two new passwords are not the same.");
    await householdApi.changePassword(form.current, form.next);
  }, () => { setForm(EMPTY); setNote("Password changed. Your other devices are signed out."); });
  const field = (key: keyof typeof form, label: string, autoComplete: string, minLength?: number) => (
    <label className={LABEL}>{label}<input required type="password" minLength={minLength} autoComplete={autoComplete} value={form[key]} onChange={(e) => setForm({ ...form, [key]: e.target.value })} className={INPUT} /></label>
  );
  return (
    <form className="flex flex-col gap-3" onSubmit={(e) => { e.preventDefault(); setNote(""); save.run(undefined); }}>
      {field("current", "Current password", "current-password")}
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        {field("next", "New password", "new-password", 8)}
        {field("repeat", "Repeat new password", "new-password")}
      </div>
      <p className={HINT}>At least 8 characters. Your other devices are signed out.</p>
      <button type="submit" disabled={save.busy} className={`${PRIMARY} self-start`}>{save.busy ? "Saving…" : "Change password"}</button>
      <Result note={note} error={save.error} />
    </form>
  );
}

function LeaveForm() {
  const [open, setOpen] = useState(false);
  const [password, setPassword] = useState("");
  const leave = useSaveAction(() => householdApi.leave(password), () => window.location.reload());
  if (!open) return <button type="button" onClick={() => setOpen(true)} className={`${BUTTON} self-start text-warn`}>Leave organization</button>;
  return (
    <form className="flex flex-col gap-3" onSubmit={(e) => { e.preventDefault(); leave.run(undefined); }}>
      <p className="text-sm text-ink-2">You will be signed out and can&apos;t sign in again unless the owner lets you back in. Your photo, email and WhatsApp number are deleted. Your name stays on bills and payments.</p>
      <label className={LABEL}>Your password<input required type="password" autoComplete="current-password" value={password} onChange={(e) => setPassword(e.target.value)} className={INPUT} /></label>
      <div className="flex flex-wrap gap-2">
        <button type="submit" disabled={leave.busy} className="min-h-11 rounded-[10px] bg-warn px-4 text-sm font-semibold text-white disabled:opacity-50">{leave.busy ? "Leaving…" : "Leave"}</button>
        <button type="button" onClick={() => { setOpen(false); setPassword(""); leave.reset(); }} className={BUTTON}>Stay</button>
      </div>
      <Result note="" error={leave.error} />
    </form>
  );
}

/** Lets a member change their own photo, details and password, or leave. */
export function ProfileCard({ user }: { user: Member }) {
  const { data: session } = useQuery({ queryKey: ["session"], queryFn: householdApi.session });
  return (
    <section aria-label="Your profile" className="flex min-w-0 flex-col gap-5">
      <Card className="gap-4">
        <h2 className={HEADING}>Your profile</h2>
        <PhotoForm user={user} />
        <DetailsForm user={user} savedEmail={session?.email ?? ""} />
      </Card>
      <Card className="gap-4">
        <h2 className={HEADING}>Change password</h2>
        <PasswordForm />
      </Card>
      {!user.isOwner && (
        <Card className="gap-3">
          <h2 className={HEADING}>Leave</h2>
          <LeaveForm />
        </Card>
      )}
    </section>
  );
}
