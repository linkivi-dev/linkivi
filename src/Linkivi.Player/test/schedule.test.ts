import { test } from "node:test";
import assert from "node:assert/strict";
import { backoffSeconds, formatCode, nextIndex, readEvents } from "../src/schedule.ts";

test("the code is shown in two groups of three digits", () => {
  assert.equal(formatCode("482913"), "482 913");
});

test("reconnections wait 1, 2, 4… seconds, never more than a minute", () => {
  assert.deepEqual([0, 1, 2, 3, 6, 7, 20].map(backoffSeconds), [1, 2, 4, 8, 60, 60, 60]);
});

test("the loop goes back to the first image after the last", () => {
  assert.equal(nextIndex(0, 3, new Set()), 1);
  assert.equal(nextIndex(2, 3, new Set()), 0);
  assert.equal(nextIndex(0, 1, new Set()), 0);
});

test("an image that failed is skipped, and none left means the neutral screen", () => {
  assert.equal(nextIndex(0, 3, new Set([1])), 2);
  assert.equal(nextIndex(2, 3, new Set([0, 1])), 2);
  assert.equal(nextIndex(0, 2, new Set([0, 1])), null);
});

test("the revisions are read from the event stream, even cut in the middle", () => {
  const first = readEvents("event: revision\ndata: abc\n\n: keep-alive\n\nevent: revi");
  assert.deepEqual(first.revisions, ["abc"]);
  const second = readEvents(first.rest + "sion\r\ndata: def\r\n\r\n");
  assert.deepEqual(second.revisions, ["def"]);
  assert.equal(second.rest, "");
});

test("the orders are read from the stream next to the revisions; what is not understood is left out", () => {
  const read = readEvents('event: command\ndata: {"id":"a1","action":"restart"}\n\nevent: revision\ndata: abc\n\nevent: command\ndata: {oops\n\n');
  assert.deepEqual(read.commands, [{ id: "a1", action: "restart" }]);
  assert.deepEqual(read.revisions, ["abc"]);
});
