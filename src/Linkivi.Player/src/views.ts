// What the device shows besides the images: the code screen and the neutral screen (decisions 6 and 7 of ecrans.md).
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

/** Two image layers for fades without black, the neutral screen and the « Offline » badge (players.md, rule 10). */
export class Stage {
  private readonly layers: HTMLImageElement[];
  private readonly neutral: HTMLElement;
  private readonly name: HTMLElement;
  private readonly badge: HTMLElement;
  private front = 0;

  constructor(root: HTMLElement, offline: string) {
    const stage = element("section", "stage");
    this.layers = [0, 1].map(() => {
      const layer = document.createElement("img");
      layer.className = "layer";
      layer.alt = "";
      stage.appendChild(layer);
      return layer;
    });
    this.neutral = element("div", "neutral-screen");
    this.name = element("span", "name");
    this.neutral.append(wordmark(), this.name);
    this.badge = element("span", "offline-badge", offline);
    this.badge.hidden = true;
    stage.append(this.neutral, this.badge);
    root.replaceChildren(stage);
  }

  /** Decodes the image in the hidden layer, then fades it in over the current one. */
  async showImage(source: string): Promise<void> {
    const back = this.layers[1 - this.front];
    back.src = source;
    await back.decode();
    back.classList.add("visible");
    this.layers[this.front].classList.remove("visible");
    this.front = 1 - this.front;
    this.neutral.classList.remove("visible");
  }

  offline(isOffline: boolean): void {
    this.badge.hidden = !isOffline;
  }

  showNeutral(name: string): void {
    this.name.textContent = name;
    this.neutral.classList.add("visible");
    this.layers.forEach((layer) => layer.classList.remove("visible"));
  }
}
