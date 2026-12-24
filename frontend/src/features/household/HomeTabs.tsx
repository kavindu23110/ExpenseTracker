import { useQuery } from "@tanstack/react-query";
import { Briefcase, CalendarCheck, ChartColumn, Coins, Ellipsis, FileChartColumn, HandCoins, Landmark, ListChecks, LogOut, Package, Plus, ReceiptText, Repeat, Settings, ShieldCheck, Tag, Truck, Users, Wallet, type LucideIcon } from "lucide-react";
import { useEffect, useState } from "react";
import { cashApi } from "@/features/cash/cashApi";
import { PettyCashPage } from "@/features/cash/PettyCashPage";
import { BankPage } from "@/features/records/BankPage";
import { MonthsPage } from "@/features/records/MonthsPage";
import { ProjectsPage } from "@/features/records/ProjectsPage";
import { recordsApi } from "@/features/records/recordsApi";
import { ReportsPage } from "@/features/records/ReportsPage";
import { SubscriptionsPage } from "@/features/records/SubscriptionsPage";
import { SuppliersPage } from "@/features/records/SuppliersPage";
import { ToPayPage } from "@/features/records/ToPayPage";
import { ExpensesPage } from "@/features/expenses/ExpensesPage";
import type { Part } from "@/features/organization/types";
import { useOrganization } from "@/features/organization/useOrganization";
import { ViewOnly } from "@/features/organization/ViewOnly";
import { AdminPage } from "@/features/plans/AdminPage";
import { plansApi } from "@/features/plans/plansApi";
import { Avatar } from "./Avatar";
import { BrandMark, BrandName } from "./Brand";
import { householdApi } from "./householdApi";
import { MembersPage } from "./MembersPage";
import { PantryPage } from "./PantryPage";
import { PlanningPage } from "./PlanningPage";
import { PricesPage } from "./PricesPage";
import { SettingsPage } from "./SettingsPage";
import { StatisticsPage } from "./StatisticsPage";
import { ToBuyPage } from "./ToBuyPage";
import type { Access, Feature, Member } from "./types";
import { EDIT, VIEW, has } from "./useAccess";
import { APP_NAME, useBranding } from "./useBranding";
import { goTo, useHash } from "./useHash";
import { useSignOut } from "./useSignOut";

type Tab = { id: string; name: string; short?: string; icon: LucideIcon; area?: keyof Access; feature?: Feature; part?: Part | "any"; only?: "owner" | "bank" | "app" };

const MONEY: Tab[] = [
  { id: "expenses", name: "Expenses", icon: ReceiptText, area: "expenses" },
  { id: "statistics", name: "Statistics", icon: ChartColumn, area: "expenses", feature: "statistics" },
  { id: "planning", name: "Budgets & bills", short: "Budgets", icon: Wallet, area: "budgets" },
  { id: "prices", name: "Prices", icon: Tag, area: "expenses", feature: "prices" },
];
/** Only for registered organizations. */
const ORGANIZATION: Tab[] = [
  { id: "topay", name: "To pay", icon: HandCoins, area: "expenses", part: "supplierBills" },
  { id: "cash", name: "Petty cash", icon: Coins, area: "expenses", part: "pettyCash" },
  { id: "subscriptions", name: "Subscriptions", icon: Repeat, area: "expenses", part: "subscriptions" },
  { id: "projects", name: "Projects", icon: Briefcase, area: "expenses", part: "projects" },
  { id: "suppliers", name: "Suppliers", icon: Truck, area: "expenses", part: "taxAndSuppliers" },
  { id: "bank", name: "Bank", icon: Landmark, area: "expenses", part: "bankMatching", only: "bank" },
  { id: "months", name: "Month closing", icon: CalendarCheck, part: "monthClosing", only: "owner" },
  { id: "reports", name: "Reports", icon: FileChartColumn, area: "expenses", part: "any" },
];
const HOME: Tab[] = [
  { id: "tobuy", name: "To buy", icon: ListChecks, area: "shopping", feature: "toBuyList" },
  { id: "pantry", name: "Pantry", icon: Package, area: "shopping", feature: "pantry" },
  { id: "members", name: "Members", icon: Users },
  { id: "settings", name: "Settings", icon: Settings },
  { id: "app", name: "App administration", icon: ShieldCheck, only: "app" },
];
const TABS = [...MONEY, ...ORGANIZATION, ...HOME];
const PHONE_START = ["expenses", "tobuy"];
const PHONE_END = ["planning"];

