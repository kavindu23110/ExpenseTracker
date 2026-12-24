import { ApiError } from "@/lib/api";
import type { Theme } from "@/lib/theme";
import type { Access, Alert, Balances, Branding, ChartDesign, ChartPoint, CustomChart, EmailSettings, Feature, Invite, JoinRequest, Member, Pantry, Planning, RecurringEdit, PriceHistoryRow, Session, Statistics, ToBuySuggestion, WhatsAppStatus } from "./types";

/** Calls a route; a failure carries the message to show. */
export async function call<T>(url: string, method = "GET", body?: unknown): Promise<T> {
  const file = body instanceof Blob;
  const res = await fetch(url, {
    method,
    headers: body === undefined || file ? undefined : { "Content-Type": "application/json" },
    body: body === undefined || file ? body : JSON.stringify(body),
  });
  if (res.status === 429) throw new ApiError("Too many attempts. Wait a minute and try again.", res.status);
  if (!res.ok) {
    const problem = await res.json().catch(() => null);
    throw new ApiError(problem?.detail ?? "Something went wrong. Please try again.", res.status);
  }
  return res.status === 204 ? (undefined as T) : res.json();
}

/** Calls the sign-in and household routes. */
export const householdApi = {
  linkWhatsApp: (id: number, number: string) => call<void>(`/api/auth/members/${id}/whatsapp`, "PUT", { number }),
  whatsAppStatus: () => call<WhatsAppStatus>("/api/settings/whatsapp"),
  saveWhatsAppConfig: (config: { verifyToken: string; appSecret: string; accessToken: string; phoneNumberId: string }) => call<void>("/api/settings/whatsapp", "PUT", config),
  clearWhatsAppConfig: () => call<void>("/api/settings/whatsapp", "DELETE"),
  whatsAppCheck: () => call<{ ok: boolean; message: string }>("/api/settings/whatsapp/check", "POST"),
  whatsAppTestMessage: (number: string) => call<{ ok: boolean; message: string }>("/api/settings/whatsapp/test-message", "POST", { number }),
  statistics: () => call<Statistics>("/api/statistics"),
  session: () => call<Session>("/api/auth/session"),
  setup: (name: string, password: string) => call<Member>("/api/auth/setup", "POST", { name, password }),
  login: (organization: string, name: string, password: string) => call<Member>("/api/auth/login", "POST", { organization, name, password }),
  organizationExists: (name: string) => call<{ exists: boolean }>(`/api/organizations/exists?name=${encodeURIComponent(name)}`),
  registerOrganization: (organization: string, name: string, password: string) => call<Member>("/api/organizations", "POST", { organization, name, password }),
  setAccess: (id: number, access: Access) => call<void>(`/api/auth/members/${id}/access`, "PUT", access),
  setFeatures: (id: number, off: Feature[]) => call<void>(`/api/auth/members/${id}/features`, "PUT", { off }),
  saveProfile: (profile: { name: string; whatsAppNumber: string; email: string; currentPassword: string }) => call<void>("/api/auth/profile", "PUT", profile),
  savePhoto: (picture: Blob) => call<void>("/api/auth/profile/photo", "PUT", picture),
  removePhoto: () => call<void>("/api/auth/profile/photo", "DELETE"),
  leave: (password: string) => call<void>("/api/auth/leave", "POST", { password }),
  forgotPassword: (organization: string, email: string) => call<void>("/api/auth/forgot", "POST", { organization, email }),
  resetPassword: (token: string, password: string) => call<void>("/api/auth/reset", "POST", { token, password }),
  changePassword: (current: string, next: string) => call<void>("/api/auth/password", "PUT", { current, new: next }),
  saveTheme: (theme: Theme) => call<void>("/api/auth/theme", "PUT", theme),
  branding: () => call<Branding>("/api/branding"),
  saveBranding: (name: string, theme: Theme) => call<void>("/api/branding", "PUT", { name, theme }),
  saveLogo: (picture: Blob) => call<void>("/api/branding/logo", "PUT", picture),
  removeLogo: () => call<void>("/api/branding/logo", "DELETE"),
  register: (organization: string, name: string, password: string) => call<void>("/api/auth/register", "POST", { organization, name, password }),
  joinRequests: () => call<JoinRequest[]>("/api/auth/requests"),
  approveRequest: (id: number) => call<void>(`/api/auth/requests/${id}/approve`, "POST"),
  declineRequest: (id: number) => call<void>(`/api/auth/requests/${id}`, "DELETE"),
  invites: () => call<Invite[]>("/api/auth/invites"),
  invite: (email: string) => call<void>("/api/auth/invites", "POST", { email }),
  cancelInvite: (id: number) => call<void>(`/api/auth/invites/${id}`, "DELETE"),
  acceptInvite: (token: string, name: string, password: string) => call<Member>("/api/auth/invites/accept", "POST", { token, name, password }),
  emailSettings: () => call<EmailSettings>("/api/settings/email"),
  saveEmailSettings: (settings: { host: string; port: number; address: string; password: string; site: string }) => call<void>("/api/settings/email", "PUT", settings),
  clearEmailSettings: () => call<void>("/api/settings/email", "DELETE"),
  testEmail: () => call<void>("/api/settings/email/test", "POST"),
  logout: () => call<void>("/api/auth/logout", "POST"),
  members: () => call<Member[]>("/api/auth/members"),
  addMember: (name: string, password: string) => call<Member>("/api/auth/members", "POST", { name, password }),
  removeMember: (id: number) => call<void>(`/api/auth/members/${id}`, "DELETE"),

  planning: () => call<Planning>("/api/planning"),
  addCategory: (name: string) => call<void>("/api/categories", "POST", { name }),
  removeCategory: (name: string) => call<void>(`/api/categories/${encodeURIComponent(name)}`, "DELETE"),
  setBudget: (category: string, limit: number | null) => call<void>("/api/budgets", "PUT", { category, limit }),
  addGoal: (name: string, target: number, dueDate: string) => call<void>("/api/goals", "POST", { name, target, dueDate }),
  addSaving: (id: number, amount: number) => call<void>(`/api/goals/${id}/savings`, "POST", { amount }),
  removeGoal: (id: number) => call<void>(`/api/goals/${id}`, "DELETE"),
  addRecurring: (name: string, amount: number, dayOfMonth: number, category: string, addsUnpaid = false) => call<void>("/api/recurring", "POST", { name, amount, dayOfMonth, category, addsUnpaid }),
  payRecurring: (id: number, amount: number) => call<void>(`/api/recurring/${id}/pay`, "POST", { amount }),
  editRecurring: (id: number, edit: RecurringEdit) => call<void>(`/api/recurring/${id}`, "PUT", edit),
  removeRecurring: (id: number) => call<void>(`/api/recurring/${id}`, "DELETE"),

  prices: () => call<PriceHistoryRow[]>("/api/prices"),

  pantry: () => call<Pantry>("/api/pantry"),
  setPantryDetails: (id: number, expiry: string, location: string, lowAt: number | null) => call<void>(`/api/pantry/${id}/details`, "PUT", { expiry: expiry || null, location, lowAt }),
  balances: () => call<Balances>("/api/balances"),
  addSettlement: (from: string, to: string, amount: number) => call<void>("/api/settlements", "POST", { from, to, amount }),
  removeSettlement: (id: number) => call<void>(`/api/settlements/${id}`, "DELETE"),
  alerts: () => call<Alert[]>("/api/alerts"),
  charts: () => call<CustomChart[]>("/api/charts"),
  previewChart: (d: ChartDesign) => call<ChartPoint[]>("/api/charts/preview", "POST", d),
  addChart: (d: ChartDesign) => call<{ id: number }>("/api/charts", "POST", d),
  updateChart: (id: number, d: ChartDesign) => call<void>(`/api/charts/${id}`, "PUT", d),
  removeChart: (id: number) => call<void>(`/api/charts/${id}`, "DELETE"),
  superset: () => call<{ enabled: boolean; publicUrl: string | null; dashboardId: string | null }>("/api/superset"),
  supersetToken: () => call<{ token: string }>("/api/superset/guest-token", "POST"),
  setPantryCategories: (categories: string[]) => call<void>("/api/pantry/categories", "PUT", { categories }),
  addPantry: (name: string, qty: number, unit: string) => call<void>("/api/pantry", "POST", { name, qty, unit }),
  adjustPantry: (id: number, change: number) => call<void>(`/api/pantry/${id}/adjust`, "POST", { change }),
  setPantryQty: (id: number, qty: number) => call<void>(`/api/pantry/${id}/qty`, "PUT", { qty }),
  useUpPantry: (id: number) => call<void>(`/api/pantry/${id}/use-up`, "POST"),
  removePantry: (id: number) => call<void>(`/api/pantry/${id}`, "DELETE"),
  toBuySuggestions: () => call<ToBuySuggestion[]>("/api/shopping/suggestions"),
  lastMonthGroceries: () => call<{ month: string; total: number }>("/api/shopping/last-month"),
  knownItems: () => call<ToBuySuggestion[]>("/api/shopping/known"),
  addShopping: (name: string) => call<void>("/api/shopping", "POST", { name }),
  setShoppingDone: (id: number, done: boolean) => call<void>(`/api/shopping/${id}`, "PUT", { done }),
  setShoppingAmount: (id: number, qty: number | null, unit: string) => call<void>(`/api/shopping/${id}/amount`, "PUT", { qty, unit }),
  removeShopping: (id: number) => call<void>(`/api/shopping/${id}`, "DELETE"),
};
