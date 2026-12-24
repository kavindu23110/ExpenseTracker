/** The organization last signed in to on this device, so the sign-in page opens as theirs. */
export interface LastOrganization { name: string; title: string; main: string; highlight: string }

const KEY = "last-organization";

export function readLastOrganization(): LastOrganization | null {
  try { return JSON.parse(localStorage.getItem(KEY) ?? "null"); } catch { return null; }
}

export function saveLastOrganization(organization: LastOrganization) {
  try { localStorage.setItem(KEY, JSON.stringify(organization)); } catch { /* Private windows may refuse; the name is typed again next time. */ }
}
