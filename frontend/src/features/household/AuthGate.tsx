"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { Card } from "@/components/ui/Card";
import { applyTheme, resolveTheme } from "@/lib/theme";
import { BrandMark, BrandName } from "./Brand";
import { householdApi } from "./householdApi";
import { HomeTabs } from "./HomeTabs";
import { BUTTON, INPUT, LABEL, PRIMARY } from "./ui";
import { APP_NAME, useBranding } from "./useBranding";
import { goTo, useHash } from "./useHash";

const JOIN = "join=";

const VIEWS = {
  setup: { title: "Create your account", note: "You will be the owner, and can add the rest of your household afterwards.", button: "Create account" },
  join: { title: "You're invited", note: "Choose a name and password to join the household.", button: "Create account" },
  register: { title: "Register", note: "The owner has to approve you before you can sign in.", button: "Register" },
  signIn: { title: "Sign in", note: "Sign in to see your household's expenses.", button: "Sign in" },
};

function SignInForm({ needsSetup }: { needsSetup: boolean }) {
  const queryClient = useQueryClient();
  const hash = useHash();
  const token = hash.startsWith(JOIN) ? hash.slice(JOIN.length) : "";
  const [registering, setRegistering] = useState(false);
  const [registered, setRegistered] = useState(false);
  const [name, setName] = useState("");
  const [password, setPassword] = useState("");
  const [repeat, setRepeat] = useState("");
  const view = needsSetup ? "setup" : token ? "join" : registering ? "register" : "signIn";
  const { title, note, button } = VIEWS[view];
  const isNew = view !== "signIn";
  const repeats = view === "join" || view === "register";
  const submit = useMutation({
    mutationFn: async () => {
      if (repeats && password !== repeat) throw new Error("The two passwords are not the same.");
      if (view === "setup") await householdApi.setup(name, password);
      else if (view === "join") await householdApi.acceptInvite(token, name, password);
      else if (view === "register") await householdApi.register(name, password);
      else await householdApi.login(name, password);
    },
    onSuccess: () => {
      if (view === "register") return setRegistered(true);
      // The invitation is used up, so its link leaves the address bar.
      if (view === "join") window.history.replaceState(null, "", window.location.pathname);
      return queryClient.invalidateQueries();
    },
  });
  const show = (register: boolean) => {
    if (token) goTo("");
    setRegistering(register);
    setRegistered(false);
    setPassword("");
    setRepeat("");
    submit.reset();
  };
  return (
    <main className="flex min-h-screen flex-col items-center justify-center gap-6 bg-brand px-4 py-8">
      <div className="flex flex-col items-center gap-2 text-center text-white">
        <BrandMark size={48} />
        <p className="text-2xl font-bold tracking-[-0.01em] break-words"><BrandName /></p>
        <p className="max-w-[34ch] text-[15px] text-white/80">Bills, budgets and shopping for the whole household.</p>
      </div>
      {registered ? (
        <Card label="Request sent" className="w-full max-w-md gap-4">
          <h1 className="text-2xl font-bold">Request sent</h1>
          <p role="status" className="text-[15px] text-ink-2">You can sign in as {name.trim()} once the owner approves you.</p>
          <button type="button" onClick={() => show(false)} className={`${BUTTON} self-start`}>Back to sign in</button>
        </Card>
      ) : (
        <Card label={title} className="w-full max-w-md gap-4">
          <div className="flex flex-col gap-1">
            <h1 className="text-2xl font-bold">{title}</h1>
            <p className="text-sm text-muted">{note}</p>
          </div>
          <form className="flex flex-col gap-3" onSubmit={(e) => { e.preventDefault(); submit.mutate(); }}>
            <label className={LABEL}>Name<input required maxLength={50} autoComplete="username" value={name} onChange={(e) => setName(e.target.value)} className={INPUT} /></label>
            <label className={LABEL}>Password<input required type="password" minLength={isNew ? 8 : undefined} autoComplete={isNew ? "new-password" : "current-password"} value={password} onChange={(e) => setPassword(e.target.value)} className={INPUT} /></label>
            {repeats && <label className={LABEL}>Repeat password<input required type="password" autoComplete="new-password" value={repeat} onChange={(e) => setRepeat(e.target.value)} className={INPUT} /></label>}
            {submit.isError && <p role="alert" className="text-sm font-semibold text-warn">{submit.error.message}</p>}
            <button type="submit" disabled={submit.isPending} className={PRIMARY}>{button}</button>
          </form>
          {view === "signIn" && <p className="flex items-center justify-between gap-2 border-t border-line-soft pt-3 text-sm text-ink-2">New here?<button type="button" onClick={() => show(true)} className={BUTTON}>Register</button></p>}
          {repeats && <p className="flex items-center justify-between gap-2 border-t border-line-soft pt-3 text-sm text-ink-2">Already have an account?<button type="button" onClick={() => show(false)} className={BUTTON}>Back to sign in</button></p>}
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
  const user = data?.user;
  const { main, highlight } = resolveTheme(user?.theme, branding.data?.theme);
  const ready = !!data && !branding.isPending;
  useEffect(() => {
    if (ready) applyTheme({ main, highlight }, true);
  }, [ready, main, highlight]);
  const signedOut = ready && !user;
  const name = branding.data?.name ?? APP_NAME;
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
  if (!user) return <SignInForm needsSetup={data.needsSetup} />;
  return <HomeTabs user={user} />;
}
