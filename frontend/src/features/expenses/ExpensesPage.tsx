import { keepPreviousData, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { PageHeader } from "@/components/ui/PageHeader";
import { Segments } from "@/components/ui/Segments";
import { BUTTON } from "@/features/household/ui";
import { useAccess } from "@/features/household/useAccess";
import { WaitingBills } from "@/features/organization/WaitingBills";
import { api } from "@/lib/api";
import { NO_FILTERS, type Filters } from "@/lib/types";
import { AlertsBanner } from "./AlertsBanner";
import { FilterBar } from "./FilterBar";
import { ItemTotals } from "./ItemTotals";
import { RecentBills } from "./RecentBills";
import { ScanPanel } from "./ScanPanel";
import { SpendingPanel } from "./SpendingPanel";
import { useBillScan } from "./useBillScan";
import { useDebounced } from "./useDebounced";

/** What was spent, adding a bill, and every bill saved. A new addRequest brings the add panel into view. */
export function ExpensesPage({ addRequest }: { addRequest: number }) {
  const queryClient = useQueryClient();
  const [filters, setFilters] = useState<Filters>(NO_FILTERS);
  const [openId, setOpenId] = useState<number | null>(null);
  const [view, setView] = useState("bills");
  const [lang, setLang] = useState("auto");
  const [flash, setFlash] = useState("");
  const { canEdit } = useAccess("expenses");
  const scan = useBillScan();
  const debounced = useDebounced(filters);

  const { data, isError, refetch } = useQuery({ queryKey: ["dashboard", debounced], queryFn: () => api.dashboard(debounced), placeholderData: keepPreviousData });

  const onSaved = (id: number, message: string) => {
    scan.reset();
    setFlash(message);
    setOpenId(id);
    setView("bills");
    setFilters((f) => ({ ...f, category: "" }));
    queryClient.invalidateQueries();
  };

  const pickFile = (file: File) => {
    setFlash("");
    scan.scanFile(file, lang);
  };

  if (isError && !data) {
    return (
      <div className="flex max-w-xl flex-col items-start gap-3 py-8">
        <h1 className="text-2xl font-bold">The expense service isn&apos;t responding</h1>
        <p className="text-muted">Check that the backend is running, then try again.</p>
        <button type="button" onClick={() => refetch()} className={BUTTON}>Try again</button>
      </div>
    );
  }
  if (!data) return <p className="text-muted" role="status">Loading your bills…</p>;

  return (
    <>
      <PageHeader title="Expenses" />
      <AlertsBanner />
      <WaitingBills onOpen={(id) => { setFilters(NO_FILTERS); setView("bills"); setOpenId(id); }} />
      <FilterBar filters={filters} onChange={setFilters} data={data} />
      <div className={`grid grid-cols-1 items-stretch gap-5 ${canEdit ? "xl:grid-cols-[minmax(0,1fr)_minmax(0,1fr)]" : ""}`}>
        <SpendingPanel data={data} category={filters.category} onCategory={(category) => setFilters({ ...filters, category })} />
        {canEdit && <ScanPanel addRequest={addRequest} scan={scan} lang={lang} onLang={setLang} flash={flash} shops={data.shops} categories={data.allCategories} readerAvailable={data.readerAvailable} onPick={pickFile} onSaved={onSaved} />}
      </div>
      <Segments label="Show" value={view} onChange={setView} options={[{ value: "bills", label: "Bills" }, { value: "items", label: "Items", count: canEdit ? data.itemQuestions.length : 0 }]} />
      {view === "bills" ? <RecentBills data={data} filterKey={JSON.stringify(filters)} openId={openId} onToggle={(id) => setOpenId(id === openId ? null : id)} /> : <ItemTotals data={data} />}
    </>
  );
}
