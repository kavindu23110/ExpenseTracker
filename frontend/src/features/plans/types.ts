import type { Part } from "@/features/organization/types";

/** A plan. No maximum means no limit, and no price means it can't be bought for that time. */
export interface Plan { id: number; name: string; monthlyPrice: number | null; yearlyPrice: number | null; maxMembers: number | null; dailyScans: number; parts: Part[] }

export type SavePlan = Omit<Plan, "id">;

export type PlanPaymentStatus = "waiting" | "paid" | "refused" | "cancelled" | "failed" | "chargedBack";

/** A payment for a plan. */
export interface PlanPayment { id: number; plan: string; isYearly: boolean; amount: number; method: "bankTransfer" | "card"; reference: string; by: string; createdOn: string; status: PlanPaymentStatus; decidedOn: string | null; reason: string | null; from: string | null; until: string | null }

/** An organization's plan, use and payments. */
export interface PlanPage { planId: number; isTrial: boolean; until: string | null; isLate: boolean; worksUntil: string | null; nextPlanId: number | null; members: number; scansToday: number; plans: Plan[]; bankDetails: string | null; transferReference: string; cardReady: boolean; seller: string; payments: PlanPayment[] }

/** Who pays, for the card company. */
export interface CardPayer { firstName: string; lastName: string; email: string; phone: string; address: string; city: string }

/** What the app's owner sees of an organization. */
export interface AdminOrganization { id: number; name: string; plan: string; isTrial: boolean; isLate: boolean; until: string | null; members: number | null; scansToday: number }

/** The App administration page. */
export interface AdminPage { plans: Plan[]; bankDetails: string | null; cardReady: boolean; organizations: AdminOrganization[]; payments: { organization: string; transferReference: string; payment: PlanPayment }[] }
