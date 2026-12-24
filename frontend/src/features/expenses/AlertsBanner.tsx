import { useQuery } from "@tanstack/react-query";
import { TriangleAlert } from "lucide-react";
import { householdApi } from "@/features/household/householdApi";

const ICON = { budget: "Budget", bill: "Bill due", expiry: "Expiring", cash: "Petty cash", supplier: "To pay", subscription: "Subscription", project: "Project", plan: "Your plan" } as const;

/** Budgets running out, bills due and food about to expire. */
export function AlertsBanner() {
  const { data } = useQuery({ queryKey: ["alerts"], queryFn: householdApi.alerts });
  if (!data || data.length === 0) return null;
  return (
    <section aria-label="Reminders" className="flex gap-3 rounded-2xl bg-warn-soft px-4 py-3.5 text-sm text-warn">
      <TriangleAlert size={20} aria-hidden className="flex-none" />
      <div className="flex min-w-0 flex-col gap-1">
      <h2 className="font-bold">Needs attention</h2>
      <ul className="flex flex-col gap-1">
        {data.map((a, i) => <li key={i}><strong>{ICON[a.kind] ?? "Note"}:</strong> {a.text}</li>)}
      </ul>
      </div>
    </section>
  );
}
