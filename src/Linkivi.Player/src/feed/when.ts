// The dates of articles and the pace of a feed (applications.md, rules 50, 51 and 54): pure logic, tested with node --test.

/** The words of relative dates, in the screen's language: « à l'instant », « il y a {0} min », « il y a {0} h », « hier ». */
export interface FeedTexts {
  FeedNow: string;
  FeedMinutes: string;
  FeedHours: string;
  FeedYesterday: string;
  FeedRead: string;
}

/** « à l'instant », « il y a 5 min », « il y a 2 h », « hier », then the short date (« 3 déc. ») in `lang`. */
export function relativeDate(iso: string | null | undefined, now: Date, texts: FeedTexts, lang: string): string {
  if (!iso) return "";
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return "";
  const minutes = Math.floor((now.getTime() - date.getTime()) / 60_000);
  if (minutes < 1) return texts.FeedNow;
  if (minutes < 60) return texts.FeedMinutes.replace("{0}", String(minutes));
  const startOfToday = new Date(now.getFullYear(), now.getMonth(), now.getDate()).getTime();
  if (date.getTime() >= startOfToday || minutes < 6 * 60) return texts.FeedHours.replace("{0}", String(Math.floor(minutes / 60)));
  if (date.getTime() >= startOfToday - 86_400_000) return texts.FeedYesterday;
  return new Intl.DateTimeFormat(lang || "fr", { day: "numeric", month: "short" }).format(date);
}

/** A feed is asked again when what is kept is 15 minutes old, or was never received (rule 51). */
export const refreshMs = 15 * 60_000;

export function isDue(keptAt: number | null, now: number): boolean {
  return keptAt === null || now - keptAt >= refreshMs;
}

/** The article shown `elapsedMs` after the content started, each for `seconds`, `count` of them; stays on the last. */
export function articleAt(elapsedMs: number, seconds: number, count: number): number {
  if (count <= 0) return 0;
  return Math.min(count - 1, Math.max(0, Math.floor(elapsedMs / (Math.max(1, seconds) * 1000))));
}
