import { useState } from "react";
import { SelectField, TextField } from "@/components/ui/Field";
import { ActionWindow } from "@/features/cash/ActionWindow";
import { INPUT, LABEL } from "@/features/household/ui";
import { money2 } from "@/lib/format";
import { plansApi } from "./plansApi";
import type { Plan, PlanPage } from "./types";

/** Sends the browser to the card company with a form, as it asks for. */
function openCheckout({ url, fields }: { url: string; fields: Record<string, string> }) {
  const form = document.createElement("form");
  Object.assign(form, { method: "post", action: url });
  for (const [name, value] of Object.entries(fields)) form.append(Object.assign(document.createElement("input"), { type: "hidden", name, value }));
  document.body.append(form);
  form.submit();
}

const PAYER = [
  ["firstName", "First name", "given-name", "text"],
  ["lastName", "Last name", "family-name", "text"],
  ["email", "Email", "email", "email"],
  ["phone", "Phone", "tel", "tel"],
  ["address", "Address", "street-address", "text"],
  ["city", "City", "address-level2", "text"],
] as const;

/** Buys time on a plan, by card or bank transfer. */
export function BuyWindow({ plan, page, note, onClose }: { plan: Plan; page: PlanPage; note: string; onClose: () => void }) {
  const times = [plan.monthlyPrice !== null && { value: "month", label: `1 month, ${money2(plan.monthlyPrice)}` }, plan.yearlyPrice !== null && { value: "year", label: `1 year, ${money2(plan.yearlyPrice)}` }].filter((t) => t !== false);
  const ways = [page.cardReady && { value: "card", label: "Card" }, page.bankDetails !== null && { value: "transfer", label: "Bank transfer" }].filter((w) => w !== false);
  const [time, setTime] = useState(times[0].value);
  const [way, setWay] = useState(ways[0].value);
  const [slip, setSlip] = useState<File | null>(null);
  const [payer, setPayer] = useState({ firstName: "", lastName: "", email: "", phone: "", address: "", city: "" });
  const isYearly = time === "year";
  const submit = async () => {
    if (way === "card") return openCheckout(await plansApi.startCard(plan.id, isYearly, payer));
    if (!slip) throw new Error("Choose the slip.");
    await plansApi.sendSlip(plan.id, isYearly, slip);
  };
  return (
    <ActionWindow title={`Pay for ${plan.name}`} note={note} action={way === "card" ? "Continue to card payment" : "Send slip"} submit={submit} onClose={onClose}>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <SelectField id="buy-time" label="Time" value={time} onChange={setTime} options={times} />
        <SelectField id="buy-way" label="Pay by" value={way} onChange={setWay} options={ways} />
      </div>
      {way === "transfer" ? (
        <>
          <div className="rounded-[10px] bg-soft px-4 py-3 text-sm">
            <p className="break-words whitespace-pre-line">{page.bankDetails}</p>
            <p className="pt-2">Reference: <strong>{page.transferReference}</strong></p>
          </div>
          <label className={LABEL}>Slip<input type="file" required accept="image/jpeg,image/png,image/webp,application/pdf" onChange={(e) => setSlip(e.target.files?.[0] ?? null)} className={`${INPUT} py-2`} /></label>
          <p className="text-[13px] text-muted">The plan changes once {page.seller} has approved the slip.</p>
        </>
      ) : (
        <>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            {PAYER.map(([key, label, autoComplete, type]) => <TextField key={key} id={`buy-${key}`} label={label} type={type} required maxLength={100} autoComplete={autoComplete} value={payer[key]} onChange={(e) => setPayer({ ...payer, [key]: e.target.value })} />)}
          </div>
          <p className="text-[13px] text-muted">These go to the card company, which asks for your card on its own page. This app never sees your card and doesn&apos;t keep these details.</p>
        </>
      )}
    </ActionWindow>
  );
}
