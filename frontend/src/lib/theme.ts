/** The two colours a theme is built from; null follows the default. */
export interface Theme { main: string | null; highlight: string | null }

export const DEFAULT_THEME = { main: "#43184c", highlight: "#ffb93b" };

export const PRESETS = [
  { name: "Plum", ...DEFAULT_THEME },
  { name: "Forest", main: "#14452f", highlight: "#f2c14e" },
  { name: "Ocean", main: "#123f5c", highlight: "#ffb07a" },
  { name: "Brick", main: "#6b2318", highlight: "#f5cf7a" },
  { name: "Slate", main: "#2b3440", highlight: "#8fd8b8" },
  { name: "Rose", main: "#7a1f4b", highlight: "#ffc2a8" },
];

/** Where the colours are kept between visits, so the page opens in them. */
export const STORED = "theme";

const INK = "#21162a";
const parts = (hex: string) => [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16));

/** Mixes a share of the second colour into the first. */
function mix(a: string, b: string, share: number) {
  const other = parts(b);
  return `#${parts(a).map((v, i) => Math.round(v + (other[i] - v) * share).toString(16).padStart(2, "0")).join("")}`;
}

function light(hex: string) {
  const [r, g, b] = parts(hex).map((v) => (v / 255 <= 0.03928 ? v / 255 / 12.92 : ((v / 255 + 0.055) / 1.055) ** 2.4));
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

/** How clearly one colour reads on another, from 1 to 21. */
export function contrast(a: string, b: string) {
  const [high, low] = [light(a), light(b)].sort((x, y) => y - x);
  return (high + 0.05) / (low + 0.05);
}

/** Moves a colour towards another just far enough to read clearly against a third. */
function readable(colour: string, towards: string, against: string, wanted: number) {
  let result = colour;
  for (let share = 0.05; contrast(result, against) < wanted && share <= 1; share += 0.05) result = mix(colour, towards, share);
  return result;
}

/** Every colour of a theme. White text stays readable on the main colour, and dark text on the highlight. */
export function coloursOf({ main, highlight }: { main: string; highlight: string }): Record<string, string> {
  const colours: Record<string, string> = {};
  if (main !== DEFAULT_THEME.main) {
    const brand = readable(main, "#000000", "#ffffff", 8);
    Object.assign(colours, {
      "--color-brand": brand,
      "--color-accent": mix(brand, "#ffffff", 0.1),
      "--color-accent-ink": brand,
      "--color-accent-soft": mix(brand, "#ffffff", 0.9),
      "--color-accent-faint": mix(brand, "#ffffff", 0.66),
      "--color-focus": mix(brand, "#ffffff", 0.5),
      "--color-focus-soft": mix(brand, "#ffffff", 0.8),
      "--color-ground": mix(brand, "#ffffff", 0.96),
      "--color-soft": mix(brand, "#ffffff", 0.95),
      "--color-line": mix(brand, "#ffffff", 0.87),
      "--color-line-soft": mix(brand, "#ffffff", 0.92),
      "--color-field": mix(brand, "#ffffff", 0.72),
    });
  }
  if (highlight !== DEFAULT_THEME.highlight) {
    const sun = readable(highlight, "#ffffff", INK, 7);
    Object.assign(colours, { "--color-sun": sun, "--color-sun-hover": mix(sun, "#ffffff", 0.2) });
  }
  return colours;
}

/** Fills in what a member has not chosen from the organization's colours, then the app's own. */
export const resolveTheme = (own: Theme | undefined, household: Theme | undefined) => ({
  main: own?.main ?? household?.main ?? DEFAULT_THEME.main,
  highlight: own?.highlight ?? household?.highlight ?? DEFAULT_THEME.highlight,
});

/** Shows a theme; keep remembers it for the next visit. */
export function applyTheme(theme: { main: string; highlight: string }, keep: boolean) {
  const colours = coloursOf(theme);
  const style = document.documentElement.style;
  for (const name of [...style].filter((n) => n.startsWith("--color-"))) style.removeProperty(name);
  for (const [name, value] of Object.entries(colours)) style.setProperty(name, value);
  document.querySelector('meta[name="theme-color"]')?.setAttribute("content", colours["--color-brand"] ?? DEFAULT_THEME.main);
  if (!keep) return;
  try { localStorage.setItem(STORED, JSON.stringify(colours)); } catch { /* Private windows may refuse; the theme still shows. */ }
}
