import { Download } from "lucide-react";
import { useState } from "react";
import { Dialog } from "@/components/ui/Dialog";
import { TextField } from "@/components/ui/Field";
import { BUTTON, PRIMARY } from "@/features/household/ui";

const firstOfMonth = () => {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, "0")}-01`;
};

/** A window that downloads every bill line in a date range as a spreadsheet file. */
export function ExportBills({ onClose }: { onClose: () => void }) {
  const [from, setFrom] = useState(firstOfMonth);
  const [to, setTo] = useState("");
  const query = new URLSearchParams();
  if (from) query.set("from", from);
  if (to) query.set("to", to);
  return (
    <Dialog title="Export bills" note="A CSV file with one row per item, which opens in Excel or Google Sheets. Leave a date blank for no limit." onClose={onClose}>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <TextField id="export-from" label="From" type="date" value={from} onChange={(e) => setFrom(e.target.value)} />
        <TextField id="export-to" label="To" type="date" value={to} onChange={(e) => setTo(e.target.value)} />
      </div>
      <div className="flex flex-wrap justify-end gap-2">
        <button type="button" onClick={onClose} className={BUTTON}>Close</button>
        <a href={`/api/bills/export?${query}`} download className={`${PRIMARY} inline-flex items-center gap-2 hover:text-white`}><Download size={17} aria-hidden />Download CSV</a>
      </div>
    </Dialog>
  );
}
