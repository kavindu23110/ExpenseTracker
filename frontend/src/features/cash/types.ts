/** A count of a box's cash. */
export interface CashCount { date: string; by: string; expected: number; counted: number; difference: number; reason: string | null }

/** One line of a box's report. */
export interface CashLine { date: string; text: string; note: string | null; by: string | null; voucher: number | null; amount: number; balance: number; billId: number | null; movementId: number | null; canReverse: boolean }

/** A cash box as its holder and approvers see it. */
export interface CashBox {
  id: number; name: string; holder: string; fixedAmount: number; approvalLimit: number | null; lowAt: number | null; isClosed: boolean;
  balance: number; isLow: boolean;
  /** Spending from it that still needs approval. */
  waiting: number;
  hasOpening: boolean;
  /** True for the owner and the holder. */
  canManage: boolean;
  handoverTo: string | null; handoverCount: CashCount | null; lastCount: CashCount | null;
  /** The spending since the last top-up. */
  sinceTopUp: CashLine[];
}

/** Cash given to a member to spend, with what was spent of it. */
export interface CashAdvance { id: number; boxId: number; box: string; member: string; purpose: string; date: string; amount: number; spent: number; waiting: number; settledOn: string | null; canManage: boolean }

/** A holder's request for more cash. */
export interface TopUpRequest { id: number; boxId: number; box: string; amount: number; note: string | null; by: string; askedOn: string; balance: number; canDecide: boolean; isMine: boolean }

/** The petty cash page, with only what the member may see. */
export interface CashPage { boxes: CashBox[]; advances: CashAdvance[]; requests: TopUpRequest[]; owed: { member: string; amount: number }[]; paysFromBank: boolean }

export interface CashOption { id: number; name: string }
export interface CashOptions { boxes: CashOption[]; advances: CashOption[] }

/** A box's records for a period; otherVouchers are the numbers left out of the totals, and why. */
export interface CashReport { box: string; from: string | null; to: string | null; opening: number; moneyIn: number; moneyOut: number; closing: number; lines: CashLine[]; otherVouchers: { voucher: number; state: string }[] }

export interface SaveCashBox { name: string; holder: string; fixedAmount: number; approvalLimit: number | null; lowAt: number | null }
