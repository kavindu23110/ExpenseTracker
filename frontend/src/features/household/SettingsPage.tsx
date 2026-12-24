import { PageHeader } from "@/components/ui/PageHeader";
import { BrandingCard } from "./BrandingCard";
import { ThemeCard } from "./ThemeCard";
import type { Member } from "./types";
import { WhatsAppSettings } from "./WhatsAppSettings";

/** Everyone's own theme, and for the owner the household's branding, email and WhatsApp. */
export function SettingsPage({ user }: { user: Member }) {
  return (
    <>
      <PageHeader title="Settings" note={user.isOwner ? "How the app looks, the email account that sends invitations, and the WhatsApp number that receives bills." : "How the app looks for you."} />
      <div className="grid grid-cols-1 items-start gap-5 xl:grid-cols-2">
        <ThemeCard user={user} />
        {user.isOwner && <BrandingCard />}
      </div>
      {user.isOwner && <WhatsAppSettings />}
    </>
  );
}
