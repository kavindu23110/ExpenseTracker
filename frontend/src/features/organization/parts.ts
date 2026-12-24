import type { Part } from "./types";

/** The name and purpose of each part, and the page where it is used. */
export const PART_INFO: Record<Part, { name: string; note: string; page?: string }> = {
  pettyCash: { name: "Petty cash", note: "Cash boxes with a running balance, top-ups, advances, counts and vouchers.", page: "cash" },
  supplierBills: { name: "Supplier bills", note: "Unpaid bills with due dates, part payments and credit notes.", page: "topay" },
  taxAndSuppliers: { name: "Tax and suppliers", note: "Tax on each bill, and each supplier's details.", page: "suppliers" },
  projects: { name: "Projects", note: "Projects or departments for bills, with budgets.", page: "projects" },
  notesAndFiles: { name: "Notes and files", note: "A note and more files on each bill." },
  subscriptions: { name: "Subscriptions", note: "Services you pay for, with renewal reminders.", page: "subscriptions" },
  accountCodes: { name: "Account codes", note: "Codes for your accounting software.", page: "settings/codes" },
  foreignCurrency: { name: "Foreign currency", note: "Bills in another currency, with the rate used." },
  bankMatching: { name: "Bank matching", note: "Match a bank statement to your bills.", page: "bank" },
  monthClosing: { name: "Month closing", note: "Lock a finished month against changes.", page: "months" },
};

/** The parts as Settings groups them. */
export const PART_GROUPS: { name: string; parts: Part[] }[] = [
  { name: "Paying and cash", parts: ["pettyCash", "supplierBills", "subscriptions"] },
  { name: "Details on bills", parts: ["taxAndSuppliers", "projects", "notesAndFiles", "foreignCurrency"] },
  { name: "Accounting", parts: ["accountCodes", "bankMatching", "monthClosing"] },
];
