import { Bus, CreditCard, GraduationCap, HeartPulse, House, ShoppingBag, ShoppingBasket, SprayCan, Tag, Utensils, Zap, type LucideIcon } from "lucide-react";

// The household can add its own categories, so icons go by words in the name.
const ICONS: [RegExp, LucideIcon][] = [
  [/grocer|food|vegetable|fruit|meat|fish/i, ShoppingBasket],
  [/dining|restaurant|snack|cafe|eat/i, Utensils],
  [/transport|fuel|taxi|bus|travel|vehicle/i, Bus],
  [/utilit|electric|water|internet|phone|gas/i, Zap],
  [/shopping|cloth|gift/i, ShoppingBag],
  [/health|pharma|medic|doctor/i, HeartPulse],
  [/credit|card|loan|bank/i, CreditCard],
  [/clean|laundry|toilet/i, SprayCan],
  [/school|education|class|book/i, GraduationCap],
  [/home|house|rent|furniture/i, House],
];

/** The picture for a spending category. */
export function CategoryIcon({ category, size = 20 }: { category: string; size?: number }) {
  const Icon = ICONS.find(([words]) => words.test(category))?.[1] ?? Tag;
  return <Icon size={size} aria-hidden />;
}
