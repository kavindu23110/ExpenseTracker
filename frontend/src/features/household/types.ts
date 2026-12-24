import type { Part } from "@/features/organization/types";
import type { Theme } from "@/lib/theme";

/** An organization member. */
export interface Member { id: number; name: string; isOwner: boolean; whatsAppNumber: string | null; access: Access; theme: Theme; featuresOff: Feature[]; photo: string | null; role: MemberRole }

/** A member's part in an organization's approvals; always "member" in the household. */
export type MemberRole = "member" | "approver" | "accountant";

/** Something the owner can turn off for a member. */
export type Feature = "scanBills" | "deleteBills" | "exportBills" | "whatsAppBills" | "statistics" | "prices" | "whoOwesWhom" | "toBuyList" | "pantry" | "reminders";

/** What a member may do in each area: 0 nothing, 1 view, 2 edit. */
export interface Access { expenses: number; budgets: number; shopping: number }

/** The organization's name, colours and logo address. */
export interface Branding { name: string; theme: Theme; logo: string | null }

/** The sign-in state. The email is the member's own, which others never see; the organization is the name typed to sign in; parts are what is turned on in a registered organization, and null in the household. */
export interface Session { needsSetup: boolean; user: Member | null; email: string | null; organization: string | null; parts: Part[] | null; viewOnly: Part[] | null }

/** Someone waiting for the owner to let them in. */
export interface JoinRequest { id: number; name: string; requestedOn: string }

/** An invitation nobody has used yet. */
export interface Invite { id: number; email: string; expiresOn: string; expired: boolean }

/** The account emails are sent from, and the site their links open. */
export interface EmailSettings { configured: boolean; host: string | null; port: number | null; address: string | null; site: string | null }

/** One category's budget this month. */
export interface BudgetRow { category: string; limit: number | null; spent: number; percent: number; over: boolean }

/** A savings goal. */
export interface Goal { id: number; name: string; target: number; dueDate: string; saved: number; monthlyNeeded: number; percent: number }

/** A recurring bill this month. */
export interface RecurringBill { id: number; name: string; amount: number; dayOfMonth: number; category: string; dueDate: string; status: "paid" | "overdue" | "dueSoon" | "upcoming"; upcoming: { month: string; amount: number; dayOfMonth: number; category: string }[]; logged: { date: string; amount: number; category: string }[]; addsUnpaid: boolean }

/** A change to a recurring bill for the months from..until (yyyy-MM); a blank until has no end. */
export interface RecurringEdit { name: string; amount: number; dayOfMonth: number; category: string; from: string; until: string | null; updateLoggedAmount: boolean; updateLoggedCategory: boolean; addsUnpaid: boolean }

/** The planning page. */
export interface Planning { month: string; categories: string[]; budgets: BudgetRow[]; goals: Goal[]; bills: RecurringBill[]; remindersDue: number; customCategories: string[]; subscriptions: Subscription[] }

/** A shop that looks like a monthly charge. */
export interface Subscription { merchant: string; amount: number; dayOfMonth: number; category: string; months: number }

/** Who owes whom. */
export interface Balances {
  members: { member: string; paid: number; share: number; balance: number }[];
  payments: { from: string; to: string; amount: number }[];
  settlements: { id: number; from: string; to: string; amount: number; date: string }[];
}

/** Something that needs attention. */
export interface Alert { kind: "budget" | "bill" | "expiry" | "cash" | "supplier" | "subscription" | "project" | "plan"; text: string }

/** A product's price over time. */
export interface PriceHistoryRow {
  name: string;
  nameSi: string | null;
  unit: string | null;
  points: { date: string; shop: string; price: number; percent: number }[];
  changePercent: number;
  shops: { shop: string; price: number; date: string }[];
}

/** An item bought last month and not yet this month. */
export interface ToBuySuggestion { name: string; nameSi: string | null; qty: number; unit: string | null }

/** The pantry and shopping list. */
export interface Pantry {
  pantry: { id: number; name: string; qty: number; unit: string | null; isOut: boolean; expiry: string | null; location: string | null; lowAt: number | null; isLow: boolean; expiresSoon: boolean }[];
  shopping: { id: number; name: string; done: boolean; qty: number | null; unit: string | null }[];
  categories: string[];
  pantryCategories: string[];
}

/** A payment found in a bank message. */

/** One line of a statistics breakdown. */
export interface StatisticsRow {
  name: string;
  nameSi: string | null;
  amount: number;
}

/** The statistics page. */
export interface Statistics {
  averagePerMonth: number | null;
  months: { month: string; total: number; billCount: number; categories: StatisticsRow[]; shops: StatisticsRow[]; items: StatisticsRow[] }[];
}

/** The WhatsApp section of the settings page. */
export interface WhatsAppStatus { configured: boolean; settings: { name: string; present: boolean }[]; linkedMembers: number; lastReceived: string | null; webhookPath: string }

/** A point of a custom chart. */
export interface ChartPoint { label: string; value: number }

/** What a custom chart shows. */
export interface ChartDesign { title: string; measure: string; groupBy: string; period: string; chartType: string; category: string | null; shop: string | null; top: number }

/** A saved custom chart with its numbers. */
export interface CustomChart extends ChartDesign { id: number; createdBy: string; points: ChartPoint[] }
