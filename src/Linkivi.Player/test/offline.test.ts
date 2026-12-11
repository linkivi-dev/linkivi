import assert from "node:assert/strict";
import { test } from "node:test";
import { feedsOf, filesOf, isOffline, staleImages, weathersOf } from "../src/offline.ts";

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

test("a composition keeps the files of its page, an image or a video its own file", () => {
  assert.deepEqual(filesOf({ url: "", composition: "{}", media: ["/m/a", "/m/b"] }), ["/m/a", "/m/b"]);
  assert.deepEqual(filesOf({ url: "/m/c" }), ["/m/c"]);
  assert.deepEqual(filesOf({ url: "", composition: "{}", media: null }), []);
});

test("the feeds of a composition's Flux RSS elements are kept, like the feed of a content", () => {
  const page = JSON.stringify({ v: 1, w: 1920, h: 1080, bg: "#FFFFFF", els: [{ id: "e1", type: "rss", x: 0, y: 0, w: 10, h: 10, rot: 0, opacity: 1, feed: "/f/k1" }] });
  assert.deepEqual(feedsOf({ composition: page }), ["/f/k1"]);
  assert.deepEqual(feedsOf({ feed: { url: "/f/k2" } }), ["/f/k2"]);
  assert.deepEqual(feedsOf({ composition: "not json" }), []);
});

test("the forecasts of a Météo content and of a composition's Météo elements are kept (compositions.md, rule 11 quater)", () => {
  const el = (id: string, weather: string, hidden = false) => ({ id, type: "weather", x: 0, y: 0, w: 10, h: 10, rot: 0, opacity: 1, weather, hidden });
  const page = JSON.stringify({ v: 1, w: 1920, h: 1080, bg: "#FFFFFF", els: [el("e1", "/w/46.52_6.63"), el("e2", "/w/46.52_6.63"), el("e3", "/w/47.37_8.54", true)] });
  assert.deepEqual(weathersOf({ composition: page }), ["/w/46.52_6.63"]);
  assert.deepEqual(weathersOf({ weather: { url: "/w/46.20_6.14" } }), ["/w/46.20_6.14"]);
  assert.deepEqual(weathersOf({ composition: "not json" }), []);
});
