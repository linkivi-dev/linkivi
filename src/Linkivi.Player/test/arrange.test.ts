import assert from "node:assert/strict";
import { test } from "node:test";
import { alignOnPage, alignTogether, angle, distribute, grid, resizeBox, resizeTurned, sameSize, snap, spaceBy, within, type Box } from "../src/composer/arrange.ts";

const b = (id: string, x: number, y: number, w: number, h: number): Box => ({ id, x, y, w, h });

test("a box aligns on the sides and the middles of the page", () => {
  const box = b("a", 100, 100, 200, 100);
  assert.deepEqual(alignOnPage(box, "c", 1920, 1080), { x: 860 });
  assert.deepEqual(alignOnPage(box, "b", 1920, 1080), { y: 980 });
  assert.deepEqual(alignOnPage(box, "l", 1920, 1080), { x: 0 });
});

test("boxes align together on their common left or middle", () => {
  const boxes = [b("a", 100, 0, 100, 50), b("b", 300, 200, 50, 50)];
  assert.deepEqual(Object.fromEntries(alignTogether(boxes, "l")), { a: { x: 100 }, b: { x: 100 } });
  assert.deepEqual(Object.fromEntries(alignTogether(boxes, "m")), { a: { y: 100 }, b: { y: 100 } });
});

test("three boxes or more get equal gaps from the first to the last", () => {
  const moves = distribute([b("a", 0, 0, 100, 10), b("c", 900, 0, 100, 10), b("b", 150, 0, 100, 10)], "h");
  assert.deepEqual(Object.fromEntries(moves), { a: { x: 0 }, b: { x: 450 }, c: { x: 900 } });
  assert.equal(distribute([b("a", 0, 0, 1, 1), b("b", 5, 0, 1, 1)], "v").size, 0);
});

test("boxes side by side with a gap, in a row or in a grid", () => {
  assert.deepEqual(Object.fromEntries(spaceBy([b("a", 0, 0, 100, 50), b("b", 500, 10, 100, 50)], 20)), { a: { x: 0 }, b: { x: 120 } });
  const cells = grid([b("a", 0, 0, 100, 50), b("b", 10, 0, 80, 50), b("c", 0, 100, 100, 60)], 10);
  assert.deepEqual(cells.get("c"), { x: 0, y: 70 });
  assert.deepEqual(Object.fromEntries(sameSize([b("a", 0, 0, 100, 1), b("b", 0, 0, 300, 1)], "w")), { a: { w: 300 }, b: { w: 300 } });
});

test("a moving box sticks to the centre of the page and to the edges of the others, within reach", () => {
  const stuck = snap(b("m", 855, 403, 200, 100), [b("o", 0, 500, 300, 300)], 1920, 1080, 6);
  assert.deepEqual([stuck.dx, stuck.dy, stuck.xs, stuck.ys], [5, -3, [960], [500]]);
  const free = snap(b("m", 820, 300, 200, 100), [], 1920, 1080, 6);
  assert.deepEqual([free.dx, free.dy, free.xs, free.ys], [0, 0, [], []]);
});

test("resizing from a corner keeps the other corner, the proportions with Maj, never below the minimum", () => {
  assert.deepEqual(resizeBox(b("a", 100, 100, 200, 100), "nw", 50, 20, false), b("a", 150, 120, 150, 80));
  assert.deepEqual(resizeBox(b("a", 100, 100, 200, 100), "se", 100, 0, true), b("a", 100, 100, 300, 150));
  assert.deepEqual(resizeBox(b("a", 100, 100, 200, 100), "se", -500, -500, false), b("a", 100, 100, 8, 8));
});

test("a turned box keeps its opposite corner where it was", () => {
  const box = b("a", 0, 0, 200, 100);
  assert.deepEqual(resizeTurned(box, 0, "se", 20, 10, false), resizeBox(box, "se", 20, 10, false));
  const turned = resizeTurned(box, 90, "se", 0, 50, false);
  assert.equal(turned.w, 250);
  assert.equal(turned.h, 100);
  const corner = (x: number, y: number, w: number, h: number) => ({ x: x + w / 2 + h / 2, y: y + h / 2 - w / 2 });
  assert.deepEqual(corner(turned.x, turned.y, turned.w, turned.h), corner(0, 0, 200, 100));
});

test("the turning handle is under the box: straight down is 0°, steps of 15° with Maj", () => {
  assert.equal(angle(0, 0, 0, 100, false), 0);
  assert.equal(angle(0, 0, -100, 0, false), 90);
  assert.equal(angle(0, 0, 0, -100, false), 180);
  assert.equal(angle(0, 0, 100, 90, true), -45);
});

test("a frame chooses the boxes it touches", () => {
  assert.deepEqual(within([b("a", 0, 0, 10, 10), b("b", 50, 50, 10, 10)], { x: 5, y: 5, w: 20, h: 20 }), ["a"]);
});
