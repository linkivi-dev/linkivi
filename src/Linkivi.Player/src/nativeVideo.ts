// A video layer played by the device's own player, under the page, for a browser without H.264 (players.md, rule 23 bis; ADR 0048).
import { asView, combine, holeIn, pictureIn, type Turn } from "./frame.ts";
import type { NativeBridge } from "./native.ts";

/** The part of the bridge that plays videos; an older shell has none of it. */
export interface VideoBridge {
  /** Gets the kept file ready in the player `id`, under the page. */
  videoOpen(id: number, source: string): void;
  videoPlay(id: number): void;
  videoPause(id: number): void;
  videoSeek(id: number, seconds: number): void;
  /** From 0 (no sound) to 1. */
  videoVolume(id: number, volume: number): void;
  /** Where the video goes, as JSON (`Place`), in pixels of the device. */
  videoPlace(id: number, place: string): void;
  videoClose(id: number): void;
  /** Where the player stands, as JSON (`VideoState`). */
  videoState(id: number): string;
  /** A small picture of the kept file at `seconds`, as a data address, or "". */
  videoFrame(source: string, seconds: number): string;
}

interface VideoState {
  status: "loading" | "ready" | "failed";
  playing: boolean;
  ended: boolean;
  time: number;
  duration: number;
  width: number;
  height: number;
  error: string;
}

const pollMs = 100;
let lastId = 0;

/** The bridge when the shell must play the videos itself: it can, and the browser reads no H.264. */
export function videoBridge(bridge: NativeBridge | null, readsH264: () => boolean): VideoBridge | null {
  return bridge && typeof bridge.videoOpen === "function" && !readsH264() ? (bridge as VideoBridge) : null;
}

export function browserReadsH264(): boolean {
  return document.createElement("video").canPlayType('video/mp4; codecs="avc1.640028"') !== "";
}

/**
 * An empty layer that answers like a `<video>` for what the stage asks of one, while the shell plays the file under it: the page is
 * transparent there, so the fades, the turned screen and the widgets above stay those of the page.
 */
export function nativeVideo(bridge: VideoBridge): HTMLVideoElement {
  document.documentElement.classList.add("native-video");
  const id = ++lastId;
  const node = document.createElement("div");
  let state: VideoState | null = null;
  let error: { code: number; message: string } | null = null;
  let muted = true;
  let volume = 1;
  let placed = "";
  let timer = 0;
  let frame = 0;
  let waiting: { resolve: () => void; reject: (error: Error) => void }[] = [];

  const read = () => JSON.parse(bridge.videoState(id)) as VideoState;
  const loaded = () => state?.status === "ready";
  const tell = (name: string) => node.dispatchEvent(new Event(name));
  const settle = (failure: Error | null) => {
    const all = waiting;
    waiting = [];
    all.forEach((one) => (failure ? one.reject(failure) : one.resolve()));
  };

  const poll = () => {
    const before = state;
    const now = read();
    state = now;
    if (now.status === "failed") {
      window.clearInterval(timer);
      error = { code: 4, message: now.error };
      const failure = new Error(now.error);
      failure.name = "EncodingError";
      settle(failure);
      tell("error");
      return;
    }
    if (now.status === "ready" && before?.status !== "ready") {
      tell("loadeddata");
      tell("canplay");
    }
    if (now.playing || now.ended) settle(null);
    if (now.playing) tell("timeupdate");
    if (now.ended && !before?.ended) tell("ended");
  };

  const place = () => {
    // The part of a scene that held it is gone: nobody will give the player back.
    if (!node.isConnected) return close();
    frame = window.requestAnimationFrame(place);
    const layer = { width: node.offsetWidth, height: node.offsetHeight };
    const style = getComputedStyle(node);
    let turn: Turn = { a: 1, b: 0, c: 0, d: 1 };
    let alpha = 1;
    for (let at: Element | null = node; at; at = at.parentElement) {
      const own = getComputedStyle(at);
      alpha *= Number(own.opacity);
      if (own.transform !== "none") turn = combine(new DOMMatrixReadOnly(own.transform), turn);
    }
    const shown = node.getBoundingClientRect();
    const picture = pictureIn(layer, { width: state?.width ?? 0, height: state?.height ?? 0 }, style.objectFit, style.objectPosition);
    const backdrop = node.previousElementSibling as HTMLElement | null;
    const hole = backdrop?.dataset["kind"] === "none" ? "" : holeIn(layer, picture, backdrop?.dataset["kind"] === "blur" ? 1.1 : 1);
    if (backdrop && backdrop.dataset["hole"] !== hole) {
      backdrop.dataset["hole"] = hole;
      backdrop.style.clipPath = hole;
    }
    const ratio = window.devicePixelRatio;
    const next = JSON.stringify({
      x: (shown.left + shown.width / 2) * ratio,
      y: (shown.top + shown.height / 2) * ratio,
      width: layer.width * ratio,
      height: layer.height * ratio,
      ...asView(turn),
      alpha,
      picture: { left: picture.left * ratio, top: picture.top * ratio, width: picture.width * ratio, height: picture.height * ratio },
    });
    if (next !== placed) {
      placed = next;
      bridge.videoPlace(id, next);
    }
  };

  const close = () => {
    window.clearInterval(timer);
    window.cancelAnimationFrame(frame);
    placed = "";
    state = null;
    error = null;
    bridge.videoClose(id);
    const stopped = new Error("The video was replaced.");
    stopped.name = "AbortError";
    settle(stopped);
  };
  const open = (source: string) => {
    close();
    node.setAttribute("src", source);
    bridge.videoOpen(id, source);
    bridge.videoVolume(id, muted ? 0 : volume);
    timer = window.setInterval(poll, pollMs);
    place();
  };

  const methods = {
    play: () => {
      bridge.videoPlay(id);
      return new Promise<void>((resolve, reject) => waiting.push({ resolve, reject }));
    },
    pause: () => bridge.videoPause(id),
    /** Without a source, as after `release`, the player is given back. */
    load: () => {
      if (!node.getAttribute("src")) close();
    },
    canPlayType: () => "native",
    still: () => bridge.videoFrame(node.getAttribute("src") ?? "", state?.time ?? 0),
  };
  Object.assign(node, methods);
  Object.defineProperties(node, {
    src: { get: () => node.getAttribute("src") ?? "", set: open },
    currentTime: { get: () => (state ? read().time : 0), set: (seconds: number) => bridge.videoSeek(id, seconds) },
    duration: { get: () => (loaded() ? state!.duration : NaN) },
    paused: { get: () => !state?.playing },
    ended: { get: () => state?.ended ?? false },
    readyState: { get: () => (loaded() ? 4 : 0) },
    networkState: { get: () => (error ? 3 : 1) },
    videoWidth: { get: () => state?.width ?? 0 },
    videoHeight: { get: () => state?.height ?? 0 },
    error: { get: () => error },
    muted: {
      get: () => muted,
      set: (value: boolean) => {
        muted = value;
        bridge.videoVolume(id, muted ? 0 : volume);
      },
    },
    volume: {
      get: () => volume,
      set: (value: number) => {
        volume = value;
        bridge.videoVolume(id, muted ? 0 : volume);
      },
    },
  });
  return node as unknown as HTMLVideoElement;
}
