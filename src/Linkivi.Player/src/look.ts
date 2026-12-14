// How a content is shown (applications.md, rules 4 to 8): pure logic, tested with node --test.

/** What the player needs of a content's look; every field may be missing from an older server. */
export interface Look {
  fit?: string | null;
  background?: string | null;
  focusX?: number | null;
  focusY?: number | null;
  motion?: string | null;
  from?: string | null;
  to?: string | null;
}

/** The device's day, « 2026-12-01 », in its own time zone. */
export function localDay(date: Date): string {
  const pad = (n: number) => String(n).padStart(2, "0");
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

/** Shown on `day` when it falls between `from` and `to`, both included; no bound means no limit. */
export function inPeriod(look: Look, day: string): boolean {
  return (!look.from || look.from <= day) && (!look.to || day <= look.to);
}

/**
 * How long a content that failed to load is skipped before it is tried again (players.md, rule 12): a server restarting or a network cut
 * must not leave it out of the loop for good.
 */
export const retryFailedMs = 60_000;

/** The contents that failed less than {@link retryFailedMs} ago. */
export function failedLately(failed: ReadonlyMap<number, number>, now: number): Set<number> {
  return new Set([...failed].filter(([, at]) => now - at < retryFailedMs).map(([index]) => index));
}

/** The indexes not to show today: failed to load, or out of their period. */
export function skipped(looks: readonly Look[], failed: ReadonlySet<number>, day: string): Set<number> {
  const skip = new Set(failed);
  looks.forEach((look, index) => {
    if (!inPeriod(look, day)) skip.add(index);
  });
  return skip;
}

/** Whole over a background (blurred copy, black or a colour), or filling the screen around the point kept. */
export function framing(look: Look): { fit: "contain" | "cover"; position: string; blur: boolean; color: string | null } {
  const fill = look.fit === "fill";
  const background = look.background ?? "blur";
  return {
    fit: fill ? "cover" : "contain",
    position: fill ? `${clampPercent(look.focusX)}% ${clampPercent(look.focusY)}%` : "50% 50%",
    blur: !fill && background === "blur",
    color: !fill && /^#[0-9a-fA-F]{6}$/.test(background) ? background : null,
  };
}

/** « zoom-in », « zoom-out » or null. */
export function motionOf(look: Look): string | null {
  return look.motion === "zoom-in" || look.motion === "zoom-out" ? look.motion : null;
}

function clampPercent(value: number | null | undefined): number {
  return typeof value === "number" && Number.isFinite(value) ? Math.min(100, Math.max(0, value)) : 50;
}
