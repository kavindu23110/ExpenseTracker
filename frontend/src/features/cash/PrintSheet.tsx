import { useQuery } from "@tanstack/react-query";
import { useEffect, useRef } from "react";
import { createPortal } from "react-dom";
import { useBranding } from "@/features/household/useBranding";
import { organizationApi } from "@/features/organization/organizationApi";

/** Prints its contents under the organization's logo and details, or the name of whoever issued it, then goes away. */
export function PrintSheet({ title, issuer, onDone, children }: { title: string; issuer?: string; onDone: () => void; children: React.ReactNode }) {
  const sheet = useRef<HTMLDivElement>(null);
  const done = useRef(onDone);
  const { data: brand } = useBranding();
  const { data: details, isError } = useQuery({ queryKey: ["organization-settings"], queryFn: organizationApi.settings });
  const ready = !!brand && (!!details || isError);
  useEffect(() => { done.current = onDone; });
  useEffect(() => {
    if (!ready) return;
    let cancelled = false;
    const finish = () => done.current();
    window.addEventListener("afterprint", finish);
    // The logo has to be loaded, or it is missing on paper.
    Promise.allSettled([...sheet.current!.querySelectorAll("img")].map((i) => i.decode())).then(() => { if (!cancelled) window.print(); });
    return () => { cancelled = true; window.removeEventListener("afterprint", finish); };
  }, [ready]);
  if (!ready) return null;
  return createPortal(
    <div ref={sheet} className="print-sheet">
      <div className="flex items-start justify-between gap-6 border-b border-black pb-3">
        <div>
          <p className="text-xl font-bold">{issuer ?? brand.name}</p>
          {!issuer && <>
          {details?.address && <p>{details.address}</p>}
          {details?.phone && <p>Phone: {details.phone}</p>}
          {details?.registrationNumber && <p>Reg. no.: {details.registrationNumber}</p>}
          {details?.taxNumber && <p>Tax no.: {details.taxNumber}</p>}
          </>}
        </div>
        {/* eslint-disable-next-line @next/next/no-img-element */}
        {brand.logo && !issuer && <img src={brand.logo} alt="" style={{ maxHeight: 70, maxWidth: 200 }} />}
      </div>
      <h1 className="py-4 text-lg font-bold">{title}</h1>
      {children}
    </div>,
    document.body,
  );
}
