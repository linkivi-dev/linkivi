// Starting and giving back the videos of the stage (players.md, rule 12).

/** How long a video in the back may take to be ready before it is asked to play, then before it is skipped. */
export const videoNudgeMs = 5_000;
export const videoGiveUpMs = 30_000;
/** How long a ready video may take to start playing before it is skipped. */
const videoPlayMs = 10_000;

/** Empties a video no longer shown, so it gives back the device's video decoder (a Raspberry Pi has few). */
export function release(video: HTMLVideoElement): void {
  if (!video.getAttribute("src")) return;
  video.pause();
  video.removeAttribute("src");
  video.load();
}

/** `play()`, or an error when the video does not start in time: its promise may never settle on a busy decoder. */
export async function playOrSkip(video: HTMLVideoElement): Promise<void> {
  let timer = 0;
  const late = new Promise<never>((_, reject) => {
    timer = window.setTimeout(() => {
      const error = new Error("The video does not start.");
      error.name = "EncodingError";
      reject(error);
    }, videoPlayMs);
  });
  try {
    await Promise.race([video.play(), late]);
  } finally {
    window.clearTimeout(timer);
  }
}
