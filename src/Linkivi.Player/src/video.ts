// Starting and giving back the videos of the stage (players.md, rule 12).

/** How long a video in the back may take to be ready before it is asked to play, then before it is skipped. */
export const videoNudgeMs = 5_000;
export const videoGiveUpMs = 30_000;
/** How long a ready video may take to start playing before it is skipped. */
const videoPlayMs = 10_000;
/** How long the first picture of a video that plays is waited for: a hidden layer may never tell it. */
const firstPictureMs = 500;

/** Empties a video no longer shown, so it gives back the device's video decoder (a Raspberry Pi has few). */
export function release(video: HTMLVideoElement): void {
  if (!video.getAttribute("src")) return;
  video.pause();
  video.removeAttribute("src");
  video.load();
}

/** A video that cannot be played: skipped without alarm (players.md, rule 12), its reason shown in the hidden settings of a shell (rule 26). */
export class Unplayable extends Error {
  constructor(message: string) {
    super(message);
    this.name = "EncodingError";
  }
}

/** Why a video failed, in one line: the step, the browser's own code and words, how far the file was read, its size, and whether the browser reads H.264 at all. */
export function videoFailure(step: string, video: Pick<HTMLVideoElement, "error" | "readyState" | "networkState" | "videoWidth" | "videoHeight" | "canPlayType">): string {
  const reason = video.error ? `code ${video.error.code}${video.error.message ? ` ${video.error.message.slice(0, 120)}` : ""}` : "no code";
  const size = video.videoWidth > 0 ? ` · ${video.videoWidth} × ${video.videoHeight}` : "";
  const h264 = video.canPlayType('video/mp4; codecs="avc1.640028"') || "no";
  return `${step} · ${reason} · ready ${video.readyState}, network ${video.networkState}${size} · H.264 ${h264}`;
}

/** `play()`, or an error when the video does not start in time: its promise may never settle on a busy decoder. */
export async function playOrSkip(video: HTMLVideoElement): Promise<void> {
  let timer = 0;
  const late = new Promise<never>((_, reject) => {
    timer = window.setTimeout(() => {
      reject(new Unplayable(videoFailure("play", video)));
    }, videoPlayMs);
  });
  try {
    await Promise.race([video.play(), late]);
  } finally {
    window.clearTimeout(timer);
  }
}

/** The first picture is drawn: a fade that starts before it would be over, or cut, once a slow device draws. */
export function firstPicture(video: HTMLVideoElement): Promise<void> {
  if (typeof video.requestVideoFrameCallback !== "function") return Promise.resolve();
  return new Promise((resolve) => {
    const timer = window.setTimeout(resolve, firstPictureMs);
    video.requestVideoFrameCallback(() => {
      window.clearTimeout(timer);
      resolve();
    });
  });
}
