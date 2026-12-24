import { test } from "node:test";
import assert from "node:assert/strict";
import { asView, combine, holeIn, pictureIn, undo } from "../src/frame.ts";
import { videoBridge } from "../src/nativeVideo.ts";
import type { NativeBridge } from "../src/native.ts";

const portrait = { width: 1080, height: 1920 };

test("a whole picture is centred in its layer, a filling one is cut around the point kept", () => {
  assert.deepEqual(pictureIn(portrait, { width: 1920, height: 1080 }, "contain", "50% 50%"), { left: 0, top: 656.25, width: 1080, height: 607.5 });
  const cover = pictureIn(portrait, { width: 1920, height: 1080 }, "cover", "0% 50%");
  assert.equal(cover.left, 0);
  assert.equal(Math.round(cover.width), 3413);
  assert.equal(cover.height, 1920);
});

test("a picture whose size is not known yet takes the whole layer", () => {
  assert.deepEqual(pictureIn(portrait, { width: 0, height: 0 }, "contain", "50% 50%"), { left: 0, top: 0, width: 1080, height: 1920 });
});

test("the backdrop is open where the picture is, also when it is enlarged", () => {
  const picture = { left: 0, top: 656, width: 1080, height: 608 };
  assert.equal(holeIn(portrait, picture, 1), 'path(evenodd, "M0 0H1080V1920H0Z M0.0 656.0H1080.0V1264.0H0.0Z")');
  assert.equal(holeIn(portrait, picture, 1.1), 'path(evenodd, "M0 0H1080V1920H0Z M49.1 683.6H1030.9V1236.4H49.1Z")');
});

test("a turned and mirrored stage becomes a scale then a rotation", () => {
  const quarter = { a: 0, b: 1, c: -1, d: 0 };
  assert.deepEqual(asView(quarter), { angle: 90, scaleX: 1, scaleY: 1 });
  assert.deepEqual(asView({ a: 1, b: 0, c: 0, d: -1 }), { angle: 0, scaleX: 1, scaleY: -1 });
  const view = asView(combine(quarter, { a: -1, b: 0, c: 0, d: 1 }));
  assert.deepEqual(view, { angle: -90, scaleX: 1, scaleY: -1 });
});

test("the shell plays the videos only when it can and the browser reads no H.264", () => {
  const older = { shell: () => "{}" } as unknown as NativeBridge;
  const newer = { ...older, videoOpen: () => undefined } as unknown as NativeBridge;
  assert.equal(videoBridge(null, () => false), null);
  assert.equal(videoBridge(older, () => false), null);
  assert.equal(videoBridge(newer, () => true), null);
  assert.equal(videoBridge(newer, () => false), newer);
});

test("undoing a turn gives the picture back as it was, flipped or not", () => {
  const quarter = (degrees: number) => {
    const [cos, sin] = [Math.cos((degrees * Math.PI) / 180), Math.sin((degrees * Math.PI) / 180)];
    return { a: cos, b: sin, c: -sin, d: cos };
  };
  for (const degrees of [0, 90, -90]) {
    for (const [x, y] of [[1, 1], [-1, 1], [1, -1], [-1, -1]]) {
      const shown = combine(quarter(degrees), { a: x, b: 0, c: 0, d: y });
      const back = combine(undo(shown), shown);
      assert.deepEqual([back.a, back.b, back.c, back.d].map((v) => Math.round(v) + 0), [1, 0, 0, 1]);
    }
  }
});
