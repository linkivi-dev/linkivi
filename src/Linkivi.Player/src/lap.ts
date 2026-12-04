// The order of a lap of the loop (applications.md, rule 33): the entries in sequence, except those of a slideshow in random order,
// which are mixed among themselves at each lap. Pure logic, tested with node --test.
import { nextIndex } from "./schedule.ts";

/** What the lap needs of an entry: the name of the slideshow it belongs to when its order is random. */
export interface Shuffled {
  shuffle?: string | null;
}

/**
 * The indexes of one lap: consecutive entries with the same `shuffle` name are mixed, the others stay where they are.
 * A mixed run never starts with `previous`, the index shown last at the end of the lap before (rule 33).
 */
export function lapOrder(items: readonly Shuffled[], random: () => number, previous: number | null): number[] {
  const order: number[] = [];
  let index = 0;
  while (index < items.length) {
    const name = items[index].shuffle;
    let end = index + 1;
    while (name && end < items.length && items[end].shuffle === name) end++;
    const run = Array.from({ length: end - index }, (_, offset) => index + offset);
    if (name) {
      for (let at = run.length - 1; at > 0; at--) {
        const other = Math.floor(random() * (at + 1));
        [run[at], run[other]] = [run[other], run[at]];
      }
      if (run.length > 1 && run[0] === previous) [run[0], run[1]] = [run[1], run[0]];
    }
    order.push(...run);
    index = end;
  }
  return order;
}

/** The loop, lap after lap: `next` gives the index of the entry to show, skipping those not to show now (players.md, rule 12). */
export class Lap {
  private readonly items: readonly Shuffled[];
  private readonly random: () => number;
  private order: number[];
  private position = -1;

  constructor(items: readonly Shuffled[], random: () => number = Math.random) {
    this.items = items;
    this.random = random;
    this.order = lapOrder(items, random, null);
  }

  /** The next entry not in `skip`, mixing the slideshows again when the lap ends; null when every entry is skipped. */
  next(skip: ReadonlySet<number>): number | null {
    const count = this.order.length;
    const blocked = (order: readonly number[]) => new Set(order.flatMap((index, at) => (skip.has(index) ? [at] : [])));
    let found = nextIndex(this.position, count, blocked(this.order));
    if (found !== null && found <= this.position) {
      this.order = lapOrder(this.items, this.random, this.order[this.position]);
      found = nextIndex(-1, count, blocked(this.order));
    }
    if (found === null) return null;
    this.position = found;
    return this.order[found];
  }
}
