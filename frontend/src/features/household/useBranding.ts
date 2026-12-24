import { useQuery } from "@tanstack/react-query";
import { householdApi } from "./householdApi";

export const APP_NAME = "Expense tracker";

/** The household's name, colours and logo. */
export const useBranding = () => useQuery({ queryKey: ["branding"], queryFn: householdApi.branding, staleTime: 60_000 });
