import { useQuery } from "@tanstack/react-query";
import { use } from "react";
import { householdApi } from "@/features/household/householdApi";
import type { Part } from "./types";
import { ViewOnlyContext } from "./ViewOnly";

/** Which organization-only parts can be used here. The household is not an organization and has none. */
export function useOrganization() {
  const { data } = useQuery({ queryKey: ["session"], queryFn: householdApi.session });
  const parts = data?.parts ?? null;
  const viewOnly = data?.viewOnly ?? [];
  const user = data?.user;
  const onlyViewing = use(ViewOnlyContext);
  return {
    isOrganization: parts !== null,
    hasParts: !!parts?.length,
    has: (part: Part) => !!parts?.includes(part),
    /** Turned on, but outside the plan. */
    isViewOnly: (part: Part) => viewOnly.includes(part),
    canApprove: !onlyViewing && parts !== null && !!user && (user.isOwner || user.role === "approver"),
    seesBank: parts !== null && !!user && (user.isOwner || user.role === "approver" || user.role === "accountant"),
    isOwner: !!user?.isOwner,
  };
}
