import { Badge } from "@/components/ui/Badge";
import type { PlanPayment, PlanPaymentStatus } from "./types";

const STATUS: Record<PlanPaymentStatus, { name: string; tone: "good" | "bad" | "scan" | "si" }> = {
  waiting: { name: "Waiting for approval", tone: "si" },
  paid: { name: "Paid", tone: "good" },
  refused: { name: "Refused", tone: "bad" },
  cancelled: { name: "Cancelled", tone: "scan" },
  failed: { name: "Did not go through", tone: "bad" },
  chargedBack: { name: "Taken back by the bank", tone: "bad" },
};

/** Where a payment for a plan stands. */
export function PaymentStatus({ payment }: { payment: PlanPayment }) {
  return <Badge tone={STATUS[payment.status].tone}>{STATUS[payment.status].name}</Badge>;
}

/** What was bought, as in "Business, 1 month". */
export const bought = (p: PlanPayment) => `${p.plan}, 1 ${p.isYearly ? "year" : "month"}`;

export const METHOD = { bankTransfer: "Bank transfer", card: "Card" } as const;
