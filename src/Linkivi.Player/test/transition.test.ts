import assert from "node:assert/strict";
import { test } from "node:test";
import { transitionOf } from "../src/transition.ts";

const of = (transition: string | null, transitionSpeed: string | null = null, durationSeconds = 10) => {
  const { mode, milliseconds } = transitionOf({ transition, transitionSpeed, durationSeconds });
  return [mode, milliseconds];
};

test("« Normal » keeps the time each transition always had, « Lent » doubles it and « Rapide » halves it", () => {
  assert.deepEqual([of("fade", "slow"), of("fade", "normal"), of("fade", "fast")], [["fade", 1600], ["fade", 800], ["fade", 400]]);
  assert.deepEqual([of("slide", "slow"), of("slide", "normal"), of("slide", "fast")], [["slide", 1200], ["slide", 600], ["slide", 300]]);
  assert.deepEqual([of("fade-black", "slow"), of("fade-black"), of("fade-black", "fast")], [["fade-black", 2000], ["fade-black", 1000], ["fade-black", 500]]);
  assert.deepEqual(of("none", "slow"), ["none", 0]);
});

test("a server that says nothing, or a word not known yet, gives a fade at the normal speed", () => {
  assert.deepEqual([of(null, null), of("wipe", "later")], [["fade", 800], ["fade", 800]]);
});

test("a transition never takes more than half of the time its content stays", () => {
  assert.deepEqual([of("fade", "slow", 1), of("slide", "slow", 2), of("fade-black", "slow", 4)], [["fade", 500], ["slide", 1000], ["fade-black", 2000]]);
});
