import { useQuery } from "@tanstack/react-query";
import { use } from "react";
import { ViewOnlyContext } from "@/features/organization/ViewOnly";
import { householdApi } from "./householdApi";
import type { Access, Feature, Member } from "./types";

export const VIEW = 1;
export const EDIT = 2;

/** What the signed-in member may do in an area. The server checks too; this only decides what to show. */
export function useAccess(area: keyof Access) {
  const { data } = useQuery({ queryKey: ["session"], queryFn: householdApi.session });
  const level = data?.user?.access[area] ?? 0;
  const onlyViewing = use(ViewOnlyContext);
  return { canView: level >= VIEW, canEdit: level >= EDIT && !onlyViewing };
}

/** True unless the owner turned the feature off for the member. */
export const has = (user: Member | null | undefined, feature: Feature) => !user?.featuresOff?.includes(feature);

/** True unless the owner turned the feature off for whoever is signed in. */
export function useFeature(feature: Feature) {
  const { data } = useQuery({ queryKey: ["session"], queryFn: householdApi.session });
  return has(data?.user, feature);
}
