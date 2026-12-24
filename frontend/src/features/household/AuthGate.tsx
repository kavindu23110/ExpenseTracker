"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { Card } from "@/components/ui/Card";
import { readLastOrganization, saveLastOrganization } from "@/lib/lastOrganization";
import { DEFAULT_THEME, applyTheme, resolveTheme } from "@/lib/theme";
import { useDebounced } from "@/features/expenses/useDebounced";
import { BrandMark } from "./Brand";
import { householdApi } from "./householdApi";
import { HomeTabs } from "./HomeTabs";
import { BUTTON, INPUT, LABEL, PRIMARY } from "./ui";
import { APP_NAME, useBranding } from "./useBranding";
import { goTo, useHash } from "./useHash";

const JOIN = "join=";
const RESET = "reset=";

const VIEWS = {
  setup: { title: "Create your account", note: "You will be the owner, and can add everyone else afterwards.", button: "Create account" },
  join: { title: "You're invited", note: "Choose a name and password to join.", button: "Create account" },
  organization: { title: "Register an organization", note: "For a household or business of your own, with its own members, bills and branding. You will be the owner.", button: "Create organization" },
  register: { title: "Register", note: "Join an organization that already uses this app. The owner has to approve you before you can sign in.", button: "Register" },
  forgot: { title: "Forgot your password?", note: "Enter the email in your profile, and we'll send you a link to choose a new password.", button: "Send link" },
  reset: { title: "Choose a new password", note: "This signs you out on your other devices.", button: "Save password" },
  signIn: { title: "Sign in", note: "Sign in to see your organization's expenses.", button: "Sign in" },
};

function SignInForm({ needsSetup }: { needsSetup: boolean }) {
  const queryClient = useQueryClient();
  const hash = useHash();
  const link = [JOIN, RESET].find((l) => hash.startsWith(l));
  const token = link ? hash.slice(link.length) : "";
  const [chosen, setChosen] = useState<"signIn" | "register" | "organization" | "forgot">("signIn");
  const [sent, setSent] = useState(false);
  const [last] = useState(readLastOrganization);
  const [organization, setOrganization] = useState(last?.name ?? "");
  const [email, setEmail] = useState("");
  const [name, setName] = useState("");
  const [password, setPassword] = useState("");
  const [repeat, setRepeat] = useState("");
  const view = needsSetup ? "setup" : link === JOIN ? "join" : link === RESET ? "reset" : chosen;
  const { title, note, button } = VIEWS[view];
  const isNew = view !== "signIn";
  const repeats = view === "join" || view === "register" || view === "organization" || view === "reset";
  // Checked while typing: a new organization needs a free name, and joining one needs a name that exists.
  const checks = view === "organization" || view === "register";
  const typed = organization.trim();
  const settled = useDebounced(typed, 400);
  const { data: check } = useQuery({ queryKey: ["organization-exists", settled.toLowerCase()], queryFn: () => householdApi.organizationExists(settled), enabled: checks && settled !== "", retry: false, staleTime: 10_000 });
  const checked = checks && typed !== "" && typed === settled && check;
  const nameProblem = !checked ? "" : view === "organization" ? (check.exists ? "Another organization already uses that name." : "") : check.exists ? "" : "There is no organization with that name.";
  const submit = useMutation({
    mutationFn: async () => {
      if (repeats && password !== repeat) throw new Error("The two passwords are not the same.");
      if (view === "setup") await householdApi.setup(name, password);
      else if (view === "join") await householdApi.acceptInvite(token, name, password);
      else if (view === "register") await householdApi.register(organization, name, password);
      else if (view === "organization") await householdApi.registerOrganization(organization, name, password);
      else if (view === "forgot") await householdApi.forgotPassword(organization, email);
      else if (view === "reset") await householdApi.resetPassword(token, password);
      else await householdApi.login(organization, name, password);
    },
    onSuccess: () => {
      if (view === "register" || view === "forgot") return setSent(true);
      // The link is used up, so it leaves the address bar and the history.
      if (link) {
        window.history.replaceState(null, "", window.location.pathname);
        window.dispatchEvent(new HashChangeEvent("hashchange"));
      }
      // Nothing loaded for one organization may show in another.
      return queryClient.resetQueries();
    },
  });
  const show = (next: typeof chosen) => {
    if (link) goTo("");
    setChosen(next);
    setSent(false);
    setOrganization(next === "organization" ? "" : last?.name ?? "");
    setPassword("");
    setRepeat("");
    submit.reset();
  };
  return (
    <main className="flex min-h-screen flex-col items-center justify-center gap-6 bg-brand px-4 py-8">
      <div className="flex flex-col items-center gap-2 text-center text-white">
        <BrandMark size={48} />
        <p className="text-2xl font-bold tracking-[-0.01em] break-words">{last?.title ?? APP_NAME}</p>
        <p className="max-w-[34ch] text-[15px] text-white/80">Bills, budgets and shopping, shared with the people you choose.</p>
      </div>
      {sent ? (
        <Card label={view === "forgot" ? "Check your email" : "Request sent"} className="w-full max-w-md gap-4">
          <h1 className="text-2xl font-bold">{view === "forgot" ? "Check your email" : "Request sent"}</h1>
          <p role="status" className="text-[15px] text-ink-2">{view === "forgot" ? `If a member uses ${email.trim()}, a link is on its way. It works for an hour. If nothing arrives, ask the owner for help.` : `You can sign in as ${name.trim()} once the owner approves you.`}</p>
          <button type="button" onClick={() => show("signIn")} className={`${BUTTON} self-start`}>Back to sign in</button>
        </Card>
      ) : (
        <Card label={title} className="w-full max-w-md gap-4">
          <div className="flex flex-col gap-1">
            <h1 className="text-2xl font-bold">{title}</h1>
            <p className="text-sm text-muted">{note}</p>
          </div>
          <form className="flex flex-col gap-3" onSubmit={(e) => { e.preventDefault(); submit.mutate(); }}>
            {view === "organization" && <label className={LABEL}>Organization name<input required data-capitalise aria-invalid={!!nameProblem} aria-describedby="organization-check" maxLength={40} autoComplete="organization" value={organization} onChange={(e) => setOrganization(e.target.value)} className={INPUT} /></label>}
            {(view === "signIn" || view === "register" || view === "forgot") && <label className={LABEL}>Organization<input data-capitalise aria-invalid={!!nameProblem} aria-describedby="organization-check" required={view === "register"} placeholder={view === "register" ? undefined : "Home"} maxLength={40} autoComplete="organization" value={organization} onChange={(e) => setOrganization(e.target.value)} className={INPUT} /></label>}
            {checks && <p id="organization-check" role="status" className={`-mt-2 text-sm font-semibold empty:hidden ${nameProblem ? "text-warn" : "text-good"}`}>{nameProblem || (checked && view === "organization" ? "That name is free." : "")}</p>}
            {view === "forgot" && <label className={LABEL}>Email<input required type="email" autoComplete="email" value={email} onChange={(e) => setEmail(e.target.value)} className={INPUT} /></label>}
            {view !== "forgot" && view !== "reset" && <label className={LABEL}>{view === "organization" ? "Your name" : "Name"}<input required data-capitalise maxLength={50} autoComplete="username" value={name} onChange={(e) => setName(e.target.value)} className={INPUT} /></label>}
            {view !== "forgot" && <label className={LABEL}>Password<input required type="password" minLength={isNew ? 8 : undefined} autoComplete={isNew ? "new-password" : "current-password"} value={password} onChange={(e) => setPassword(e.target.value)} className={INPUT} /></label>}
            {repeats && <label className={LABEL}>Repeat password<input required type="password" autoComplete="new-password" value={repeat} onChange={(e) => setRepeat(e.target.value)} className={INPUT} /></label>}
            {submit.isError && <p role="alert" className="text-sm font-semibold text-warn">{submit.error.message}</p>}
            <button type="submit" disabled={submit.isPending || !!nameProblem} className={PRIMARY}>{view === "organization" && submit.isPending ? "Setting up…" : button}</button>
          </form>
          {view === "signIn" && <button type="button" onClick={() => show("forgot")} className="min-h-11 self-start text-sm font-semibold text-accent-ink underline underline-offset-2">Forgot password?</button>}
          {view === "signIn" && <p className="flex items-center justify-between gap-2 border-t border-line-soft pt-3 text-sm text-ink-2">Joining an organization?<button type="button" onClick={() => show("register")} className={BUTTON}>Register</button></p>}
          {view === "signIn" && <p className="flex items-center justify-between gap-2 text-sm text-ink-2">Want one of your own?<button type="button" onClick={() => show("organization")} className={BUTTON}>Register an organization</button></p>}
          {view !== "signIn" && view !== "setup" && <p className="flex items-center justify-between gap-2 border-t border-line-soft pt-3 text-sm text-ink-2">{view === "forgot" || view === "reset" ? "Remember your password?" : "Already have an account?"}<button type="button" onClick={() => show("signIn")} className={BUTTON}>Back to sign in</button></p>}
        </Card>
      )}
    </main>
  );
}

