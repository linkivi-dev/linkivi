// The values of the tables a screen shows (applications.md, rule 128; ADR 0044): asked every 2 minutes at most (the server reads the
// sheet every 10 minutes), kept on the device so that they still show without network. Pure logic, tested with node --test.
import type { components } from "../contract.ts";

export type SheetTable = components["schemas"]["PlayerTable"];
export type SheetCell = components["schemas"]["PlayerCell"];

export const tableRefreshMs = 2 * 60_000;

interface Kept {
  at: number;
  table: SheetTable;
}

const prefix = "linkivi.table.";

function read(url: string): Kept | null {
  try {
    const text = localStorage.getItem(prefix + url);
    return text ? (JSON.parse(text) as Kept) : null;
  } catch {
    return null;
  }
}

function keep(url: string, table: SheetTable, at: number): void {
  try {
    localStorage.setItem(prefix + url, JSON.stringify({ at, table }));
  } catch {
    // Storage full: asked again next time.
  }
}

/** The latest values: those kept while they are fresh, otherwise asked again; the kept ones when the server does not give any. */
export async function tableOf(token: string, url: string, now = Date.now()): Promise<SheetTable | null> {
  const kept = read(url);
  if (kept && now - kept.at < tableRefreshMs) return kept.table;
  try {
    const response = await fetch(url, { headers: { Authorization: `Bearer ${token}` }, cache: "no-store" });
    if (response.ok) {
      const table = (await response.json()) as SheetTable;
      keep(url, table, now);
      return table;
    }
  } catch {
    // No network: the kept values.
  }
  return kept?.table ?? null;
}

/** Forgets the tables the state no longer shows. */
export function forgetOtherTables(shown: readonly string[]): void {
  try {
    const keys: string[] = [];
    for (let k = 0; k < localStorage.length; k++) {
      const key = localStorage.key(k);
      if (key?.startsWith(prefix) && !shown.includes(key.slice(prefix.length))) keys.push(key);
    }
    keys.forEach((key) => localStorage.removeItem(key));
  } catch {
    // Nothing kept.
  }
}

/** How many pages the rows make, the titles not counted; none without a row to show. */
export function pagesOf(rows: number, header: boolean, rowsPerPage: number): number {
  return Math.ceil(Math.max(0, rows - (header ? 1 : 0)) / Math.max(1, rowsPerPage));
}

/** A background worth keeping in the looks of Linkivi: a real colour, neither white nor grey. */
export function isColoured(back: string | null | undefined): boolean {
  if (!back) return false;
  const [red, green, blue] = [1, 3, 5].map((at) => parseInt(back.slice(at, at + 2), 16));
  return Math.max(red, green, blue) - Math.min(red, green, blue) > 12;
}

/** The background of the row itself: the one most cells share, white or the first one when none does. */
function rowBack(row: readonly SheetCell[]): string | null | undefined {
  const count = (back: string | null | undefined) => row.filter((cell) => cell.back === back).length;
  const most = Math.max(0, ...row.map((cell) => count(cell.back)));
  const shared = row.filter((cell) => count(cell.back) === most);
  return (shared.find((cell) => !isColoured(cell.back)) ?? shared[0])?.back;
}

/**
 * The cells of a row that carry a state, drawn as a coloured pill: those with a colour of their own. The colour of the row itself is only
 * decoration (one line in two, for instance).
 */
export function pillsOf(row: readonly SheetCell[]): boolean[] {
  const base = rowBack(row);
  return row.map((cell) => cell.text !== "" && cell.back !== base && isColoured(cell.back));
}

/** « SheetUpdated » (« Mis à jour à {0} ») and « SheetUpdatedOn » (« Mis à jour le {0} à {1} »). */
export type SheetTexts = Record<string, string>;

/** « Mis à jour à 09:42 », with the day when it is not today, at the company's time `zone`. */
export function updatedText(readAt: string, now: Date, texts: SheetTexts, lang: string, zone: string | undefined): string {
  const at = new Date(readAt);
  const format = (date: Date, options: Intl.DateTimeFormatOptions) => new Intl.DateTimeFormat(lang || "fr", { ...options, timeZone: zone || undefined }).format(date);
  const time = format(at, { hour: "2-digit", minute: "2-digit", hourCycle: "h23" });
  const day = (date: Date) => format(date, { year: "numeric", month: "numeric", day: "numeric" });
  return day(at) === day(now)
    ? (texts.SheetUpdated ?? "{0}").replace("{0}", time)
    : (texts.SheetUpdatedOn ?? "{0} {1}").replace("{0}", format(at, { day: "numeric", month: "short" })).replace("{1}", time);
}
