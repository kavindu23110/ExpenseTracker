import { ReceiptText } from "lucide-react";
import { APP_NAME, useBranding } from "./useBranding";

/** The organization's logo, or the app's own picture when there is none. */
export function BrandMark({ size, fallback = true }: { size: number; fallback?: boolean }) {
  const { data } = useBranding();
  // eslint-disable-next-line @next/next/no-img-element
  if (data?.logo) return <img src={data.logo} alt="" style={{ maxHeight: size, maxWidth: size * 2.5 }} className="flex-none object-contain" />;
  return fallback ? <ReceiptText size={size} aria-hidden className="text-sun" /> : null;
}

/** The organization's name. */
export function BrandName() {
  return useBranding().data?.name ?? APP_NAME;
}
