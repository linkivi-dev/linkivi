import { test } from "node:test";
import assert from "node:assert/strict";
import { capturedByShell, captureSize, refetchedByShell, renewAll, spaced } from "../src/remote.ts";

const now = () => Promise.resolve();

test("every file is taken again; one that fails does not stop the others", async () => {
  const taken: string[] = [];
  const said: number[] = [];
  await renewAll(["/m/1", "/m/2"], async (url, onShare) => {
    onShare(0.5);
    if (url === "/m/1") throw new Error("offline");
    taken.push(url);
  }, (percent) => said.push(percent));
  assert.deepEqual(taken, ["/m/2"]);
  assert.deepEqual(said, [25, 50, 75, 100]);
});

test("the progress is told once a second at most, and never says it is over", () => {
  const said: number[] = [];
  let time = 0;
  const tell = spaced((percent) => said.push(percent), () => time);
  for (const [at, percent] of [[0, 0], [500, 10], [1000, 20], [2000, 20], [3000, 100], [32000, 100], [33000, 100]]) {
    time = at;
    tell(percent);
  }
  assert.deepEqual(said, [0, 20, 99, 99]);
});

test("the app is followed until it has taken everything", async () => {
  const shares = [0, 0.42, 1];
  const said: number[] = [];
  await refetchedByShell({ refetched: () => shares.shift()! }, (percent) => said.push(percent), now);
  assert.deepEqual(said, [0, 42]);
});

test("the image of the app comes once it is ready, a failure or a long silence is one", async () => {
  const answers = ["", "", "abc"];
  assert.equal(await capturedByShell({ capture: () => undefined, captured: () => answers.shift()! }, now), "abc");
  await assert.rejects(capturedByShell({ capture: () => undefined, captured: () => "-" }, now));
  await assert.rejects(capturedByShell({ capture: () => undefined, captured: () => "" }, now, 3));
});

test("the image sent is at most 960 pixels on its longest side, never made larger", () => {
  assert.deepEqual(captureSize(3840, 2160), { width: 960, height: 540 });
  assert.deepEqual(captureSize(1080, 1920), { width: 540, height: 960 });
  assert.deepEqual(captureSize(800, 480), { width: 800, height: 480 });
});
