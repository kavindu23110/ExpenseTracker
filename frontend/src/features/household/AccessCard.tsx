import { useQuery } from "@tanstack/react-query";
import { Card } from "@/components/ui/Card";
import { householdApi } from "./householdApi";
import type { Access, Member } from "./types";
import { HEADING, INPUT, LABEL } from "./ui";
import { useSaveAction } from "./useSaveAction";

const AREAS: { key: keyof Access; name: string }[] = [
  { key: "expenses", name: "Expenses" },
  { key: "budgets", name: "Budgets" },
  { key: "shopping", name: "Shopping" },
];
const LEVELS = ["No access", "View only", "Can edit"];

function MemberAccess({ member }: { member: Member }) {
  const save = useSaveAction((access: Access) => householdApi.setAccess(member.id, access));
  return (
    <fieldset className="flex flex-col gap-2 border-b border-line-soft pb-4 last:border-0 last:pb-0">
      <legend className="mb-2 text-[15px] font-semibold">{member.name}</legend>
      <div className="grid grid-cols-1 gap-2 sm:grid-cols-3">
        {AREAS.map((a) => (
          <label key={a.key} className={LABEL}>{a.name}
            <select aria-label={`${member.name}: ${a.name}`} disabled={save.busy} value={member.access[a.key]} onChange={(e) => save.run({ ...member.access, [a.key]: Number(e.target.value) })} className={INPUT}>
              {LEVELS.map((level, i) => <option key={level} value={i}>{level}</option>)}
            </select>
          </label>
        ))}
      </div>
      {save.error && <p role="alert" className="text-sm font-semibold text-warn">{save.error}</p>}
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
        <p className="text-[13px] text-muted">Expenses includes statistics, prices and who owes whom. Budgets includes recurring bills, goals and categories. Shopping includes the pantry. New members can edit everything until you change it here.</p>
      </div>
      {members.map((m) => <MemberAccess key={m.id} member={m} />)}
    </Card>
  );
}
