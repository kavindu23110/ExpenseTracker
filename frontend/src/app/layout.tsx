import type { Metadata, Viewport } from "next";
import { Hanken_Grotesk, Noto_Sans_Sinhala } from "next/font/google";
import { STORED } from "@/lib/theme";
import { InlineScript } from "./InlineScript";
import { Providers } from "./providers";
import "./globals.css";

const hanken = Hanken_Grotesk({ subsets: ["latin"], variable: "--font-hanken" });
const sinhala = Noto_Sans_Sinhala({ subsets: ["sinhala"], variable: "--font-sinhala" });

export const metadata: Metadata = {
  title: "Expense tracker",
  description: "Scan bills in English or Sinhala and track what you spend.",
};

export const viewport: Viewport = { width: "device-width", initialScale: 1, viewportFit: "cover", themeColor: "#43184c" };

// Opens the page in the colours used last time, before anything is drawn.
const SHOW_STORED_THEME = `try{for(const[n,v]of Object.entries(JSON.parse(localStorage.getItem("${STORED}")||"{}")))if(n.startsWith("--color-"))document.documentElement.style.setProperty(n,v)}catch{}`;

/** Root layout with fonts and providers. */
export default function RootLayout({ children }: Readonly<{ children: React.ReactNode }>) {
  return (
    <html lang="en" suppressHydrationWarning className={`${hanken.variable} ${sinhala.variable}`}>
      <body>
        <InlineScript html={SHOW_STORED_THEME} />
        <Providers>{children}</Providers>
      </body>
    </html>
  );
}
