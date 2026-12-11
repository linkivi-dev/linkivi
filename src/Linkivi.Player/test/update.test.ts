import { test } from "node:test";
import assert from "node:assert/strict";
import { shouldReload } from "../src/update.ts";

test("a player running another build than the server's reloads once for it (players.md, rule 11 bis)", () => {
  assert.equal(shouldReload("b2", "a1", null), true);
  assert.equal(shouldReload("b2", "a1", "b2"), false);
  assert.equal(shouldReload("b2", "a1", "a0"), true);
  assert.equal(shouldReload("a1", "a1", null), false);
  assert.equal(shouldReload(null, "a1", null), false);
  assert.equal(shouldReload("b2", "", null), false);
});
