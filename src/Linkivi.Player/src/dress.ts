// Puts a content's look on its layer (applications.md, rules 5 to 7): framing, backdrop, slow zoom.
import { framing, type Look } from "./look.ts";

/** The clip of a video in seconds (end null: its end) and its volume, 0 without sound. */
export interface Clip {
  start: number;
  end: number | null;
  volume: number;
  /** How long the content lasts, in seconds: the clip plays as many times as it holds (applications.md, rule 4). */
  seconds: number;
  /** How long the content has been going on, in seconds (a synchronized screen joining the loop): asked again once the video is ready. */
  elapsed?: () => number;
  /** Told once the last play is over, the video staying on its last picture. */
  over?: () => void;
}

/** Framing on the layer; on its backdrop, the blurred `blurSource`, a colour, or nothing (black). */
export function dress(layer: HTMLElement, backdrop: HTMLElement, look: Look, blurSource: string | null): void {
  const frame = framing(look);
  layer.style.objectFit = frame.fit;
  layer.style.objectPosition = frame.position;
  backdrop.style.backgroundImage = "";
  backdrop.style.backgroundColor = "";
  if (frame.blur && blurSource) {
    backdrop.dataset.kind = "blur";
    backdrop.style.backgroundImage = `url("${blurSource}")`;
  } else if (frame.color) {
    backdrop.dataset.kind = "color";
    backdrop.style.backgroundColor = frame.color;
  } else {
    backdrop.dataset.kind = "none";
  }
}

/** The slow zoom, started again for this showing and lasting the whole content. */
export function move(layer: HTMLElement, motion: string | null, seconds: number): void {
  layer.classList.remove("zoom-in", "zoom-out");
  if (!motion) return;
  void layer.offsetWidth;
  layer.style.animationDuration = `${Math.max(1, seconds)}s`;
  layer.classList.add(motion);
}

/** A small still of the video where it is, for its blurred backdrop; null when the browser cannot draw it. */
export function frameOf(video: HTMLVideoElement & { still?: () => string }): string | null {
  try {
    if (video.still) return video.still() || null;
    const canvas = document.createElement("canvas");
    canvas.width = 160;
    canvas.height = 90;
    canvas.getContext("2d")?.drawImage(video, 0, 0, canvas.width, canvas.height);
    return canvas.toDataURL("image/jpeg", 0.7);
  } catch {
    return null;
  }
}
