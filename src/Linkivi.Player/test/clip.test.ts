import { test } from "node:test";
import assert from "node:assert/strict";
import { clipAt, playClip, playsOf } from "../src/clip.ts";

test("a whole video plays once, its length being counted in whole seconds", () => {
  assert.equal(playsOf(14, 13.04), 1);
  assert.equal(playsOf(14, 14), 1);
  assert.equal(playsOf(2, 1.1), 1);
  assert.equal(playsOf(1, 0.4), 1);
});

test("a video plays as many times as chosen", () => {
  assert.equal(playsOf(6, 3), 2);
  assert.equal(playsOf(28, 13.04), 2);
  assert.equal(playsOf(140, 13.04), 10);
  assert.equal(playsOf(130, 13), 10);
  assert.equal(playsOf(20, 1.1), 10);
});

test("a video joining the loop stands where its clip is now, with the plays left", () => {
  assert.deepEqual(clipAt(2, 10, 3, 0), { at: 2, left: 3 });
  assert.deepEqual(clipAt(2, 10, 3, 3.5), { at: 5.5, left: 3 });
  assert.deepEqual(clipAt(2, 10, 3, 23), { at: 5, left: 1 });
});

test("a video joining the loop after its last play stands on its last picture", () => {
  assert.deepEqual(clipAt(0, 13, 1, 13.5), { at: 12.95, left: 1 });
});

/** A video as far as its clip goes: it counts how often it starts, and it ends when told. */
class FakeVideo extends EventTarget {
  dataset: Record<string, string> = {};
  currentTime = 0;
  ended = false;
  paused = false;
  plays = 0;
  pause(): void {
    this.paused = true;
  }
  async play(): Promise<void> {
    this.paused = false;
    this.plays++;
  }
  reach(time: number, ended = false): void {
    this.currentTime = time;
    this.ended = ended;
    this.dispatchEvent(new Event("timeupdate"));
    // Going back to the start, the video is no longer ended.
    if (this.currentTime !== time) this.ended = false;
    if (ended) this.dispatchEvent(new Event("ended"));
  }
}

function clip(left: number, end: string): { video: FakeVideo; overs: () => number } {
  const video = new FakeVideo();
  video.dataset = { start: "1", end, left: String(left) };
  let overs = 0;
  playClip(video as unknown as HTMLVideoElement, () => overs++);
  return { video, overs: () => overs };
}

test("a whole video does not start again at its end: it stays on its last picture", () => {
  const { video, overs } = clip(1, "");
  video.reach(8, true);
  assert.deepEqual([video.plays, video.currentTime, overs()], [0, 8, 1]);
});

test("an extract starts again while it has plays left, then stops at its end, told once", () => {
  const { video, overs } = clip(2, "4");
  video.reach(4.1);
  assert.deepEqual([video.plays, video.currentTime, overs()], [1, 1, 0]);
  video.reach(4.1);
  video.reach(4.2);
  assert.deepEqual([video.plays, video.paused, overs()], [1, true, 1]);
});

test("an extract that ends with the file counts one play, not two", () => {
  const { video, overs } = clip(2, "8");
  video.reach(8, true);
  assert.deepEqual([video.plays, video.currentTime, overs()], [1, 1, 0]);
  video.reach(8, true);
  assert.deepEqual([video.plays, overs()], [1, 1]);
});
