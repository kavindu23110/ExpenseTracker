import { useSyncExternalStore } from "react";

const onHashChange = (changed: () => void) => {
  window.addEventListener("hashchange", changed);
  return () => window.removeEventListener("hashchange", changed);
};

/** Opens a page by its name in the address. */
export const goTo = (id: string) => {
  window.location.hash = id;
  window.scrollTo(0, 0);
};

/** The page named in the address, so refresh, back and bookmarks keep their place. */
export const useHash = () => useSyncExternalStore(onHashChange, () => window.location.hash.slice(1), () => "");
