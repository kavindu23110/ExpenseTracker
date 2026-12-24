import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { Card } from "@/components/ui/Card";
import { TextField } from "@/components/ui/Field";
import { PageHeader } from "@/components/ui/PageHeader";
import { Paged, usePages } from "@/components/ui/Paged";
import { ActionWindow } from "@/features/cash/ActionWindow";
import { BUTTON } from "@/features/household/ui";
import { useAccess } from "@/features/household/useAccess";
import { money2 } from "@/lib/format";
import { recordsApi } from "./recordsApi";
import type { Supplier } from "./types";

function SupplierWindow({ supplier, onClose }: { supplier: Supplier; onClose: () => void }) {
  const [form, setForm] = useState({ taxNumber: supplier.taxNumber ?? "", phone: supplier.phone ?? "", email: supplier.email ?? "", address: supplier.address ?? "" });
  const set = (patch: Partial<typeof form>) => setForm({ ...form, ...patch });
  return (
    <ActionWindow title={supplier.shop} action="Save details" submit={() => recordsApi.saveSupplier({ shop: supplier.shop, ...form })} onClose={onClose}>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <TextField id="supplier-tax" label="Tax number" maxLength={50} autoComplete="off" value={form.taxNumber} onChange={(e) => set({ taxNumber: e.target.value })} />
        <TextField id="supplier-phone" label="Phone" type="tel" maxLength={50} autoComplete="off" value={form.phone} onChange={(e) => set({ phone: e.target.value })} />
        <TextField id="supplier-email" label="Email" type="email" maxLength={254} autoComplete="off" value={form.email} onChange={(e) => set({ email: e.target.value })} />
        <TextField id="supplier-address" label="Address" maxLength={300} autoComplete="off" value={form.address} onChange={(e) => set({ address: e.target.value })} />
      </div>
    </ActionWindow>
  );
}

/** Every shop with the details needed to deal with it. */
export function SuppliersPage() {
  const { data } = useQuery({ queryKey: ["suppliers"], queryFn: recordsApi.suppliers });
  const { canEdit } = useAccess("expenses");
  const [q, setQ] = useState("");
  const [editing, setEditing] = useState<Supplier | null>(null);
  const term = q.trim().toLowerCase();
  const pages = usePages((data ?? []).filter((s) => s.shop.toLowerCase().includes(term)), { resetKey: term });
  return (
    <>
      <PageHeader title="Suppliers" note="Every shop on your bills. Merging shops under Expenses keeps the details." />
      <Card label="Suppliers" className="gap-3">
        <TextField id="supplier-search" label="Search" type="search" value={q} onChange={(e) => setQ(e.target.value)} />
        {data && pages.rows.length === 0 && <p className="text-[15px] text-muted">{data.length === 0 ? "No suppliers yet. They come from your bills." : "No supplier has that name."}</p>}
        <Paged label="Suppliers" pages={pages}>
          <ul className="flex flex-col">
            {pages.rows.map((s) => (
              <li key={s.shop} className="flex flex-wrap items-center justify-between gap-x-4 gap-y-2 border-b border-line-soft py-3 last:border-0">
                <span className="flex min-w-0 flex-[1_1_240px] flex-col gap-0.5">
                  <span className="font-semibold break-words">{s.shop}</span>
                  <span className="text-sm text-muted">{s.bills} {s.bills === 1 ? "bill" : "bills"}, {money2(s.total)}{s.unpaid > 0 && `, ${money2(s.unpaid)} to pay`}</span>
                  <span className="text-sm break-words">{[s.taxNumber && `Tax no. ${s.taxNumber}`, s.phone, s.email, s.address].filter(Boolean).join(", ")}</span>
                </span>
                {canEdit && <button type="button" aria-label={`Details of ${s.shop}`} onClick={() => setEditing(s)} className={BUTTON}>Details</button>}
              </li>
            ))}
          </ul>
        </Paged>
      </Card>
      {editing && <SupplierWindow supplier={editing} onClose={() => setEditing(null)} />}
    </>
  );
}
