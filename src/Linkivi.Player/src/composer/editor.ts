// What every part of the composer shares: the data it opened with, the store, what the panels show, and a few common actions.
import { isLink, type Element, type Page } from "../composition/page.ts";
import type { FeedState } from "../composition/rss.ts";
import type { DrawOptions } from "../composition/render.ts";
import { readFeed, type FeedRead } from "./feeds.ts";
import { h, t } from "./dom.ts";
import type { MediaItem } from "./factory.ts";
import { Store } from "./state.ts";
import type { Topic } from "./templates.ts";
import type { Forecast } from "../weather/forecast.ts";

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
  /** The Flux RSS application is installed: the « Dynamique » tab and its element exist (applications.md, rule 17 bis). */
  rss: boolean;
  /** The Météo application is installed and on: its element is offered in « Dynamique » (compositions.md, rule 11 quater). */
  weather?: boolean;
  /** The company's time zone (IANA), for the weather and the countdowns. */
  zone?: string | null;
  /** The format a new one starts at, for a part of a scene (compositions.md, rule 2 bis); null: from the screens of the list. */
  size: { w: number; h: number } | null;
  /** A copy of a composition at the format of a part: the page is the original's, resized, saved at once (rule 2 quater). */
  copy: boolean;
  /** The scene and part (from 0) it is made for, or the composition it replaces in its list (rules 2 ter and 2 quater). */
  sceneId: string | null;
  part: number | null;
  replaces: string | null;
  /** The part shows the new composition all the time, in place of its media (scenes.md, rule 7 bis). */
  fixedPart: boolean;
  /** Made inside a folder of the Compositions page: it goes in it (interface.md, rule 21). */
  folder: string | null;
}

export type Panel = "templates" | "text" | "media" | "elements" | "dynamic";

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
  /** What the server said of each feed address of the page. */
  private readonly feeds = new Map<string, FeedRead | "loading">();
  /** The forecast of each point of the page's weather elements, as the server gave it (null: none). */
  private readonly forecasts = new Map<string, Forecast | null | "loading">();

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

  /** How the composer draws the page: library files, nothing moves, the feeds as the server read them. */
  get drawing(): DrawOptions {
    return { source: this.source, still: true, feed: this.feedOf, weather: this.weatherOf, zone: this.boot.zone ?? undefined, texts: { CountdownUnits: t("CountdownUnits"), FeedNow: t("FeedNow"), FeedMinutes: t("FeedMinutes"), FeedHours: t("FeedHours"), FeedYesterday: t("FeedYesterday"), FeedToCheck: t("FeedToCheck") }, lang: document.documentElement.lang };
  }

  /** The page as the screen shows it: videos play, articles turn, a feed to check leaves its element empty. */
  get preview(): DrawOptions {
    const drawing = this.drawing;
    return { ...drawing, still: false, feed: (el) => {
      const state = this.feedOf(el);
      return state.status === "wrong" ? { ...state, status: "empty" } : state;
    } };
  }

  /** The articles of a Flux RSS element as the composer shows them; asks the server the first time an address is seen. */
  readonly feedOf = (el: Element): FeedState => {
    const address = (el.url ?? "").trim();
    if (!isLink(address)) return { status: "wrong", title: "", articles: [] };
    const known = this.feeds.get(address);
    if (known === undefined) {
      void this.readFeed(address, false);
      return { status: "loading", title: "", articles: [] };
    }
    if (known === "loading") return { status: "loading", title: "", articles: [] };
    return known.status === "found" ? { status: "found", title: known.title, articles: known.articles } : { status: "wrong", title: "", articles: [] };
  };

  /** The forecast of a Météo element's place; undefined until it is known, or when there is none (the element shows its mark). */
  readonly weatherOf = (el: Element): Forecast | undefined => {
    if (el.lat == null || el.lon == null) return undefined;
    const key = `${el.lat},${el.lon}`;
    const known = this.forecasts.get(key);
    if (known === undefined) {
      this.forecasts.set(key, "loading");
      const query = new URLSearchParams({ lat: String(el.lat), lon: String(el.lon), tz: this.boot.zone ?? "UTC" });
      void fetch(`/weather/forecast?${query}`, { credentials: "same-origin" })
        .then((response) => (response.ok ? (response.json() as Promise<Forecast>) : null))
        .catch(() => null)
        .then((forecast) => {
          this.forecasts.set(key, forecast);
          this.store.emit("feed");
        });
      return undefined;
    }
    return known === "loading" || known === null ? undefined : known;
  };

  /** What the server last said of the address; undefined while it is read. */
  feedRead(address: string): FeedRead | undefined {
    const known = this.feeds.get(address.trim());
    return known === "loading" ? undefined : known;
  }

  /** Reads the feed (again with « Vérifier »), then draws the page again. */
  async readFeed(address: string, check: boolean): Promise<void> {
    this.feeds.set(address, "loading");
    if (check) this.store.emit("feed");
    this.feeds.set(address, await readFeed(address, check));
    this.store.emit("feed");
  }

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
  /** A message that goes away; with a link, it stays longer. */
  toast(message: string, more?: { linkText: string | null; link: string | null } | null): void {
    document.querySelector(".ce-toast")?.remove();
    const node = h("div", { class: "ce-toast", role: "status" }, message);
    if (more?.link) node.append(" ", h("a", { href: more.link }, more.linkText ?? ""));
    document.body.append(node);
    window.clearTimeout(this.toastTimer);
    this.toastTimer = window.setTimeout(() => node.remove(), more ? 12000 : 4000);
  }
}
