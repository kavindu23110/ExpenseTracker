import { Plus } from "lucide-react";
import { useState } from "react";
import { Badge } from "@/components/ui/Badge";
import { Bar } from "@/components/ui/Bar";
import { Card } from "@/components/ui/Card";
import { SelectField, TextField } from "@/components/ui/Field";
import { PageHeader } from "@/components/ui/PageHeader";
import { ActionWindow } from "@/features/cash/ActionWindow";
import { AmountField } from "@/features/cash/BoxWindows";
import type { Member } from "@/features/household/types";
import { BUTTON, PRIMARY } from "@/features/household/ui";
import { useSaveAction } from "@/features/household/useSaveAction";
import { useProjects } from "@/features/organization/RecordFields";
import { money2 } from "@/lib/format";
import { recordsApi } from "./recordsApi";
import type { Project } from "./types";

function ProjectWindow({ project, onClose }: { project?: Project; onClose: () => void }) {
  const [name, setName] = useState(project?.name ?? "");
  const [budget, setBudget] = useState(project?.budget?.toString() ?? "");
  const [kind, setKind] = useState(project?.isMonthly ? "month" : "whole");
  const submit = () => {
    const saved = { name, budget: budget.trim() === "" ? null : Number(budget), isMonthly: kind === "month", isHidden: project?.isHidden ?? false };
    return project ? recordsApi.changeProject(project.id, saved) : recordsApi.addProject(saved);
  };
  return (
    <ActionWindow title={project ? `Edit ${project.name}` : "New project or department"} action={project ? "Save project" : "Add project"} submit={submit} onClose={onClose}>
      <TextField id="project-name" label="Name" required autoFocus data-capitalise maxLength={80} autoComplete="off" value={name} onChange={(e) => setName(e.target.value)} />
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <AmountField id="project-budget" label="Budget (Rs, optional)" required={false} value={budget} onChange={setBudget} />
        <SelectField id="project-kind" label="The budget is for" value={kind} onChange={setKind} options={[{ value: "whole", label: "The whole project" }, { value: "month", label: "Each month" }]} />
      </div>
    </ActionWindow>
  );
}

function ProjectRow({ project: p, isOwner, onEdit }: { project: Project; isOwner: boolean; onEdit: () => void }) {
  const act = useSaveAction((action: () => Promise<unknown>) => action());
  const percent = p.budget ? Math.round((p.spent / p.budget) * 100) : 0;
  return (
    <li className="flex flex-col gap-2 border-b border-line-soft py-3 last:border-0">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <span className="flex flex-wrap items-center gap-2 font-semibold break-words">{p.name}{p.isHidden && <Badge tone="neutral">Hidden</Badge>}{percent > 100 && <Badge tone="bad">Over budget</Badge>}</span>
        <span className="font-figures text-sm">{money2(p.spent)}{p.budget !== null && ` of ${money2(p.budget)}`}{p.isMonthly && " this month"}</span>
      </div>
      {p.budget !== null && <Bar percent={Math.min(100, percent)} warn={percent > 100} />}
      <div className="flex flex-wrap items-center gap-2">
        {p.isMonthly && <span className="mr-auto text-sm text-muted">{money2(p.total)} in total</span>}
        {isOwner && <button type="button" aria-label={`Edit ${p.name}`} onClick={onEdit} className={BUTTON}>Edit</button>}
        {isOwner && <button type="button" aria-label={`${p.isHidden ? "Show" : "Hide"} ${p.name}`} disabled={act.busy} onClick={() => act.run(() => recordsApi.changeProject(p.id, { ...p, isHidden: !p.isHidden }))} className={BUTTON}>{p.isHidden ? "Show" : "Hide"}</button>}
        {isOwner && p.total === 0 && <button type="button" aria-label={`Delete ${p.name}`} disabled={act.busy} onClick={() => { if (window.confirm(`Delete ${p.name}?`)) act.run(() => recordsApi.removeProject(p.id)); }} className={BUTTON}>Delete</button>}
      </div>
      {act.error && <p role="alert" className="text-sm font-semibold text-warn">{act.error}</p>}
    </li>
  );
}

/** The projects or departments bills belong to, with their budgets. */
export function ProjectsPage({ user }: { user: Member }) {
  const projects = useProjects();
  const [editing, setEditing] = useState<Project | "new" | null>(null);
  return (
    <>
      <PageHeader title="Projects" note="Pick a project or department on each bill to see what it costs.">
        {user.isOwner && <button type="button" onClick={() => setEditing("new")} className={`${PRIMARY} inline-flex items-center gap-2`}><Plus size={18} aria-hidden />New project</button>}
      </PageHeader>
      <Card label="Projects">
        {projects?.length === 0 && <p className="text-[15px] text-muted">No projects yet.{!user.isOwner && " The owner can add them."}</p>}
        <ul className="flex flex-col">{projects?.map((p) => <ProjectRow key={p.id} project={p} isOwner={user.isOwner} onEdit={() => setEditing(p)} />)}</ul>
      </Card>
      {editing && <ProjectWindow project={editing === "new" ? undefined : editing} onClose={() => setEditing(null)} />}
    </>
  );
}