/** Shows the app only to a signed-in member. */
export function AuthGate() {
  // Checked again on return, so access the owner changed shows without a refresh.
  const { data, isError, refetch } = useQuery({ queryKey: ["session"], queryFn: householdApi.session, refetchOnWindowFocus: true });
  const branding = useBranding();
  const hash = useHash();
  const user = data?.user;
  const ready = !!data && !branding.isPending;
  const signedOut = ready && !user;
  const shared = resolveTheme(undefined, branding.data?.theme);
  // The sign-in page keeps the look of the organization last used here, as the server shows it to members only.
  const last = signedOut ? readLastOrganization() : null;
  const { main, highlight } = signedOut ? last ?? DEFAULT_THEME : resolveTheme(user?.theme, branding.data?.theme);
  useEffect(() => {
    if (ready) applyTheme({ main, highlight }, true);
  }, [ready, main, highlight]);
  const name = last?.title ?? APP_NAME;
  const organization = ready && user ? data.organization : null;
  const title = branding.data?.name;
  useEffect(() => {
    if (organization && title) saveLastOrganization({ name: organization, title, main: shared.main, highlight: shared.highlight });
  }, [organization, title, shared.main, shared.highlight]);
  useEffect(() => {
    if (signedOut) document.title = name;
  }, [signedOut, name]);
  if (isError && !data) {
    return (
      <main className="mx-auto flex max-w-xl flex-col items-start gap-3 p-8">
        <h1 className="text-2xl font-bold">The expense service isn&apos;t responding</h1>
        <button type="button" onClick={() => refetch()} className="min-h-11 rounded-[10px] border border-field bg-white px-4 font-semibold">Try again</button>
      </main>
    );
  }
  if (!data || !ready) return <main className="p-8 text-muted" role="status">Loading…</main>;
  // A password link works even where someone is still signed in.
  if (!user || hash.startsWith(RESET)) return <SignInForm needsSetup={data.needsSetup} />;
  return <HomeTabs user={user} />;
}
