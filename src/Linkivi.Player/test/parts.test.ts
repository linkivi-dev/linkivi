import assert from "node:assert/strict";
import { test } from "node:test";
import type { PlayerState } from "../src/api.ts";
import { everyImage, everyWidget, showingOf } from "../src/parts.ts";

const image = (url: string) => ({ url, durationSeconds: 8, video: false, fit: "contain", background: "blur", focusX: 50, focusY: 50, motion: "none", start: 0, volume: 0, transition: "fade", transitionSpeed: "normal" });
const clock = { kind: "clock", place: "top-left", size: "medium", look: "dark" } as unknown as NonNullable<PlayerState["widgets"]>[number];
const base = {
  revision: "r1", name: "Accueil", orientation: "landscape", rotation: 0,
  images: [image("/a")],
  parts: [{ weight: 2, images: [image("/a")] }, { weight: 1, images: [image("/b")] }],
  split: "columns",
  widgets: [clock],
} as unknown as PlayerState;

test("a scene split in parts shows its parts with their shares and the scene's widgets", () => {
  const showing = showingOf(base, -1);
  assert.deepEqual(showing.parts?.map((p) => p.weight), [2, 1]);
  assert.equal(showing.rows, false);
  assert.deepEqual(showing.widgets, [clock]);
});

test("a playlist or a full scene shows no parts", () => {
  assert.equal(showingOf({ ...base, parts: null, split: null }, -1).parts, null);
  assert.equal(showingOf({ ...base, parts: [{ weight: 1, images: [image("/a")] }] }, -1).parts, null);
});

test("a programmed scene in portrait lays its parts in rows, and a slot without widget of its own keeps the screen's", () => {
  const state = {
    ...base,
    parts: null,
    slots: [{ days: 127, start: 0, end: 1440, images: [image("/c")], parts: [{ weight: 1, images: [image("/c")] }, { weight: 1, images: [image("/d")] }], split: "rows" }],
  } as unknown as PlayerState;
  const showing = showingOf(state, 0);
  assert.equal(showing.rows, true);
  assert.equal(showing.parts?.length, 2);
  assert.deepEqual(showing.widgets, [clock]);
});

test("a slot whose scene has no widget shows none (scenes.md, rule 11)", () => {
  const state = { ...base, slots: [{ days: 127, start: 0, end: 1440, images: [image("/c")], widgets: [] }] } as unknown as PlayerState;
  assert.deepEqual(showingOf(state, 0).widgets, []);
});

test("every part of every scene is kept for the play without network", () => {
  const state = {
    ...base,
    slots: [{ days: 127, start: 0, end: 1440, images: [image("/c")], parts: [{ weight: 1, images: [image("/c")] }, { weight: 1, images: [image("/d")] }], widgets: [clock] }],
  } as unknown as PlayerState;
  assert.deepEqual([...new Set(everyImage(state).map((i) => i.url))].sort(), ["/a", "/b", "/c", "/d"]);
  assert.equal(everyWidget(state).length, 2);
});

test("a scene played as a content of the loop keeps the files of its parts too", () => {
  const scene = { ...image(""), scene: { split: "columns", parts: [{ weight: 1, images: [image("/e")] }, { weight: 1, images: [image("/f")] }] } };
  const state = { ...base, parts: null, split: null, images: [image("/a"), scene] } as unknown as PlayerState;
  assert.deepEqual(everyImage(state).map((i) => i.url).filter((url) => url).sort(), ["/a", "/e", "/f"]);
});
