// Getting a video of the stage ready in its hidden layer, then starting it (players.md, rule 12).
import { clipAt, playsOf } from "./clip.ts";
import type { Clip } from "./dress.ts";
import { playOrSkip, Unplayable, videoFailure, videoGiveUpMs, videoNudgeMs } from "./video.ts";

/**
 * Loads the video at the start of its clip (or where a synchronized zone stands) and starts it, or fails. `freeDecoder` is called when it
 * does not get ready in time.
 */
export async function prepareVideo(video: HTMLVideoElement, source: string, clip: Clip, freeDecoder: () => void): Promise<void> {
  await loaded(video, source, clip.start + Math.max(0, clip.elapsed?.() ?? 0), freeDecoder);
  const fileEnd = Number.isFinite(video.duration) ? video.duration : clip.start + clip.seconds;
  const length = Math.min(clip.end ?? fileEnd, fileEnd) - clip.start;
  const plays = playsOf(clip.seconds, clip.end === null ? length : clip.end - clip.start);
  const now = clipAt(clip.start, length, plays, clip.elapsed?.() ?? 0);
  if (clip.elapsed && Math.abs(video.currentTime - now.at) > 0.25) video.currentTime = now.at;
  video.dataset.left = String(now.left);
  video.muted = clip.volume <= 0;
  video.volume = Math.min(1, Math.max(0, clip.volume / 100));
  try {
    await playOrSkip(video);
  } catch (error) {
    if (video.muted || !(error instanceof Error) || error.name !== "NotAllowedError") throw error;
    video.muted = true;
    await playOrSkip(video);
  }
}

function loaded(video: HTMLVideoElement, source: string, at: number, freeDecoder: () => void): Promise<void> {
  return new Promise<void>((resolve, reject) => {
    // A video waiting in the back may never get ready on its own (Chromium of a Raspberry Pi): it is asked to play after a moment,
    // and given up after a while, so the loop goes on instead of the video in front playing again and again.
    const nudge = window.setTimeout(() => {
      freeDecoder();
      video.muted = true;
      void video.play().catch(() => undefined);
    }, videoNudgeMs);
    const giveUp = window.setTimeout(() => failed(), videoGiveUpMs);
    const done = () => {
      window.clearTimeout(nudge);
      window.clearTimeout(giveUp);
      video.removeEventListener("canplay", ready);
      video.removeEventListener("loadeddata", ready);
      video.removeEventListener("error", failed);
    };
    const ready = () => {
      done();
      resolve();
    };
    const failed = () => {
      done();
      reject(new Unplayable(videoFailure("load", video)));
    };
    video.addEventListener("canplay", ready);
    video.addEventListener("loadeddata", ready);
    video.addEventListener("error", failed);
    if (video.src === source) {
      video.currentTime = at;
      if (video.readyState >= 2) ready();
    } else {
      video.src = source;
      video.currentTime = at;
    }
  });
}
