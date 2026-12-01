// What the device shows: the images and videos, the code screen and the neutral screen (decisions 6 and 7 of ecrans.md).
import type { Texts } from "./config.ts";
import { formatCode } from "./schedule.ts";

function element(tag: string, className: string, text?: string): HTMLElement {
  const node = document.createElement(tag);
  node.className = className;
  if (text !== undefined) {
    node.textContent = text;
  }
  return node;
}

function wordmark(): HTMLElement {
  const mark = element("span", "wordmark", "linkiv");
  mark.appendChild(element("span", "dot", "i"));
  return mark;
}

export interface CodeView {
  show(code: string): void;
  offline(isOffline: boolean): void;
}

/** The code in big, the instruction, the address; « No Internet connection » when the server does not answer. */
export function codeView(root: HTMLElement, texts: Texts, address: string): CodeView {
  const screen = element("section", "code-screen");
  const digits = element("div", "digits");
  const instruction = element("p", "instruction", texts.CodeInstruction);
  const where = element("span", "address", address);
  const offline = element("span", "offline-line", texts.NoConnection);
  offline.hidden = true;
  screen.append(wordmark(), digits, instruction, where, offline);
  root.replaceChildren(screen);
  return {
    show(code) {
      digits.textContent = formatCode(code);
      screen.classList.add("has-code");
    },
    offline(isOffline) {
      offline.hidden = !isOffline;
      screen.classList.toggle("is-offline", isOffline);
    },
  };
}

/** Two image and two video layers for fades without black, the neutral screen, the « Offline » badge (players.md, rule 10) and the loading note (rule 14). */
export class Stage {
  private readonly images: HTMLImageElement[];
  private readonly videos: HTMLVideoElement[];
  private readonly neutral: HTMLElement;
  private readonly name: HTMLElement;
  private readonly badge: HTMLElement;
  private readonly note: HTMLElement;
  private readonly noteText: HTMLElement;
  private frontImage = 0;
  private frontVideo = 0;

  constructor(root: HTMLElement, offline: string) {
    const stage = element("section", "stage");
    this.images = [0, 1].map(() => {
      const layer = document.createElement("img");
      layer.className = "layer";
      layer.alt = "";
      stage.appendChild(layer);
      return layer;
    });
    this.videos = [0, 1].map(() => {
      const layer = document.createElement("video");
      layer.className = "layer";
      layer.muted = true;
      layer.playsInline = true;
      layer.preload = "auto";
      stage.appendChild(layer);
      return layer;
    });
    this.neutral = element("div", "neutral-screen");
    this.name = element("span", "name");
    this.neutral.append(wordmark(), this.name);
    this.badge = element("span", "offline-badge", offline);
    this.badge.hidden = true;
    this.note = element("div", "status-note");
    this.note.setAttribute("role", "status");
    this.noteText = element("span", "text");
    this.note.append(element("span", "spinner"), this.noteText);
    this.note.hidden = true;
    stage.append(this.neutral, this.badge, this.note);
    root.replaceChildren(stage);
  }

  /** Decodes the image in a hidden layer, then fades it in over the current one. */
  async showImage(source: string): Promise<void> {
    const back = this.images[1 - this.frontImage];
    back.src = source;
    await back.decode();
    this.frontImage = 1 - this.frontImage;
    this.reveal(back);
  }

  /** Loads the video in a hidden layer, starts it without sound from its beginning, then fades it in. */
  async showVideo(source: string): Promise<void> {
    const back = this.videos[1 - this.frontVideo];
    back.muted = true;
    await new Promise<void>((resolve, reject) => {
      const done = () => {
        back.removeEventListener("canplay", ready);
        back.removeEventListener("error", failed);
      };
      const ready = () => {
        done();
        resolve();
      };
      const failed = () => {
        done();
        const error = new Error("The video cannot be played.");
        error.name = "EncodingError";
        reject(error);
      };
      back.addEventListener("canplay", ready);
      back.addEventListener("error", failed);
      if (back.src === source) {
        back.currentTime = 0;
        if (back.readyState >= 3) ready();
      } else {
        back.src = source;
      }
    });
    await back.play();
    this.frontVideo = 1 - this.frontVideo;
    this.reveal(back);
  }

  /** The note at the bottom of the screen: what is loading (with a spinner when `busy`), or nothing. */
  status(text: string | null, busy = true): void {
    this.note.hidden = text === null;
    this.noteText.textContent = text ?? "";
    this.note.classList.toggle("busy", busy);
  }

  /** The text of the note shown now, or null. */
  get statusText(): string | null {
    return this.note.hidden ? null : this.noteText.textContent;
  }

  offline(isOffline: boolean): void {
    this.badge.hidden = !isOffline;
  }

  showNeutral(name: string): void {
    this.name.textContent = name;
    this.neutral.classList.add("visible");
    this.reveal(null);
  }

  /** Shows this layer alone; the videos no longer shown stop. */
  private reveal(layer: HTMLElement | null): void {
    [...this.images, ...this.videos].forEach((other) => {
      if (other !== layer) other.classList.remove("visible");
    });
    if (layer) {
      layer.classList.add("visible");
      this.neutral.classList.remove("visible");
    }
    window.setTimeout(() => {
      this.videos.forEach((video) => {
        if (video !== layer && !video.paused) video.pause();
      });
    }, 800);
  }
}
