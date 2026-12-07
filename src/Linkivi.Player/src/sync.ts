// The loop of a synchronized zone (players.md, rules 28 to 30; ADR 0026): every screen counts its loop from the same moment,
// 1 January 1970 on the server's clock, lap after lap, so that screens with the same playlist show the same entry at the same
// time. Pure logic, tested with node --test.
import { lapOrder, type Shuffled } from "./lap.ts";

export interface Timed extends Shuffled {
  durationSeconds: number;
}

/** The entry to show at a moment: its index, how long it has been shown already, and when it ends (ms since 1970). */
export interface Moment {
  index: number;
  elapsedMs: number;
  endsAt: number;
}

/** The same numbers on every screen for the same seed: the order of a mixed slideshow is the same everywhere (rule 30). */
export function seeded(seed: number): () => number {
  let state = seed >>> 0;
  return () => {
    state = (state + 0x6d2b79f5) >>> 0;
    let value = state;
    value = Math.imul(value ^ (value >>> 15), value | 1);
    value ^= value + Math.imul(value ^ (value >>> 7), value | 61);
    return ((value ^ (value >>> 14)) >>> 0) / 4294967296;
  };
}

const length = (item: Timed) => Math.max(1000, Math.round(item.durationSeconds * 1000));

/** Where the loop stands at `now`, the entries in `skip` left out; null when every entry is left out. */
export function momentAt(items: readonly Timed[], skip: ReadonlySet<number>, now: number): Moment | null {
  const lap = items.reduce((sum, item, index) => (skip.has(index) ? sum : sum + length(item)), 0);
  if (lap === 0) return null;
  const number = Math.floor(now / lap);
  let start = number * lap;
  for (const index of lapOrder(items, seeded(number), null)) {
    if (skip.has(index)) continue;
    const end = start + length(items[index]);
    if (now < end) return { index, elapsedMs: now - start, endsAt: end };
    start = end;
  }
  return null;
}

/** The server's time minus the device's, from a state asked at `sent` and received at `received` (device's clock). */
export function clockOffset(serverTime: number, sent: number, received: number): number {
  return serverTime + (received - sent) / 2 - received;
}

/** Where a clip from `start` to `end` (null: the video's end) stands after `elapsed` seconds, played again and again. */
export function clipAt(start: number, end: number | null, elapsed: number): number {
  if (elapsed <= 0) return start;
  return start + (end !== null && end > start ? elapsed % (end - start) : elapsed);
}
