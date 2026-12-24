// What a person asks of this device from the back-office (players.md, rules 43 to 49; ADR 0051): start the player again, take every file
// again, give an image, install a later version. The device says it received the order first; a server that answers « too late » leaves it undone.
import { captureFailed, download, progress, receive, sendCapture } from "./api.ts";
import { undo, type Turn } from "./frame.ts";
import { nativeBridge, uniqueFiles, type NativeBridge } from "./native.ts";
import { piShell, type PiShell } from "./pi.ts";
import { updatePlayer } from "./shellUpdate.ts";
import { renew } from "./store.ts";
import type { Command } from "./schedule.ts";

/** The longest side of the image sent, in pixels. */
export const captureSide = 960;

const wait = (ms: number) => new Promise<void>((done) => window.setTimeout(done, ms));

/** What the session lends to carry out an order. */
export interface Playing {
  /** Every file of the current version. */
  files(): string[];
  /** Reads the state again: a publication comes with the order. */
  load(): Promise<void>;
  /** The files changed on the device: what plays starts again from them. */
  replay(): void;
}

export async function obey(token: string, command: Command, playing: Playing): Promise<void> {
  if (command.action === "capture") {
    await capture(token, command.id);
    return;
  }
  if (!(await receive(token, command.id))) return;
  if (command.action === "restart") {
    restart();
  } else if (command.action === "refresh") {
    await refresh(token, command.id, playing);
  } else if (command.action === "update") {
    await updatePlayer(token, command.id);
  }
}

function restart(): void {
  const bridge = nativeBridge();
  if (bridge?.restart) bridge.restart();
  else if (!piShell()?.restart()) window.location.reload();
}

async function refresh(token: string, id: string, playing: Playing): Promise<void> {
  await playing.load();
  const tell = spaced((percent) => progress(token, id, percent).catch(() => undefined));
  const bridge = nativeBridge();
  const files = uniqueFiles(playing.files());
  if (!bridge) {
    await renewAll(files, (url, onShare) => renew(url, () => download(token, url, onShare, true)), tell);
  } else if (bridge.refetch && bridge.refetched) {
    bridge.keep(token, JSON.stringify(files));
    bridge.refetch();
    await refetchedByShell(bridge as Required<Pick<NativeBridge, "refetched">>, tell, wait);
  }
  playing.replay();
  await progress(token, id, 100).catch(() => undefined);
}

/** Every file, one after the other; one that does not come keeps its old copy (rule 46). */
export async function renewAll(
  files: readonly string[],
  take: (url: string, onShare: (share: number) => void) => Promise<void>,
  tell: (percent: number) => void,
): Promise<void> {
  for (let i = 0; i < files.length; i++) {
    const say = (share: number) => tell(Math.floor(((i + share) / files.length) * 100));
    try {
      await take(files[i], say);
    } catch {
      // The old copy stays.
    }
    say(1);
  }
}

/** Waits until the app has taken every file again. */
export async function refetchedByShell(
  bridge: { refetched(): number },
  tell: (percent: number) => void,
  pause: (ms: number) => Promise<void>,
): Promise<void> {
  for (let share = bridge.refetched(); share < 1; share = bridge.refetched()) {
    tell(Math.floor(share * 100));
    await pause(1000);
  }
}

/** One word per second at most, never « 100 » before the end; the same again only after 30 seconds, since the server forgets a silent device. */
export function spaced(say: (percent: number) => void, now: () => number = Date.now): (percent: number) => void {
  let last = -1;
  let at = -Infinity;
  return (percent) => {
    const shown = Math.min(99, percent);
    if (now() - at < (shown === last ? 30_000 : 1000)) return;
    last = shown;
    at = now();
    say(shown);
  };
}

async function capture(token: string, id: string): Promise<void> {
  const bridge = nativeBridge();
  const pi = piShell();
  try {
    if (bridge?.capture && bridge.captured) {
      await sendCapture(token, id, await upright(await capturedByShell(bridge as Capturing, wait)));
    } else if (pi) {
      await sendCapture(token, id, await upright(await pi.capture()));
    } else {
      await captureFailed(token, id, "unsupported");
    }
  } catch {
    await captureFailed(token, id, "failed").catch(() => undefined);
  }
}

export type Capturing = Required<Pick<NativeBridge, "capture" | "captured">>;

/** The image of the app's window, in base64; the app needs a moment to copy it. */
export async function capturedByShell(bridge: Capturing, pause: (ms: number) => Promise<void>, tries = 50): Promise<string> {
  bridge.capture(captureSide);
  for (let i = 0; i < tries; i++) {
    const image = bridge.captured();
    if (image === "-") throw new Error("capture");
    if (image) return image;
    await pause(100);
  }
  throw new Error("capture");
}

function jpeg(base64: string): Blob {
  const text = atob(base64);
  const bytes = new Uint8Array(text.length);
  for (let i = 0; i < text.length; i++) bytes[i] = text.charCodeAt(i);
  return new Blob([bytes], { type: "image/jpeg" });
}

/** The size of the image sent: its longest side at most `captureSide`, never larger than it is. */
export function captureSize(width: number, height: number): { width: number; height: number } {
  const ratio = Math.min(1, captureSide / Math.max(width, height));
  return { width: Math.round(width * ratio), height: Math.round(height * ratio) };
}

/** How the stage is turned and flipped to suit the way the screen is hung; the style sheet decides, by the window's shape. */
function turnOfStage(): Turn {
  const stage = document.querySelector(".stage");
  return new DOMMatrixReadOnly(stage ? getComputedStyle(stage).transform : "none");
}

/**
 * The image as people see it in front of the screen (rule 47): the device gives what it sends to a screen hung on its side or flipped. Made
 * smaller too, since Chromium gives it at the size of the screen.
 */
async function upright(base64: string): Promise<Blob> {
  const back = undo(turnOfStage());
  const picture = await createImageBitmap(jpeg(base64));
  const { width, height } = captureSize(picture.width, picture.height);
  const canvas = document.createElement("canvas");
  Object.assign(canvas, back.a === 0 ? { width: height, height: width } : { width, height });
  const context = canvas.getContext("2d")!;
  context.setTransform(back.a, back.b, back.c, back.d, canvas.width / 2, canvas.height / 2);
  context.drawImage(picture, -width / 2, -height / 2, width, height);
  picture.close();
  return new Promise((done, fail) => canvas.toBlob((blob) => (blob ? done(blob) : fail(new Error("capture"))), "image/jpeg", 0.8));
}

/** On a Raspberry Pi, the screen is really off during a standby (rule 45). */
export function screenOff(off: boolean, shell: PiShell | null = piShell()): void {
  shell?.screen(!off);
}
