import { call } from "@/features/household/householdApi";
import { ApiError } from "@/lib/api";
import type { AdminPage, CardPayer, PlanPage, SavePlan } from "./types";

/** Calls the routes for an organization's plan, and for the owner of the app. */
export const plansApi = {
  page: () => call<PlanPage>("/api/plan"),
  goTo: (planId: number) => call<void>("/api/plan/next", "POST", { planId }),
  sendSlip: async (planId: number, isYearly: boolean, file: File) => {
    const form = new FormData();
    form.append("planId", String(planId));
    form.append("isYearly", String(isYearly));
    form.append("file", file);
    const res = await fetch("/api/plan/slips", { method: "POST", body: form });
    if (!res.ok) throw new ApiError((await res.json().catch(() => null))?.detail ?? "The slip could not be sent.", res.status);
  },
  cancelSlip: (id: number) => call<void>(`/api/plan/slips/${id}`, "DELETE"),
  startCard: (planId: number, isYearly: boolean, payer: CardPayer) => call<{ url: string; fields: Record<string, string> }>("/api/plan/card", "POST", { planId, isYearly, payer }),
  admin: () => call<AdminPage>("/api/admin"),
  waiting: () => call<{ waiting: number }>("/api/admin/waiting"),
  savePlan: (id: number, plan: SavePlan) => call<void>(`/api/admin/plans/${id}`, "PUT", plan),
  saveBankDetails: (bankDetails: string) => call<void>("/api/admin/bank-details", "PUT", { bankDetails }),
  approve: (id: number) => call<void>(`/api/admin/payments/${id}/approve`, "POST"),
  refuse: (id: number, reason: string) => call<void>(`/api/admin/payments/${id}/refuse`, "POST", { reason }),
};
