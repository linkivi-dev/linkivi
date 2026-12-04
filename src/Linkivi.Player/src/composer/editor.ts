// What every part of the composer shares: the data it opened with, the store, what the panels show, and a few common actions.
import type { Element, Page } from "../composition/page.ts";
import { h, t } from "./dom.ts";
import type { MediaItem } from "./factory.ts";
import { Store } from "./state.ts";
import type { Topic } from "./templates.ts";

export interface SavedTemplate {
  id: string;
  name: string;
  doc: Page;
}

/** The JSON the page of the composer writes in #composer-data (CompositionPage.razor). */
export interface Boot {
  /** The composition, null for a new one (created at its first save). */
  id: string | null;
  version: number;
  name: string;
  /** The list it was opened from: back there, and a new composition joins it at `at`; null from the Compositions page. */
  playlistId: string | null;
  /** Where « ← » and « Terminé » go, and the words of the back button. */
  back: string;
  backLabel: string;
  /** The lists that use it, by name (compositions.md, rule 1 sexies). */
  usedIn: string[];
  doc: Page | null;
  portrait: boolean;
  at: number | null;
  sprite: string;
  media: MediaItem[];
  templates: SavedTemplate[];
}

export type Panel = "templates" | "text" | "media" | "elements";

export interface Ui {
  panel: Panel | null;
  side: "settings" | "layers";
  /** Page pixels to screen pixels; null: the page fits the space. */
  zoom: number | null;
  /** The scale used now, set by the canvas. */
  scale: number;
  mediaKind: "image" | "video";
  mediaSearch: string;
  topic: Topic | "all" | "mine";
  iconSearch: string;
  /** The element whose media « Remplacer » changes, or « bg » for the background; null when the Médias tab adds. */
  replacing: string | null;
  editing: string | null;
}

/** An element put over another goes just below it (texts added one after the other stack up), or aside when there is no room. */
export function cascade(el: Element, page: Page): Element {
  const unit = Math.min(page.w, page.h) / 1080;
  let { x, y } = el;
  for (let n = 0; n < 20; n++) {
    const cx = x + el.w / 2;
    const cy = y + el.h / 2;
    const under = page.els.find((o) => !o.hidden && cx >= o.x && cx <= o.x + o.w && cy >= o.y && cy <= o.y + o.h);
    if (!under) break;
    const below = under.y + under.h + Math.round(24 * unit);
    if (below + el.h <= page.h) {
      y = below;
      x = under.type === el.type ? under.x : x;
    } else {
      x = Math.min(page.w - el.w, x + Math.round(40 * unit));
      y = Math.max(0, Math.min(page.h - el.h, y + Math.round(40 * unit)));
      break;
    }
  }
  return { ...el, x: Math.round(x * 100) / 100, y: Math.round(y * 100) / 100 };
}

export class Editor {
  readonly store: Store;
  readonly ui: Ui = { panel: "text", side: "settings", zoom: null, scale: 1, mediaKind: "image", mediaSearch: "", topic: "all", iconSearch: "", replacing: null, editing: null };
  readonly media: MediaItem[];
  readonly mine: SavedTemplate[];
  name: string;
  /** The page as the composer opened it, for « Revenir à l'ouverture ». */
  readonly opened: string;
  /** What the left rail is dragging onto the page, made when it lands. */
  dragging: (() => Element) | null = null;
  /** Starts writing a text on the page; set by the gestures. */
  write: (id: string) => void = () => undefined;
  private toastTimer = 0;

  readonly boot: Boot;

  constructor(boot: Boot, page: Page) {
    this.boot = boot;
    this.store = new Store(page);
    this.media = boot.media;
    this.mine = boot.templates;
    this.name = boot.name;
    this.opened = JSON.stringify(page);
  }

  get page(): Page {
    return this.store.page;
  }

  /** The address of a media of the page for the composer: the library's file. */
  readonly source = (media: string | null | undefined, src: string | undefined): string | null => (media ? `/media/${media}` : src ?? null);

  mediaNamed(id: string | null | undefined): MediaItem | undefined {
    return this.media.find((m) => m.id === id);
  }

  /** Adds an element and chooses it; a full page says so (rule 24). */
  add(el: Element): void {
    if (!this.store.add(cascade(el, this.page))) this.toast(t("Full"));
  }

  view(change: Partial<Ui>): void {
    Object.assign(this.ui, change);
    this.store.emit("view");
  }

  /** A short message at the top, gone after a few seconds. */
  toast(message: string): void {
    document.querySelector(".ce-toast")?.remove();
    const node = h("div", { class: "ce-toast", role: "status" }, message);
    document.body.append(node);
    window.clearTimeout(this.toastTimer);
    this.toastTimer = window.setTimeout(() => node.remove(), 4000);
  }
}
