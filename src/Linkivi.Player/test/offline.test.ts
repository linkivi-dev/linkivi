import assert from "node:assert/strict";
import { test } from "node:test";
import { isOffline, staleImages } from "../src/offline.ts";

test("the badge waits for the full delay without answer", () => {
  assert.equal(isOffline(1000, 60_999, 60_000), false);
  assert.equal(isOffline(1000, 61_000, 60_000), true);
});

test("an answer from the server hides the badge again", () => {
  assert.equal(isOffline(120_000, 121_000, 60_000), false);
});

test("the images the new state no longer shows are dropped, whatever the host", () => {
  const kept = ["http://localhost:5100/api/player/v1/media/a", "http://localhost:5100/api/player/v1/media/b"];
  assert.deepEqual(staleImages(kept, ["/api/player/v1/media/b"]), ["http://localhost:5100/api/player/v1/media/a"]);
});

test("an empty state drops every kept image", () => {
  assert.deepEqual(staleImages(["http://h/api/player/v1/media/a"], []), ["http://h/api/player/v1/media/a"]);
});
