// The countdown (applications.md, rules 81 and 82; compositions.md, rule 11 quinquies): the days, hours and minutes before a moment written
// at the company's time, counted by the screen alone, without network. The widget, the composition element and the back-office preview
// read it the same way.

export interface CountdownSettings {
  /** « 2027-03-01T09:00 », at the company's time. */
  at?: string | null;
  /** « dhm » (by default), « days » (« J-12 ») or « dhms ». */
  display?: string | null;
  /** After the date: « hide » (by default) or « text ». */
  after?: string | null;
  done?: string | null;
}

/** What the countdown shows: the parts of the time left, the days left, the text after the date; null when it is hidden. */
export type CountdownView =
  | { kind: "count"; parts: [string, string][] }
  | { kind: "days"; text: string }
  | { kind: "after"; text: string }
  | null;

/** The words of the units from the texts, « j|h|min|s|J-{0} ». */
export interface Units {
  d: string;
  h: string;
  min: string;
  s: string;
  days: string;
}

export function unitsOf(words: string | undefined): Units {
  const [d = "d", h = "h", min = "min", s = "s", days = "D-{0}"] = (words ?? "").split("|");
  return { d, h, min, s, days };
}

const pattern = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2})$/;

/** How far `zone` is ahead of UTC at the instant `ms`, in milliseconds. */
function offset(ms: number, zone: string): number {
  const parts = new Intl.DateTimeFormat("en-GB", { timeZone: zone, hourCycle: "h23", year: "numeric", month: "2-digit", day: "2-digit", hour: "2-digit", minute: "2-digit", second: "2-digit" })
    .formatToParts(new Date(ms));
  const get = (type: string) => Number(parts.find((p) => p.type === type)?.value ?? 0);
  return Date.UTC(get("year"), get("month") - 1, get("day"), get("hour") % 24, get("minute"), get("second")) - Math.floor(ms / 1000) * 1000;
}

/** The instant of a moment written at the time of `zone` (the device's own time without one); null when it is not a moment. */
export function instantOf(local: string | null | undefined, zone?: string): number | null {
  const match = pattern.exec(local ?? "");
  if (!match) return null;
  const [year, month, day, hour, minute] = match.slice(1).map(Number);
  if (!zone) return new Date(year, month - 1, day, hour, minute).getTime();
  const guess = Date.UTC(year, month - 1, day, hour, minute);
  try {
    const first = guess - offset(guess, zone);
    return guess - offset(first, zone);
  } catch {
    return new Date(year, month - 1, day, hour, minute).getTime();
  }
}

/** The day of `ms` at the time of `zone`, counted in days since 1970. */
function dayOf(ms: number, zone?: string): number {
  const parts = new Intl.DateTimeFormat("en-US", { timeZone: zone || undefined, year: "numeric", month: "numeric", day: "numeric" }).formatToParts(new Date(ms));
  const part = (type: string) => Number(parts.find((p) => p.type === type)?.value);
  const [year, month, day] = [part("year"), part("month"), part("day")];
  return Date.UTC(year, month - 1, day) / 86_400_000;
}

const pad = (n: number) => String(n).padStart(2, "0");

/** What the countdown shows at `now`. */
export function countdownView(settings: CountdownSettings, now: Date, zone: string | undefined, units: Units): CountdownView {
  const target = instantOf(settings.at, zone);
  if (target === null) return null;
  const left = target - now.getTime();
  if (left <= 0) {
    const done = (settings.done ?? "").trim();
    return settings.after === "text" && done && dayOf(now.getTime(), zone) === dayOf(target, zone) ? { kind: "after", text: done } : null;
  }
  if (settings.display === "days") {
    return { kind: "days", text: units.days.replace("{0}", String(dayOf(target, zone) - dayOf(now.getTime(), zone))) };
  }
  const seconds = settings.display === "dhms" ? Math.ceil(left / 1000) : Math.ceil(left / 60_000) * 60;
  const days = Math.floor(seconds / 86_400);
  const parts: [string, string][] = [];
  if (days > 0) parts.push([String(days), units.d]);
  parts.push([pad(Math.floor((seconds % 86_400) / 3600)), units.h], [pad(Math.floor((seconds % 3600) / 60)), units.min]);
  if (settings.display === "dhms") parts.push([pad(seconds % 60), units.s]);
  return { kind: "count", parts };
}

/** How often the countdown changes: each second with the seconds, otherwise each 10 seconds (it shows minutes). */
export function countdownPace(display: string | null | undefined): number {
  return display === "dhms" ? 1000 : 10_000;
}
