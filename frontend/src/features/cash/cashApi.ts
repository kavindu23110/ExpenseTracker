import { call } from "@/features/household/householdApi";
import type { CashOptions, CashPage, CashReport, SaveCashBox } from "./types";

const post = (path: string, body?: unknown) => call<void>(`/api/cash/${path}`, "POST", body);
const period = (from: string, to: string) => new URLSearchParams({ ...(from && { from }), ...(to && { to }) });

/** The address of a box's report as a CSV file. */
export const reportFile = (id: number, from: string, to: string) => `/api/cash/boxes/${id}/report/export?${period(from, to)}`;

/** Calls the petty cash routes. */
export const cashApi = {
  page: () => call<CashPage>("/api/cash"),
  options: () => call<CashOptions>("/api/cash/options"),
  addBox: (box: SaveCashBox) => call<{ id: number }>("/api/cash/boxes", "POST", box),
  changeBox: (id: number, box: SaveCashBox) => call<void>(`/api/cash/boxes/${id}`, "PUT", box),
  removeBox: (id: number) => call<void>(`/api/cash/boxes/${id}`, "DELETE"),
  closeBox: (id: number) => post(`boxes/${id}/close`),
  reopenBox: (id: number) => post(`boxes/${id}/reopen`),
  startHandover: (id: number, to: string) => post(`boxes/${id}/handover`, { to }),
  cancelHandover: (id: number) => call<void>(`/api/cash/boxes/${id}/handover`, "DELETE"),
  confirmHandover: (id: number, counted: number) => post(`boxes/${id}/handover/confirm`, { counted }),
  money: (id: number, entry: { kind: string; amount: number; date: string; note: string }) => post(`boxes/${id}/money`, entry),
  transfer: (id: number, entry: { toBoxId: number; amount: number; date: string; note: string }) => post(`boxes/${id}/transfer`, entry),
  count: (id: number, counted: number, reason: string) => post(`boxes/${id}/count`, { counted, reason }),
  reverse: (movementId: number, reason: string) => post(`movements/${movementId}/reverse`, { reason }),
  giveAdvance: (id: number, advance: { member: string; amount: number; date: string; purpose: string }) => post(`boxes/${id}/advances`, advance),
  settleAdvance: (id: number, returned: number) => post(`advances/${id}/settle`, { returned }),
  reopenAdvance: (id: number, reason: string) => post(`advances/${id}/reopen`, { reason }),
  payBack: (entry: { member: string; amount: number; boxId: number | null; date: string }) => post("pay-back", entry),
  askTopUp: (id: number, amount: number, note: string) => post(`boxes/${id}/top-up-requests`, { amount, note }),
  takeBackTopUp: (id: number) => call<void>(`/api/cash/top-up-requests/${id}`, "DELETE"),
  acceptTopUp: (id: number) => post(`top-up-requests/${id}/accept`),
  refuseTopUp: (id: number, reason: string) => post(`top-up-requests/${id}/refuse`, { reason }),
  report: (id: number, from: string, to: string) => call<CashReport>(`/api/cash/boxes/${id}/report?${period(from, to)}`),
};
