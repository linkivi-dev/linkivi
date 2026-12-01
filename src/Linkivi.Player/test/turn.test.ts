import assert from "node:assert/strict";
import { test } from "node:test";
import { turnClass } from "../src/turn.ts";

test("a portrait screen turns its stage a quarter turn the chosen way", () => {
  assert.equal(turnClass(90), "turn-90");
  assert.equal(turnClass(270), "turn-270");
});

test("a landscape screen, or a state kept before formats, is not turned", () => {
  assert.equal(turnClass(0), null);
  assert.equal(turnClass(undefined), null);
  assert.equal(turnClass(180), null);
});
