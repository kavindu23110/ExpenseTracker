import { call } from "@/features/household/householdApi";
import { ApiError } from "@/lib/api";
import type { Account, BankPageData, BankTarget, Month, NewBankLine, PayBill, Project, Report, ReportKind, SaveProject, SaveSubscription, SaveSupplier, SubscriptionPage, Supplier, UnpaidBill } from "./types";

async function upload(url: string, file: File) {
  const form = new FormData();
  form.append("file", file);
  const res = await fetch(url, { method: "POST", body: form });
  if (!res.ok) throw new ApiError((await res.json().catch(() => null))?.detail ?? "The file could not be saved.", res.status);
}

const query = (values: Record<string, string>) => new URLSearchParams(Object.entries(values).filter(([, v]) => v));

export interface ReportFilter { from: string; to: string; shop: string }

/** The address of a report as a CSV file. */
export const reportFile = (kind: ReportKind, f: ReportFilter) => `/api/reports/${kind}/export?${query({ ...f })}`;

/** Calls the routes for supplier bills, projects, suppliers, account codes, files, subscriptions and reports. */
export const recordsApi = {
  unpaid: () => call<UnpaidBill[]>("/api/unpaid"),
  sameInvoice: (shop: string, billNo: string, except?: number) => call<{ id: number; date: string; amount: number }[]>(`/api/bills/same-invoice?${query({ shop, billNo, except: except ? String(except) : "" })}`),
  pay: (id: number, payment: PayBill) => call<void>(`/api/bills/${id}/payments`, "POST", payment),
  removePayment: (id: number, payment: number) => call<void>(`/api/bills/${id}/payments/${payment}`, "DELETE"),
  credit: (id: number, credit: { amount: number; date: string; number: string }) => call<void>(`/api/bills/${id}/credits`, "POST", credit),
  addFile: (kind: "bills" | "subscriptions", id: number, file: File) => upload(`/api/${kind}/${id}/files`, file),
  removeFile: (kind: "bills" | "subscriptions", file: number) => call<void>(kind === "bills" ? `/api/files/${file}` : `/api/subscriptions/files/${file}`, "DELETE"),
  projects: () => call<Project[]>("/api/projects"),
  addProject: (project: SaveProject) => call<{ id: number }>("/api/projects", "POST", project),
  changeProject: (id: number, project: SaveProject) => call<void>(`/api/projects/${id}`, "PUT", project),
  removeProject: (id: number) => call<void>(`/api/projects/${id}`, "DELETE"),
  suppliers: () => call<Supplier[]>("/api/suppliers"),
  saveSupplier: (supplier: SaveSupplier) => call<void>("/api/suppliers", "PUT", supplier),
  accounts: () => call<Account[]>("/api/accounts"),
  saveAccounts: (accounts: Account[]) => call<void>("/api/accounts", "PUT", { accounts }),
  subscriptions: () => call<SubscriptionPage>("/api/subscriptions"),
  addSubscription: (s: SaveSubscription) => call<{ id: number }>("/api/subscriptions", "POST", s),
  changeSubscription: (id: number, s: SaveSubscription) => call<void>(`/api/subscriptions/${id}`, "PUT", s),
  cancelSubscription: (id: number) => call<void>(`/api/subscriptions/${id}/cancel`, "POST"),
  resumeSubscription: (id: number) => call<void>(`/api/subscriptions/${id}/resume`, "POST"),
  removeSubscription: (id: number) => call<void>(`/api/subscriptions/${id}`, "DELETE"),
  bank: () => call<BankPageData>("/api/bank"),
  uploadBankLines: (lines: NewBankLine[]) => call<{ added: number; skipped: number }>("/api/bank/lines", "POST", { lines }),
  removeBankUpload: (no: number) => call<void>(`/api/bank/uploads/${no}`, "DELETE"),
  matchBankLine: (id: number, target: BankTarget) => call<void>(`/api/bank/lines/${id}/match`, "POST", { kind: target.kind, id: target.id }),
  ignoreBankLine: (id: number, reason: string) => call<void>(`/api/bank/lines/${id}/ignore`, "POST", { reason }),
  clearBankLine: (id: number) => call<void>(`/api/bank/lines/${id}/clear`, "POST"),
  billFromBankLine: (id: number, bill: { shop: string; item: string; category: string }) => call<{ id: number }>(`/api/bank/lines/${id}/bill`, "POST", bill),
  months: () => call<Month[]>("/api/months"),
  closeMonth: (month: string) => call<void>(`/api/months/${month}/close`, "POST"),
  reopenMonth: (month: string, reason: string) => call<void>(`/api/months/${month}/reopen`, "POST", { reason }),
  reportKinds: () => call<ReportKind[]>("/api/reports"),
  report: (kind: ReportKind, f: ReportFilter) => call<Report>(`/api/reports/${kind}?${query({ ...f })}`),
};