function Count({ value, label, warn }: { value: number; label: string; warn?: boolean }) {
  if (value === 0) return null;
  return <span aria-label={`${value} ${label}`} className={`rounded-full px-1.5 text-xs leading-5 font-bold ${warn ? "bg-sun text-ink" : "bg-white/20 text-white"}`}>{value}</span>;
}

/** The navigation between the app's pages: a sidebar on wide screens, a bottom bar on small ones. */
export function HomeTabs({ user }: { user: Member }) {
  const hash = useHash();
  const [moreOpen, setMoreOpen] = useState(false);
  const [addRequest, setAddRequest] = useState(0);
  const { signOut, signingOut } = useSignOut();
  const organization = useOrganization();
  // Closed months stay locked when the part is turned off, so the page stays too.
  const { data: months } = useQuery({ queryKey: ["months"], queryFn: recordsApi.months, enabled: user.isOwner && organization.isOrganization });
  const hasClosed = !!months?.some((m) => m.isClosed);
  const allowed = (t: Tab): boolean => (t.id === "months" && hasClosed) || (!t.area || user.access[t.area] >= VIEW) && (!t.feature || has(user, t.feature)) && (!t.part || (t.part === "any" ? organization.isOrganization : organization.has(t.part) || organization.isViewOnly(t.part))) && (!t.only || (t.only === "app" ? user.isOwner && !organization.isOrganization : user.isOwner) || (t.only === "bank" && organization.seesBank));
  const tabs = TABS.filter(allowed);
  // A page can have sections of its own, as in settings/plan.
  const [asked, section] = hash.split("/");
  const current = tabs.find((t) => t.id === asked) ?? tabs[0];
  const canAdd = user.access.expenses >= EDIT;
  const brandName = useBranding().data?.name ?? APP_NAME;
  const tab = current.id;
  useEffect(() => { document.title = `${current.name} · ${brandName}`; }, [current.name, brandName]);

  const open = (id: string) => {
    goTo(id);
    setMoreOpen(false);
  };
  const addBill = () => {
    open("expenses");
    setAddRequest((n) => n + 1);
  };
  const { data: planning } = useQuery({ queryKey: ["planning"], queryFn: householdApi.planning, enabled: user.access.budgets >= VIEW });
  const { data: pantry } = useQuery({ queryKey: ["pantry"], queryFn: householdApi.pantry, enabled: user.access.shopping >= VIEW });
  const { data: requests } = useQuery({ queryKey: ["join-requests"], queryFn: householdApi.joinRequests, enabled: user.isOwner });
  const { data: cash } = useQuery({ queryKey: ["cash"], queryFn: cashApi.page, enabled: user.access.expenses >= VIEW && organization.has("pettyCash") });
  const { data: unpaid } = useQuery({ queryKey: ["unpaid"], queryFn: recordsApi.unpaid, enabled: user.access.expenses >= VIEW && organization.has("supplierBills") });
  const { data: slips } = useQuery({ queryKey: ["slips-waiting"], queryFn: plansApi.waiting, enabled: user.isOwner && !organization.isOrganization });
  const cashNews = (cash?.requests.filter((r) => r.canDecide).length ?? 0) + (cash?.boxes.filter((b) => b.isLow || b.handoverTo === user.name).length ?? 0);
  const waiting = <Count value={requests?.length ?? 0} label="waiting to join" warn />;
  const counts: Record<string, React.ReactNode> = {
    tobuy: <Count value={pantry?.shopping.filter((s) => !s.done).length ?? 0} label="items to buy" />,
    planning: <Count value={planning?.remindersDue ?? 0} label="bills need attention" warn />,
    members: waiting,
    app: <Count value={slips?.waiting ?? 0} label="slips to approve" warn />,
    topay: <Count value={unpaid?.filter((b) => b.age !== "notDue").length ?? 0} label="bills overdue" warn />,
    cash: <Count value={cashNews} label="cash boxes need attention" warn />,
  };

  // A feature the plan left out can still be viewed, without anything that changes it.
  const viewOnly = current.part && current.part !== "any" && organization.isViewOnly(current.part) ? current.part : null;
  const viewer = viewOnly ? { ...user, isOwner: false } : user;
  const page = (
    <>
      {tab === "expenses" && <ExpensesPage addRequest={addRequest} />}
      {tab === "topay" && <ToPayPage />}
      {tab === "subscriptions" && <SubscriptionsPage />}
      {tab === "projects" && <ProjectsPage user={viewer} />}
      {tab === "suppliers" && <SuppliersPage />}
      {tab === "bank" && <BankPage />}
      {tab === "months" && <MonthsPage />}
      {tab === "reports" && <ReportsPage />}
      {tab === "cash" && <PettyCashPage user={viewer} />}
      {tab === "statistics" && <StatisticsPage />}
      {tab === "settings" && <SettingsPage user={user} section={section} />}
      {tab === "planning" && <PlanningPage />}
      {tab === "prices" && <PricesPage />}
      {tab === "tobuy" && <ToBuyPage />}
      {tab === "pantry" && <PantryPage />}
      {tab === "members" && <MembersPage user={user} />}
      {tab === "app" && <AdminPage />}
    </>
  );

  const sideGroup = (title: string, group: Tab[]) => group.some(allowed) && (
    <div className="flex flex-col gap-0.5">
      <p className="px-3 pb-1 text-[13px] text-white/65">{title}</p>
      {group.filter(allowed).map((t) => (
        <button key={t.id} type="button" aria-current={tab === t.id ? "page" : undefined} onClick={() => open(t.id)} className={`flex min-h-11 items-center gap-3 rounded-[10px] px-3 text-left text-[15px] font-semibold ${tab === t.id ? "bg-white text-brand" : "text-white/90 hover:bg-white/10"}`}>
          <t.icon size={19} aria-hidden />
          {t.name}
          <span className={`ml-auto ${tab === t.id ? "[&>span]:bg-accent-soft [&>span]:text-accent-ink" : ""}`}>{counts[t.id]}</span>
        </button>
      ))}
    </div>
  );
  const phoneTab = (id: string) => {
    const t = tabs.find((x) => x.id === id);
    if (!t) return null;
    return (
      <button key={id} type="button" aria-current={tab === id ? "page" : undefined} onClick={() => open(id)} className={`relative flex min-h-15 flex-1 flex-col items-center justify-center gap-0.5 text-xs font-semibold ${tab === id ? "text-accent" : "text-muted"}`}>
        <t.icon size={22} strokeWidth={tab === id ? 2.4 : 2} aria-hidden />
        {t.short ?? t.name}
        <span className="absolute top-1 left-1/2 ml-2 [&>span]:bg-sun [&>span]:text-ink">{counts[id]}</span>
      </button>
    );
  };
  const moreTabs = tabs.filter((t) => ![...PHONE_START, ...PHONE_END].includes(t.id));

  return (
    <div className="lg:grid lg:grid-cols-[236px_minmax(0,1fr)]">
      <nav aria-label="Main" className="sticky top-0 hidden h-screen flex-col gap-5 overflow-y-auto bg-brand px-3 py-5 text-white lg:flex">
        <p className="flex min-w-0 items-center gap-2.5 px-3 text-lg leading-tight font-bold tracking-[-0.01em]"><BrandMark size={32} fallback={false} /><span className="min-w-0 break-words"><BrandName /></span></p>
        {canAdd && <button type="button" onClick={addBill} className="flex min-h-12 items-center justify-center gap-2 rounded-xl bg-sun text-[15px] font-bold text-ink hover:bg-sun-hover">
          <Plus size={20} aria-hidden />
          Add a bill
        </button>}
        {sideGroup("Money", MONEY)}
        {sideGroup("Organization", ORGANIZATION)}
        {sideGroup(organization.isOrganization ? "Shared" : "Home", HOME)}
        <div className="mt-auto flex flex-col gap-0.5 border-t border-white/15 pt-3">
          <button type="button" title="Your profile" onClick={() => open("settings/profile")} className="flex min-h-11 items-center gap-2.5 rounded-[10px] px-3 text-left text-sm text-white/75 hover:bg-white/10"><Avatar name={user.name} photo={user.photo} size="small" /><span className="min-w-0 truncate">{user.name}</span></button>
          <button type="button" disabled={signingOut} onClick={signOut} className="flex min-h-11 items-center gap-3 rounded-[10px] px-3 text-left text-[15px] font-semibold text-white/90 hover:bg-white/10">
            <LogOut size={19} aria-hidden />
            Sign out
          </button>
        </div>
      </nav>

      <main className="min-h-screen min-w-0 px-4 pt-5 pb-28 sm:px-6 sm:pt-8 lg:px-8 lg:pb-16">
        <div className="mx-auto flex max-w-[1200px] flex-col gap-5">
          {viewOnly ? <ViewOnly part={viewOnly} isOwner={user.isOwner}>{page}</ViewOnly> : page}
        </div>
      </main>

      {moreOpen && <button type="button" aria-label="Close menu" onClick={() => setMoreOpen(false)} className="fixed inset-0 z-20 bg-ink/40 lg:hidden" />}
      <nav aria-label="Main" className="fixed inset-x-0 bottom-0 z-30 border-t border-line bg-white pb-[env(safe-area-inset-bottom)] lg:hidden">
        {moreOpen && (
          <div className="flex max-h-[70dvh] flex-col overflow-y-auto border-b border-line p-2">
            {moreTabs.map((t) => (
              <button key={t.id} type="button" aria-current={tab === t.id ? "page" : undefined} onClick={() => open(t.id)} className={`flex min-h-12 items-center gap-3 rounded-[10px] px-4 text-left text-base font-semibold ${tab === t.id ? "bg-accent-soft text-accent-ink" : "text-ink-2"}`}>
                <t.icon size={20} aria-hidden />
                {t.name}
                <span className="ml-auto">{counts[t.id]}</span>
              </button>
            ))}
            <button type="button" disabled={signingOut} onClick={signOut} className="flex min-h-12 items-center gap-3 rounded-[10px] px-4 text-left text-base font-semibold text-ink-2">
              <LogOut size={20} aria-hidden />
              Sign out
            </button>
          </div>
        )}
        <div className="mx-auto flex max-w-lg">
          {PHONE_START.map(phoneTab)}
          {canAdd && <button type="button" onClick={addBill} className="flex min-h-15 flex-1 items-center justify-center" aria-label="Add a bill">
            <span className="flex size-12 items-center justify-center rounded-full bg-accent text-white"><Plus size={24} aria-hidden /></span>
          </button>}
          {PHONE_END.map(phoneTab)}
          <button type="button" aria-expanded={moreOpen} onClick={() => setMoreOpen(!moreOpen)} className={`relative flex min-h-15 flex-1 flex-col items-center justify-center gap-0.5 text-xs font-semibold ${moreOpen || moreTabs.some((t) => t.id === tab) ? "text-accent" : "text-muted"}`}>
            <Ellipsis size={22} aria-hidden />
            More
            <span className="absolute top-1 left-1/2 ml-2">{waiting}</span>
          </button>
        </div>
      </nav>
    </div>
  );
}
