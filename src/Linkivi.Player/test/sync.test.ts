import { test } from "node:test";
import assert from "node:assert/strict";
import { clipAt, clockOffset, momentAt, seeded } from "../src/sync.ts";

const items = [{ durationSeconds: 10 }, { durationSeconds: 5 }, { durationSeconds: 15 }];

test("two screens at the same moment show the same entry, counted from 1970 (rule 28)", () => {
  const lap = 30_000;
  const now = 1000 * lap + 12_000;
  assert.deepEqual(momentAt(items, new Set(), now), { index: 1, elapsedMs: 2_000, endsAt: 1000 * lap + 15_000 });
  assert.deepEqual(momentAt(items, new Set(), now), momentAt(items, new Set(), now));
});

test("an entry out of its period is left out of the lap on every screen (rule 29)", () => {
  const now = 1000 * 15_000 + 11_000;
  assert.deepEqual(momentAt(items, new Set([0]), now), { index: 2, elapsedMs: 6_000, endsAt: 1000 * 15_000 + 20_000 });
  assert.equal(momentAt(items, new Set([0, 1, 2]), now), null);
});

test("a slideshow in random order is mixed the same way on every screen (rule 30)", () => {
  const show = Array.from({ length: 6 }, () => ({ durationSeconds: 4, shuffle: "a" }));
  const seen = [0, 4_000, 8_000, 12_000, 16_000, 20_000].map((at) => momentAt(show, new Set(), 777 * 24_000 + at)!.index);
  assert.deepEqual([...seen].sort(), [0, 1, 2, 3, 4, 5]);
  assert.deepEqual(seen, [0, 4_000, 8_000, 12_000, 16_000, 20_000].map((at) => momentAt(show, new Set(), 777 * 24_000 + at)!.index));
  assert.equal(seeded(5)(), seeded(5)());
});

test("the clock offset counts half the trip to the server", () => {
  assert.equal(clockOffset(10_500, 1_000, 1_200), 9_400);
});

test("a video joining the loop stands where its clip is now, played again and again", () => {
  assert.equal(clipAt(2, 12, 0), 2);
  assert.equal(clipAt(2, 12, 3.5), 5.5);
  assert.equal(clipAt(2, 12, 23), 5);
  assert.equal(clipAt(0, null, 40), 40);
});
