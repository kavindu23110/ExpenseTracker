const SIZES = { small: "size-7 text-xs", normal: "size-9 text-sm", large: "size-16 text-2xl" };

/** A member's photo, or their initial without one. */
export function Avatar({ name, photo, size = "normal" }: { name: string; photo?: string | null; size?: keyof typeof SIZES }) {
  return (
    <span aria-hidden className={`flex flex-none items-center justify-center overflow-hidden rounded-full bg-accent-soft font-bold text-accent-ink ${SIZES[size]}`}>
      {/* eslint-disable-next-line @next/next/no-img-element */}
      {photo ? <img src={photo} alt="" className="size-full object-cover" /> : name.slice(0, 1).toUpperCase()}
    </span>
  );
}
