import type { PaidFrom } from "@/features/organization/types";

/** A bill that still has to be paid, with how long it has been due. */
export interface UnpaidBill { id: number; supplier: string; billNo: string | null; date: string; dueOn: string; amount: number; unpaid: number; age: "notDue" | "to30" | "to60" | "older" }

/** A project or department. Spent is what its budget is about; total is everything. */
export interface Project { id: number; name: string; budget: number | null; isMonthly: boolean; isHidden: boolean; spent: number; total: number }
export type SaveProject = Pick<Project, "name" | "budget" | "isMonthly" | "isHidden">;

/** A shop with its supplier details. */
export interface Supplier { shop: string; bills: number; total: number; unpaid: number; taxNumber: string | null; phone: string | null; email: string | null; address: string | null }
export type SaveSupplier = Pick<Supplier, "shop" | "taxNumber" | "phone" | "email" | "address">;

export type AccountKind = "bank" | "pettyCash" | "owedToMembers" | "owedToSuppliers" | "tax" | "advances" | "cashDifferences" | "notRecorded";

/** The accounting code of a category or of another account. */
export interface Account { category: string | null; kind: AccountKind | null; code: string | null }

export type RenewalCycle = "monthly" | "quarterly" | "yearly";

/** What is typed in about a subscription. The cost is in its own currency when it has one. */
export interface SaveSubscription {
  name: string; supplier: string; category: string; cost: number; currency: string | null; rate: number | null; cycle: RenewalCycle; renewsOn: string;
  noticeDays: number | null; responsible: string | null; users: number | null; note: string | null; chargedAutomatically: boolean;
}

/** A service the organization pays for, with the bills it added. */
export interface Subscription extends SaveSubscription { id: number; cancelBy: string | null; cancelledOn: string | null; monthlyCost: number; yearlyCost: number; bills: { id: number; date: string; amount: number }[]; files: Attachment[] }
export interface SubscriptionPage { monthlyCost: number; yearlyCost: number; subscriptions: Subscription[]; suggestions: { merchant: string; amount: number; dayOfMonth: number; category: string; months: number }[] }

/** An extra file kept with a bill or subscription. */
export interface Attachment { id: number; fileName: string; contentType: string; by: string | null }

export interface PayBill { amount: number; date: string; from: PaidFrom; cashBoxId: number | null }

/** A report as a table. */
export interface Report { title: string; columns: { name: string; isMoney: boolean }[]; rows: (string | number | null)[][]; total: (string | number | null)[] | null }
export type ReportKind = "member" | "project" | "tax" | "supplier" | "unpaid" | "account" | "accounting";

/** One line read from a bank statement; below zero for money that left the bank. */
export interface NewBankLine { date: string; description: string; amount: number }

/** A payment or cash movement that went through the bank. */
export interface BankTarget { kind: "payment" | "movement"; id: number; date: string; amount: number; text: string; billId: number | null }
export interface BankLine extends NewBankLine { id: number; state: "open" | "matched" | "ignored"; match: BankTarget | null; reason: string | null; by: string | null; suggestions: BankTarget[] }
export interface BankPageData { lines: BankLine[]; missing: BankTarget[]; uploads: { no: number; by: string; on: string; lines: number; open: number }[] }

/** A month that is over; checks are what is unfinished while it is open. */
export interface Month {
  month: string; isClosed: boolean; bills: number; total: number;
  checks: { waiting: number; openAdvances: number; uncountedBoxes: string[]; openBankLines: number } | null;
  history: { closedBy: string; closedOn: string; reopenedBy: string | null; reopenedOn: string | null; reason: string | null }[];
}
