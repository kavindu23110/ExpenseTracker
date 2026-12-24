/** A part of the app only registered organizations can use, turned on by the owner. */
export type Part = "pettyCash" | "supplierBills" | "taxAndSuppliers" | "projects" | "notesAndFiles" | "subscriptions" | "accountCodes" | "foreignCurrency" | "bankMatching" | "monthClosing";

/** Where the money for a bill came from. */
export type PaidFrom = "pettyCash" | "ownMoney" | "bankOrCard";

export type BillStatus = "counted" | "waiting" | "rejected";

/** What only an organization records about a bill. */
export interface BillRecord {
  status: BillStatus;
  paidFrom: PaidFrom | null;
  enteredBy: string | null;
  enteredOn: string | null;
  decidedBy: string | null;
  decidedOn: string | null;
  rejectedReason: string | null;
  /** True when whoever is signed in may approve or reject it. */
  canDecide: boolean;
  /** The box and advance the money came from, and the box's name. */
  cashBoxId: number | null;
  advanceId: number | null;
  cashBox: string | null;
  voucherNo: number | null;
  hasSeveralPayments: boolean;
  refunded: number;
  recipient: string | null;
  note: string | null;
  /** What still has to be paid to the supplier. */
  unpaid: number;
  extra: BillExtras;
  subscriptionId: number | null;
  payments: { id: number; date: string; amount: number; from: PaidFrom; cashBox: string | null; voucherNo: number | null }[];
  files: { id: number; fileName: string; contentType: string; by: string | null }[];
}

/** What the parts of an organization add to a bill. A due date means it is paid later; the rate is rupees for one unit of the currency. */
export interface BillExtras { dueOn: string | null; billNo: string | null; tax: number | null; projectId: number | null; accountCode: string | null; currency: string | null; foreignAmount: number | null; rate: number | null }

/** What an organization records about a bill, as sent with it. */
export interface MoneySource { paidFrom: PaidFrom | null; cashBoxId: number | null; advanceId: number | null; recipient: string; note: string; extra: BillExtras }

/** A bill waiting for a decision. */
export interface WaitingBill { id: number; merchant: string; category: string; date: string; amount: number; enteredBy: string | null; enteredOn: string | null; canDecide: boolean }

/** A bill in the bin. */
export interface DeletedBill { id: number; merchant: string; date: string; amount: number; deletedBy: string | null; deletedOn: string }

/** One line of a bill's history. */
export interface BillChange { by: string | null; on: string; action: string; details: string | null }

/** The details printed on vouchers and reports, and the approval limit. */
export interface OrganizationDetails { approvalLimit: number | null; address: string | null; phone: string | null; registrationNumber: string | null; taxNumber: string | null }

/** An organization's own settings; built lists the parts that can be turned on, and outsidePlan names the plan that includes each part the current one leaves out. */
export interface OrganizationSettings extends OrganizationDetails { on: Part[]; built: Part[]; outsidePlan: Partial<Record<Part, string | null>> }
