import { useQuery } from "@tanstack/react-query";
import { Building2, ChevronLeft, ChevronRight, CreditCard, Hash, Mail, MessageCircle, Palette, ToggleRight, UserRound, type LucideIcon } from "lucide-react";
import { PageHeader } from "@/components/ui/PageHeader";
import { ApprovalCard, OrganizationDetailsCard, FeaturesCard } from "@/features/organization/OrganizationCard";
import { useOrganization } from "@/features/organization/useOrganization";
import { PlanCard } from "@/features/plans/PlanCard";
import { plansApi } from "@/features/plans/plansApi";
import { AccountCodesCard } from "@/features/records/AccountCodesCard";
import { BrandingCard } from "./BrandingCard";
import { EmailSettingsCard } from "./EmailSettingsCard";
import { householdApi } from "./householdApi";
import { ProfileCard } from "./ProfileCard";
import { ThemeCard } from "./ThemeCard";
import type { Member } from "./types";
import { WhatsAppSettings } from "./WhatsAppSettings";

interface Section { id: string; name: string; note: string; icon: LucideIcon; content: React.ReactNode; status?: string; wide?: boolean }

const NOT_SET_UP = "Not set up";
const scrollToTop = () => window.scrollTo(0, 0);

function SectionList({ title, sections, current }: { title: string; sections: Section[]; current: string }) {
  return (
    <div className="flex flex-col gap-1.5">
      <h2 className="px-1 text-[13px] font-semibold text-muted">{title}</h2>
      <ul className="overflow-hidden rounded-2xl border border-line bg-white lg:flex lg:flex-col lg:gap-0.5 lg:border-0 lg:bg-transparent">
        {sections.map((s) => {
          const on = s.id === current;
          return (
            <li key={s.id} className="border-b border-line-soft last:border-0 lg:border-0">
              <a href={`#settings/${s.id}`} aria-current={on ? "page" : undefined} onClick={scrollToTop} className={`flex min-h-16 items-center gap-3 px-4 py-2.5 hover:bg-soft lg:min-h-11 lg:rounded-[10px] lg:px-3 lg:py-2 ${on ? "lg:bg-accent-soft lg:text-accent-ink" : ""}`}>
                <s.icon size={20} aria-hidden className={`flex-none text-muted ${on ? "lg:text-accent" : ""}`} />
                <span className="flex min-w-0 flex-1 flex-col">
                  <span className="text-[15px] font-semibold">{s.name}</span>
                  <span className="text-[13px] text-muted lg:hidden">{s.note}</span>
                </span>
                {s.status && <span className="max-w-[40%] truncate text-[13px] text-muted">{s.status}</span>}
                <ChevronRight size={18} aria-hidden className="flex-none text-muted lg:hidden" />
              </a>
            </li>
          );
        })}
      </ul>
    </div>
  );
}

/** Everyone's own profile and theme, and for the owner everything about the organization. On a phone the list comes first and a section replaces it. */
export function SettingsPage({ user, section }: { user: Member; section?: string }) {
  const { isOrganization, has } = useOrganization();
  const { isOwner } = user;
  const { data: email } = useQuery({ queryKey: ["email-settings"], queryFn: householdApi.emailSettings, enabled: isOwner });
  const { data: whatsApp } = useQuery({ queryKey: ["whatsapp-settings"], queryFn: householdApi.whatsAppStatus, enabled: isOwner });
  const { data: plan } = useQuery({ queryKey: ["plan"], queryFn: plansApi.page, enabled: isOwner && isOrganization });

  const own: Section[] = [
    { id: "profile", name: "Your profile", note: "Photo, name, email and password", icon: UserRound, content: <ProfileCard user={user} /> },
    { id: "theme", name: "Your theme", note: "The colours you see", icon: Palette, content: <ThemeCard user={user} /> },
  ];
  const shared: Section[] = !isOwner ? [] : [
    { id: "branding", name: isOrganization ? "Name & details" : "Name & branding", note: isOrganization ? "Name, logo, colours, address and tax number" : "Name, logo and colours", icon: Building2, content: <><BrandingCard />{isOrganization && <OrganizationDetailsCard />}</> },
    ...(isOrganization ? [
      { id: "features", name: "Features & approval", note: "What your organization uses, and the approval limit", icon: ToggleRight, content: <><FeaturesCard /><ApprovalCard /></> },
      ...(has("accountCodes") ? [{ id: "codes", name: "Account codes", note: "Codes for your accounting software", icon: Hash, content: <AccountCodesCard /> }] : []),
      { id: "plan", name: "Plan & payment", note: "Your plan, limits, payments and receipts", icon: CreditCard, content: <PlanCard />, status: plan?.plans.find((p) => p.id === plan.planId)?.name, wide: true },
    ] : []),
    { id: "email", name: "Email", note: "The account that sends invitations", icon: Mail, content: <EmailSettingsCard />, status: email && !email.configured ? NOT_SET_UP : undefined },
    { id: "whatsapp", name: "WhatsApp", note: "The number that receives bills", icon: MessageCircle, content: <WhatsAppSettings />, status: whatsApp && !whatsApp.configured ? NOT_SET_UP : undefined },
  ];
  const chosen = [...own, ...shared].find((s) => s.id === section);
  const current = chosen ?? own[0];
  return (
    <>
      <div className={chosen ? "hidden lg:block" : ""}><PageHeader title="Settings" /></div>
      {chosen && <a href="#settings" onClick={scrollToTop} className="-ml-2 inline-flex min-h-11 items-center gap-1 self-start pr-3 text-[15px] font-semibold text-accent-ink lg:hidden"><ChevronLeft size={20} aria-hidden />All settings</a>}
      <div className="grid grid-cols-1 items-start gap-6 lg:grid-cols-[248px_minmax(0,1fr)]">
        <nav aria-label="Settings" className={`flex-col gap-5 lg:sticky lg:top-8 lg:flex ${chosen ? "hidden" : "flex"}`}>
          <SectionList title="You" sections={own} current={current.id} />
          {shared.length > 0 && <SectionList title={isOrganization ? "Your organization" : "Your household"} sections={shared} current={current.id} />}
        </nav>
        <div key={current.id} className={`min-w-0 flex-col gap-5 lg:flex ${chosen ? "flex" : "hidden"} ${current.wide ? "" : "max-w-[720px]"}`}>{current.content}</div>
      </div>
    </>
  );
}
