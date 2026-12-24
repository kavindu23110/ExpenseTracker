import { useQuery } from "@tanstack/react-query";
import { Card } from "@/components/ui/Card";
import { organizationApi } from "@/features/organization/organizationApi";
import { useOrganization } from "@/features/organization/useOrganization";
import { householdApi } from "./householdApi";
import type { Access, Feature, Member, MemberRole } from "./types";
import { HEADING, INPUT, LABEL } from "./ui";
import { EDIT, VIEW } from "./useAccess";
import { useSaveAction } from "./useSaveAction";

const AREAS: { key: keyof Access; name: string }[] = [
  { key: "expenses", name: "Expenses" },
  { key: "budgets", name: "Budgets" },
  { key: "shopping", name: "Shopping" },
];
// Each needs its area, and some need to change things there.
const FEATURES: { key: Feature; name: string; area?: keyof Access; needs: number }[] = [
  { key: "scanBills", name: "Scan bills", area: "expenses", needs: EDIT },
  { key: "deleteBills", name: "Delete bills", area: "expenses", needs: EDIT },
  { key: "whatsAppBills", name: "Bills by WhatsApp", area: "expenses", needs: EDIT },
  { key: "exportBills", name: "Export bills", area: "expenses", needs: VIEW },
  { key: "statistics", name: "Statistics", area: "expenses", needs: VIEW },
  { key: "prices", name: "Prices", area: "expenses", needs: VIEW },
  { key: "whoOwesWhom", name: "Who owes whom", area: "expenses", needs: VIEW },
  { key: "toBuyList", name: "To buy list", area: "shopping", needs: VIEW },
  { key: "pantry", name: "Pantry", area: "shopping", needs: VIEW },
  { key: "reminders", name: "Reminders", needs: VIEW },
];
const LEVELS = ["No access", "View only", "Can edit"];

function MemberAccess({ member }: { member: Member }) {
  const save = useSaveAction((access: Access) => householdApi.setAccess(member.id, access));
  const switchFeature = useSaveAction((off: Feature[]) => householdApi.setFeatures(member.id, off));
  const { isOrganization } = useOrganization();
  const changeRole = useSaveAction((role: MemberRole) => organizationApi.setRole(member.id, role));
  const accountant = member.role === "accountant";
  const off = member.featuresOff ?? [];
  const error = save.error || switchFeature.error || changeRole.error;
  return (
    <fieldset className="flex flex-col gap-2 border-b border-line-soft pb-4 last:border-0 last:pb-0">
      <legend className="mb-2 text-[15px] font-semibold">{member.name}</legend>
      {isOrganization && (
        <label className={LABEL}>Role
          <select aria-label={`${member.name}: Role`} disabled={changeRole.busy} value={member.role} onChange={(e) => changeRole.run(e.target.value as MemberRole)} className={INPUT}>
            <option value="member">Member</option>
            <option value="approver">Approver: approves other people&apos;s bills above the limit</option>
            <option value="accountant">Accountant: sees and exports every record, changes none</option>
          </select>
        </label>
      )}
      <div className="grid grid-cols-1 gap-2 sm:grid-cols-3">
        {AREAS.map((a) => (
          <label key={a.key} className={LABEL}>{a.name}
            <select aria-label={`${member.name}: ${a.name}`} disabled={save.busy || (accountant && a.key === "expenses")} value={member.access[a.key]} onChange={(e) => save.run({ ...member.access, [a.key]: Number(e.target.value) })} className={INPUT}>
              {LEVELS.map((level, i) => <option key={level} value={i} disabled={accountant && i === EDIT && a.key === "budgets"}>{level}</option>)}
            </select>
          </label>
        ))}
      </div>
      <div role="group" aria-label={`Features for ${member.name}`} className="grid grid-cols-1 gap-x-4 sm:grid-cols-2">
        {FEATURES.map((f) => {
          const possible = !f.area || member.access[f.area] >= f.needs;
          const on = possible && !off.includes(f.key);
          return (
            <label key={f.key} className={`flex min-h-11 items-center justify-between gap-3 text-sm font-semibold ${possible ? "cursor-pointer" : "text-muted"}`}>
              {f.name}
              <input type="checkbox" role="switch" aria-label={`${member.name}: ${f.name}`} checked={on} disabled={!possible || switchFeature.busy} onChange={() => switchFeature.run(on ? [...off, f.key] : off.filter((x) => x !== f.key))} className="switch" />
            </label>
          );
        })}
      </div>
      {error && <p role="alert" className="text-sm font-semibold text-warn">{error}</p>}
    </fieldset>
  );
}

/** Lets the owner choose what each member can see and change. */
export function AccessCard() {
  const { data } = useQuery({ queryKey: ["members"], queryFn: householdApi.members });
  const members = data?.filter((m) => !m.isOwner) ?? [];
  if (members.length === 0) return null;
  return (
    <Card label="Access" className="gap-4">
      <div className="flex flex-col gap-1">
        <h2 className={HEADING}>Who can do what</h2>
        <p className="text-[13px] text-muted">Expenses includes statistics, prices and who owes whom. Budgets includes recurring bills, goals and categories. Shopping includes the pantry. Then turn single features on or off. New members can use everything until you change it here.</p>
      </div>
      {members.map((m) => <MemberAccess key={m.id} member={m} />)}
    </Card>
  );
}
