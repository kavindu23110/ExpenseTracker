const VARIANTS = {
  primary: "border-0 bg-accent font-semibold text-white hover:bg-accent-ink",
  secondary: "border border-field bg-white font-semibold text-ink hover:bg-soft",
};

/** A standard action button. */
export function Button({ variant = "primary", className = "", ...props }: { variant?: keyof typeof VARIANTS } & React.ButtonHTMLAttributes<HTMLButtonElement>) {
  return <button type="button" className={`min-h-11 rounded-[10px] px-5 text-[15px] ${VARIANTS[variant]} ${className}`} {...props} />;
}
