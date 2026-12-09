import { test } from "node:test";
import assert from "node:assert/strict";
import { hideIdleCursor, idleClass, idleDelayMs } from "../src/cursor.ts";

function fakePage() {
  const classes = new Set<string>();
  let move: () => void = () => undefined;
  const timers = new Map<number, { run: () => void; ms: number }>();
  let next = 1;
  hideIdleCursor(
    { classList: { add: (c) => classes.add(c), remove: (c) => classes.delete(c) } },
    (listener) => (move = listener),
    (run, ms) => {
      timers.set(next, { run, ms });
      return next++;
    },
    (id) => timers.delete(id),
  );
  return { classes, move: () => move(), timers };
}

test("the pointer is hidden from the start, without any move", () => {
  assert.ok(fakePage().classes.has(idleClass));
});

test("a move shows the pointer, hidden again after the pointer stays still", () => {
  const page = fakePage();
  page.move();
  assert.ok(!page.classes.has(idleClass));
  page.move();
  assert.equal(page.timers.size, 1);
  const [timer] = page.timers.values();
  assert.equal(timer.ms, idleDelayMs);
  timer.run();
  assert.ok(page.classes.has(idleClass));
});
