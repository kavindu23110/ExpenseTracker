import type { Metadata, Viewport } from "next";
import { Hanken_Grotesk, Noto_Sans_Sinhala } from "next/font/google";
import { Providers } from "./providers";
import "./globals.css";

const hanken = Hanken_Grotesk({ subsets: ["latin"], variable: "--font-hanken" });
const sinhala = Noto_Sans_Sinhala({ subsets: ["sinhala"], variable: "--font-sinhala" });

export const metadata: Metadata = {
  title: "Expense tracker",
  description: "Scan bills in English or Sinhala and track what you spend.",
};

export const viewport: Viewport = { width: "device-width", initialScale: 1, viewportFit: "cover", themeColor: "#43184c" };

/** Root layout with fonts and providers. */
export default function RootLayout({ children }: Readonly<{ children: React.ReactNode }>) {
  return (
    <html lang="en" className={`${hanken.variable} ${sinhala.variable}`}>
      <body>
        <Providers>{children}</Providers>
      </body>
    </html>
  );
}
