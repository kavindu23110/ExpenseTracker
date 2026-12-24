import { createContext } from "react";
import { Lock } from "lucide-react";
import { useQuery } from "@tanstack/react-query";
import { goTo } from "@/features/household/useHash";
import { organizationApi } from "./organizationApi";
import { PART_INFO } from "./parts";
import type { Part } from "./types";

/** True inside a page of a feature the plan no longer includes, which hides everything that changes something. */
export const ViewOnlyContext = createContext(false);

/** Wraps a page that can only be viewed and exported now. */
export function ViewOnly({ part, isOwner, children }: { part: Part; isOwner: boolean; children: React.ReactNode }) {
  const { data } = useQuery({ queryKey: ["organization-settings"], queryFn: organizationApi.settings });
  const plan = data?.outsidePlan[part];
  return (
    <ViewOnlyContext value={true}>
      <section aria-label="View only" className="flex flex-wrap items-center gap-3 rounded-2xl bg-warn-soft px-4 py-3.5 text-sm text-warn">
        <Lock size={18} aria-hidden className="flex-none" />
        <p className="min-w-0 flex-1"><strong>View only.</strong> {plan ? `${PART_INFO[part].name}: included in ${plan}` : "Not in any plan now"}. You can still see and export what was entered.</p>
        {isOwner && <button type="button" onClick={() => goTo("settings/plan")} className="min-h-11 font-semibold underline">Change plan</button>}
      </section>
      {children}
    </ViewOnlyContext>
  );
}
