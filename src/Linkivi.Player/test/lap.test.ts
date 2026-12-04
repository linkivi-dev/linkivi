import { test } from "node:test";
import assert from "node:assert/strict";
import { Lap, lapOrder } from "../src/lap.ts";

/** A « random » that always answers 0: each mixed run is turned the same way, so that the tests are steady. */
const first = () => 0;

test("without a slideshow in random order, a lap is the loop in order", () => {
  assert.deepEqual(lapOrder([{}, {}, {}], first, null), [0, 1, 2]);
});

test("the entries of a slideshow in random order are mixed among themselves, the others stay in place", () => {
  const items = [{}, { shuffle: "s1" }, { shuffle: "s1" }, { shuffle: "s1" }, {}];
  const order = lapOrder(items, Math.random, null);
  assert.equal(order[0], 0);
  assert.equal(order[4], 4);
  assert.deepEqual(order.slice(1, 4).sort(), [1, 2, 3]);
});

test("two slideshows next to each other are mixed each on its own", () => {
  const items = [{ shuffle: "a" }, { shuffle: "a" }, { shuffle: "b" }, { shuffle: "b" }];
  for (let lap = 0; lap < 20; lap++) {
    const order = lapOrder(items, Math.random, null);
    assert.deepEqual(order.slice(0, 2).sort(), [0, 1]);
    assert.deepEqual(order.slice(2).sort(), [2, 3]);
  }
});

test("a mixed run does not start with the entry shown last before it", () => {
  const items = [{ shuffle: "s" }, { shuffle: "s" }, { shuffle: "s" }];
  for (let lap = 0; lap < 50; lap++) assert.notEqual(lapOrder(items, Math.random, 2)[0], 2);
  assert.notEqual(lapOrder(items, first, 0)[0], 0);
});

test("a loop goes round and is mixed again at each lap", () => {
  const items = [{ shuffle: "s" }, { shuffle: "s" }, { shuffle: "s" }];
  const lap = new Lap(items);
  const shown = Array.from({ length: 9 }, () => lap.next(new Set()));
  for (const part of [shown.slice(0, 3), shown.slice(3, 6), shown.slice(6)]) assert.deepEqual([...part].sort(), [0, 1, 2]);
  assert.notEqual(shown[2], shown[3]);
  assert.notEqual(shown[5], shown[6]);
});

test("a loop without mixing shows each entry in turn, skips those that must not be shown and ends on none", () => {
  const lap = new Lap([{}, {}, {}]);
  assert.deepEqual([lap.next(new Set()), lap.next(new Set()), lap.next(new Set()), lap.next(new Set())], [0, 1, 2, 0]);
  assert.equal(lap.next(new Set([1])), 2);
  assert.equal(lap.next(new Set([0, 1])), 2);
  assert.equal(lap.next(new Set([0, 1, 2])), null);
  assert.equal(new Lap([]).next(new Set()), null);
});

test("a single entry comes back at each lap", () => {
  const lap = new Lap([{ shuffle: "s" }]);
  assert.deepEqual([lap.next(new Set()), lap.next(new Set()), lap.next(new Set())], [0, 0, 0]);
});
