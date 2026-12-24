import { call } from "@/features/household/householdApi";
import type { MemberRole } from "@/features/household/types";
import type { BillChange, DeletedBill, OrganizationDetails, OrganizationSettings, PaidFrom, Part, WaitingBill } from "./types";

/** Calls the routes only registered organizations have. */
export const organizationApi = {
  settings: () => call<OrganizationSettings>("/api/organization/settings"),
  saveSettings: (details: OrganizationDetails) => call<void>("/api/organization/settings", "PUT", details),
  setParts: (on: Part[]) => call<void>("/api/organization/parts", "PUT", { on }),
  setRole: (id: number, role: MemberRole) => call<void>(`/api/organization/members/${id}/role`, "PUT", { role }),
  waiting: () => call<WaitingBill[]>("/api/bills/waiting"),
  approve: (id: number, amount: number) => call<void>(`/api/bills/${id}/approve`, "POST", { amount }),
  reject: (id: number, reason: string) => call<void>(`/api/bills/${id}/reject`, "POST", { reason }),
  refund: (id: number, refund: { amount: number; date: string; to: PaidFrom | null; cashBoxId: number | null }) => call<void>(`/api/bills/${id}/refunds`, "POST", refund),
  history: (id: number) => call<BillChange[]>(`/api/bills/${id}/history`),
  bin: () => call<DeletedBill[]>("/api/bin"),
  restore: (id: number) => call<void>(`/api/bin/${id}/restore`, "POST"),
  erase: (id: number) => call<void>(`/api/bin/${id}`, "DELETE"),
};
