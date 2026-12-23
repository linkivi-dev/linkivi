// How many times a video plays, and where it stands (applications.md, rule 4; players.md, rules 7 and 28): the last play stays on its last
// picture until the next content comes. The moments are pure logic, tested with node --test.

/** The most plays the back-office lets choose (applications.md, rule 4). */
const maxPlays = 10;
/** A play over is shown this close to its end, in seconds: at the end itself, the browser would start it again. */
const beforeEnd = 0.05;

/**
 * How many times a clip of `length` seconds plays in a content of `seconds`. The server counts each play in whole seconds, a video that
 * plays to its own end rounded up: the count whose whole seconds fit the clip best is the one chosen in the back-office.
 */
export function playsOf(seconds: number, length: number): number {
  let best = 1;
  let gap = Infinity;
  for (let plays = 1; plays <= maxPlays; plays++) {
    const counted = seconds / plays;
    if (counted < 1 || Math.abs(counted - Math.round(counted)) > 0.001) continue;
    // 14 stands for a clip of just over 13 seconds up to 14: the middle of that is the best fit.
    const off = Math.abs(counted - 0.49 - length);
    if (off < gap) {
      best = plays;
      gap = off;
    }
  }
  return best;
}

/** Where the clip stands after `elapsed` seconds, and how many plays are left, the current one included. */
export function clipAt(start: number, length: number, plays: number, elapsed: number): { at: number; left: number } {
  if (elapsed <= 0 || length <= 0) return { at: start, left: plays };
  const over = Math.floor(elapsed / length);
  if (over >= plays) return { at: start + Math.max(0, length - beforeEnd), left: 1 };
  return { at: start + (elapsed % length), left: plays - over };
}

/**
 * At the end of its clip or of its file, the video starts again while it has plays left (`data-left`); after the last one it stays on its
 * last picture and `over` is told.
 */
export function playClip(video: HTMLVideoElement, over: () => void): void {
  const ended = () => {
    const left = Number(video.dataset.left || 0);
    if (left <= 0) return;
    video.dataset.left = String(left - 1);
    if (left === 1) {
      video.pause();
      over();
      return;
    }
    video.currentTime = Number(video.dataset.start || 0);
    void video.play().catch(() => undefined);
  };
  video.addEventListener("timeupdate", () => {
    if (video.dataset.end && video.currentTime >= Number(video.dataset.end)) ended();
  });
  // A clip that ends with the file already went back to its start above: it is no longer ended.
  video.addEventListener("ended", () => {
    if (video.ended) ended();
  });
}
