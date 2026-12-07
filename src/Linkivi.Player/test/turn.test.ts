import assert from "node:assert/strict";
import { test } from "node:test";
import { mirrorClasses, turnClass } from "../src/turn.ts";

test("a portrait screen turns its stage a quarter turn the chosen way", () => {
  assert.equal(turnClass(90), "turn-90");
  assert.equal(turnClass(270), "turn-270");
});

test("a landscape screen, or a state kept before formats, is not turned", () => {
  assert.equal(turnClass(0), null);
  assert.equal(turnClass(undefined), null);
  assert.equal(turnClass(180), null);
});

test("a flipped screen gets one class per flip, and none without them", () => {
  assert.deepEqual(mirrorClasses(true, false), ["mirror-x"]);
  assert.deepEqual(mirrorClasses(false, true), ["mirror-y"]);
  assert.deepEqual(mirrorClasses(true, true), ["mirror-x", "mirror-y"]);
  assert.deepEqual(mirrorClasses(undefined, null), []);
});
