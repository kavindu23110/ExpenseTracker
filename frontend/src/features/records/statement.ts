import type { NewBankLine } from "./types";

/** Which columns of a statement hold what; a column is its place in the row, -1 for none. */
export interface StatementFormat { date: number; description: number; amount: number; out: number; in: number; order: "dmy" | "mdy"; outIsPositive: boolean }

export interface Statement { header: string[]; rows: string[][] }

const MONTHS = ["jan", "feb", "mar", "apr", "may", "jun", "jul", "aug", "sep", "oct", "nov", "dec"];

/** Splits a CSV file into cells, whichever separator it uses. */
export function parseCsv(text: string): string[][] {
  const clean = text.replace(/^﻿/, "");
  const count = (mark: string) => clean.slice(0, 5000).split(mark).length;
  const separator = [",", ";", "\t"].sort((a, b) => count(b) - count(a))[0];
  const rows: string[][] = [[]];
  let cell = "";
  let quoted = false;
  for (let i = 0; i < clean.length; i++) {
    const c = clean[i];
    if (quoted) {
      if (c !== '"') cell += c;
      else if (clean[i + 1] === '"') { cell += c; i++; }
      else quoted = false;
    } else if (c === '"') quoted = true;
    else if (c === separator || c === "\n" || c === "\r") {
      rows.at(-1)!.push(cell.trim());
      cell = "";
      if (c !== separator) rows.push([]);
    } else cell += c;
  }
  rows.at(-1)!.push(cell.trim());
  return rows.filter((r) => r.some(Boolean));
}

/** Reads a date as yyyy-MM-dd; null when it is not one. */
export function readDate(text: string, order: "dmy" | "mdy"): string | null {
  const parts = text.trim().split(/[T\s]*[\s/.,-]+/).filter(Boolean).slice(0, 3);
  if (parts.length < 3) return null;
  const named = parts.findIndex((p) => MONTHS.includes(p.slice(0, 3).toLowerCase()));
  let [y, m, d]: number[] = [0, 0, 0];
  if (named >= 0) {
    m = MONTHS.indexOf(parts[named].slice(0, 3).toLowerCase()) + 1;
    const rest = parts.filter((_, i) => i !== named).map(Number);
    [d, y] = String(rest[0]).length === 4 ? [rest[1], rest[0]] : rest;
  } else if (parts[0].length === 4) [y, m, d] = parts.map((p) => parseInt(p, 10));
  else [d, m, y] = (order === "dmy" ? parts : [parts[1], parts[0], parts[2]]).map((p) => parseInt(p, 10));
  if (y < 100) y += 2000;
  const day = new Date(Date.UTC(y, m - 1, d));
  if (!(y > 1990 && y < 2100) || day.getUTCMonth() !== m - 1 || day.getUTCDate() !== d) return null;
  return day.toISOString().slice(0, 10);
}

/** Reads an amount such as "1,250.00", "(40.00)", "Rs 5" or "10.00 DR"; null when it is not one. */
export function readAmount(text: string | undefined): number | null {
  const clean = (text ?? "").replace(/[\s,']|rs\.?|lkr/gi, "").replace("−", "-");
  const match = /^(\()?([+-]?)(\d*\.?\d+|\d+\.)\)?(-|dr|cr)?$/i.exec(clean);
  if (!match) return null;
  const negative = !!match[1] || match[2] === "-" || match[4] === "-" || match[4]?.toLowerCase() === "dr";
  return negative ? -Number(match[3]) : Number(match[3]);
}

const isDate = (cell: string) => readDate(cell, "dmy") !== null || readDate(cell, "mdy") !== null;

/** Finds the heading and the rows under it; banks often print account details above. */
export function readStatement(text: string): Statement | null {
  const all = parseCsv(text);
  const first = all.findIndex((r) => r.length > 1 && r.some(isDate) && r.some((c) => !isDate(c) && readAmount(c) !== null));
  if (first < 0) return null;
  const width = Math.max(...all.slice(first).map((r) => r.length));
  const above = first > 0 && all[first - 1].length > 1 ? all[first - 1] : [];
  return { header: Array.from({ length: width }, (_, i) => above[i] || `Column ${i + 1}`), rows: all.slice(first) };
}

/** Guesses the columns from their names and contents. */
export function guessFormat({ header, rows }: Statement): StatementFormat {
  const named = (words: RegExp) => header.findIndex((h) => words.test(h));
  const date = header.findIndex((_, i) => isDate(rows[0][i] ?? ""));
  const out = named(/debit|withdraw|paid out|money out|\bdr\b/i);
  const into = named(/credit|deposit|paid in|money in|\bcr\b/i);
  const both = out >= 0 && into >= 0 && out !== into;
  const amount = both ? -1 : Math.max(named(/amount|value(?! date)/i), -1);
  const text = named(/descri|detail|particular|narrat|payee|reference/i);
  const longest = header.map((_, i) => i).filter((i) => i !== date).sort((a, b) => (rows[0][b] ?? "").length - (rows[0][a] ?? "").length)[0] ?? 0;
  const monthFirst = rows.some((r) => readDate(r[date] ?? "", "dmy") === null && readDate(r[date] ?? "", "mdy") !== null);
  return { date, description: text >= 0 ? text : longest, amount, out: both ? out : -1, in: both ? into : -1, order: monthFirst ? "mdy" : "dmy", outIsPositive: false };
}

/** Turns the rows into lines; those without a date or an amount, such as totals, are counted as left out. */
export function readLines({ rows }: Statement, f: StatementFormat): { lines: NewBankLine[]; leftOut: number } {
  const lines = rows.flatMap((r) => {
    const date = readDate(r[f.date] ?? "", f.order);
    const amount = f.amount >= 0 ? (readAmount(r[f.amount]) ?? 0) * (f.outIsPositive ? -1 : 1) : Math.abs(readAmount(r[f.in]) ?? 0) - Math.abs(readAmount(r[f.out]) ?? 0);
    return date && amount !== 0 ? [{ date, description: r[f.description] ?? "", amount: Math.round(amount * 100) / 100 }] : [];
  });
  return { lines, leftOut: rows.length - lines.length };
}
