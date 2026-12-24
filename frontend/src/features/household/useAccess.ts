import { useQuery } from "@tanstack/react-query";
import { householdApi } from "./householdApi";
import type { Access } from "./types";

export const VIEW = 1;
export const EDIT = 2;

/** What the signed-in member may do in an area. The server checks too; this only decides what to show. */
export function useAccess(area: keyof Access) {
  const { data } = useQuery({ queryKey: ["session"], queryFn: householdApi.session });
  const level = data?.user?.access[area] ?? 0;
  return { canView: level >= VIEW, canEdit: level >= EDIT };
}
