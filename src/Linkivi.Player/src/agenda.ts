// Pure logic of the schedules (ecrans.md, rules 31 to 36; ADR 0020), tested with node --test: which slot applies now,
// at the time of the company's time zone.

/** A slot as the state gives it: days bit 0 Monday to bit 6 Sunday, minutes after midnight, period on the day it starts. */
export interface Slot {
  days: number;
  start: number;
  end: number;
  from?: string | null;
  to?: string | null;
  /** A standby: the screen shows nothing (ecrans.md, rule 44; ADR 0021). */
  sleep?: boolean;
}

/** A day of the company: « 2026-12-03 », Monday 0 to Sunday 6, and the minute of that day. */
export interface LocalTime {
  day: string;
  weekday: number;
  minute: number;
}

const weekdays = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];

/** The time of `date` in `timeZone`; the device's own time when the zone is unknown. */
export function localTime(date: Date, timeZone: string | null | undefined): LocalTime {
  try {
    const parts = new Intl.DateTimeFormat("en-US", {
      timeZone: timeZone ?? undefined,
      year: "numeric",
      month: "2-digit",
      day: "2-digit",
      hour: "2-digit",
      minute: "2-digit",
      weekday: "short",
      hourCycle: "h23",
    }).formatToParts(date);
    const part = (type: string) => parts.find((p) => p.type === type)?.value ?? "";
    return {
      day: `${part("year")}-${part("month")}-${part("day")}`,
      weekday: weekdays.indexOf(part("weekday")),
      minute: (Number(part("hour")) % 24) * 60 + Number(part("minute")),
    };
  } catch {
    const pad = (n: number) => String(n).padStart(2, "0");
    return {
      day: `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`,
      weekday: (date.getDay() + 6) % 7,
      minute: date.getHours() * 60 + date.getMinutes(),
    };
  }
}

function previous(day: string, weekday: number): { day: string; weekday: number } {
  const [y, m, d] = day.split("-").map(Number);
  return { day: new Date(Date.UTC(y, m - 1, d - 1)).toISOString().slice(0, 10), weekday: (weekday + 6) % 7 };
}

function startsOn(slot: Slot, day: string, weekday: number): boolean {
  return (slot.days & (1 << weekday)) !== 0 && (!slot.from || slot.from <= day) && (!slot.to || day <= slot.to);
}

/** Whether the slot applies at this local time; an end before the start goes past midnight. */
export function applies(slot: Slot, now: LocalTime): boolean {
  if (slot.end > slot.start) {
    return startsOn(slot, now.day, now.weekday) && now.minute >= slot.start && now.minute < slot.end;
  }
  const before = previous(now.day, now.weekday);
  return (startsOn(slot, now.day, now.weekday) && now.minute >= slot.start) || (startsOn(slot, before.day, before.weekday) && now.minute < slot.end);
}

/** The first slot that applies, or -1 for the screen's own playlist (rule 34); `awake` skips the standbys (rule 46). */
export function activeSlot(slots: readonly Slot[] | null | undefined, now: LocalTime, awake = false): number {
  return (slots ?? []).findIndex((slot) => !(awake && slot.sleep) && applies(slot, now));
}

/** Whether someone put the screen to sleep by hand, until they wake it or until a moment still to come (ecrans.md, rule 53). */
export function sleepsByHand(sleep: { until?: string | null } | null | undefined, now: Date): boolean {
  return !!sleep && (!sleep.until || Date.parse(sleep.until) > now.getTime());
}

/** Whether someone switched the screen back on until a moment still to come (ecrans.md, rule 46). */
export function isAwake(awakeUntil: string | null | undefined, now: Date): boolean {
  return !!awakeUntil && Date.parse(awakeUntil) > now.getTime();
}
