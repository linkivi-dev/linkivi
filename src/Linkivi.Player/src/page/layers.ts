// The pages of the customer on the stage of a screen (applications.md, rules 147 and 149), each in its own layer.
import { runs } from "./blocked.ts";
import { buildPage, type PagePackage } from "./document.ts";
import { pageFonts } from "./fonts.ts";
import { PageFrame } from "./frame.ts";

interface Shown {
  url: string;
  layer: HTMLElement;
  frame: PageFrame;
  /** Goes on while the other contents are shown, « Recharger la page à chaque passage » being off. */
  stays: boolean;
  waiting: boolean;
}

export class HtmlLayers {
  private readonly stage: HTMLElement;
  private readonly before: HTMLElement;
  private shown: Shown[] = [];
  private closed = false;

  constructor(stage: HTMLElement, before: HTMLElement) {
    this.stage = stage;
    this.before = before;
  }

  get layers(): HTMLElement[] {
    return this.shown.map((shown) => shown.layer);
  }

  /** The layer of the page, hidden, once it is drawn; the one that goes on when there is one. */
  async ready(url: string, { reload, muted }: { reload: boolean; muted: boolean }, read: () => Promise<PagePackage>, onBlocked: () => void): Promise<HTMLElement> {
    const known = reload ? undefined : this.shown.find((shown) => shown.url === url && shown.stays && !shown.frame.blocked && !shown.waiting);
    if (known) return known.layer;
    const text = buildPage(await read(), { fonts: await pageFonts(), muted }).text;
    if (this.closed) throw new Error("The part of the scene has ended.");
    const layer = document.createElement("div");
    layer.className = "layer html-layer";
    this.stage.insertBefore(layer, this.before);
    const shown = { url, layer, stays: !reload, waiting: true, frame: new PageFrame(layer, text, { onBlocked: () => layer.classList.contains("visible") && onBlocked() }) };
    this.shown.push(shown);
    runs(url, true);
    try {
      await shown.frame.ready;
      return layer;
    } catch (error) {
      this.drop(shown);
      throw error;
    } finally {
      shown.waiting = false;
    }
  }

  /** The hidden pages leave the memory, except those that go on. */
  tidy(): void {
    this.shown.filter((s) => !s.waiting && !s.layer.classList.contains("visible") && (!s.stays || s.frame.blocked)).forEach((s) => this.drop(s));
  }

  /** Only the pages the new loop has may go on. */
  only(urls: readonly string[]): void {
    this.shown.forEach((shown) => (shown.stays &&= urls.includes(shown.url)));
    this.tidy();
  }

  /** Whether the page told by this address does not answer any more. */
  isBlocked(url: string): boolean {
    return this.shown.some((shown) => shown.url === url && shown.frame.blocked);
  }

  /** The part of a scene ends: its pages stop with it, those on their way too. */
  dispose(): void {
    this.closed = true;
    [...this.shown].forEach((shown) => this.drop(shown));
  }

  private drop(shown: Shown): void {
    if (!this.shown.some((other) => other.layer === shown.layer)) return;
    runs(shown.url, false);
    shown.frame.dispose();
    shown.layer.remove();
    this.shown = this.shown.filter((other) => other.layer !== shown.layer);
  }
}
