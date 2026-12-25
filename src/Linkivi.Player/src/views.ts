// What the device shows: the images and videos and the neutral screen (decisions 6 and 7 of ecrans.md).
import type { News } from "./feed/news.ts";
import type { Forecast } from "./weather/forecast.ts";
import { dress, frameOf, move, type Clip } from "./dress.ts";
import { playClip } from "./clip.ts";
import { framing, motionOf, type Look } from "./look.ts";
import { logoLetters } from "./boot.ts";
import { faded, plainFade, type Transition } from "./transition.ts";
import { mirrorClasses, turnClass } from "./turn.ts";
import { WidgetLayer, type Widget } from "./widgets.ts";
import { fitInto, drawPage, fontsReady } from "./composition/render.ts";
import { fontsOf, type Page } from "./composition/page.ts";
import type { FeedState } from "./composition/rss.ts";
import { drawFeed, type FeedArticle, type FeedShow } from "./feed/render.ts";
import { articleAt, type FeedTexts } from "./feed/when.ts";
import { prepareVideo } from "./prepareVideo.ts";
import { firstPicture, release } from "./video.ts";
import { nativeBridge } from "./native.ts";
import { browserReadsH264, nativeVideo, videoBridge } from "./nativeVideo.ts";
import { drawDocument, type PageSource } from "./document/render.ts";
import type { DocumentShow } from "./document/pages.ts";
import { HtmlLayers } from "./page/layers.ts";
import type { PagePackage } from "./page/document.ts";
import { drawTable, type TableShow } from "./sheet/render.ts";
import { pagesOf, tableRefreshMs, type SheetTable, type SheetTexts } from "./sheet/table.ts";
import { drawWeatherPage, type WeatherPageShow, type WeatherTexts } from "./weather/page.ts";

export function element(tag: string, className: string, text?: string): HTMLElement {
  const node = document.createElement(tag);
  node.className = className;
  if (text !== undefined) {
    node.textContent = text;
  }
  return node;
}

export function wordmark(): HTMLElement {
  const mark = element("span", "wordmark");
  mark.setAttribute("role", "img");
  mark.setAttribute("aria-label", "Linkivi");
  mark.innerHTML = logoLetters;
  return mark;
}

/** A layer got ready after the stage was asked for something else: it stays hidden. */
function overtaken(): Error {
  const error = new Error("Something else was shown meanwhile.");
  error.name = "AbortError";
  return error;
}

/**
 * Two image and two video layers for fades without black, each over its backdrop (a blurred copy or a colour,
 * applications.md, rule 5; players.md, rule 17), the neutral screen, the « Offline » badge (rule 10) and the loading
 * note (rule 14); the whole stage turns for a portrait screen (rule 16).
 */
export class Stage {
  /** Counts what the stage is asked to show: a layer that gets ready late is not shown over what was asked after it. */
  private asked = 0;
  private readonly stage: HTMLElement;
  private readonly images: HTMLImageElement[];
  private readonly videos: HTMLVideoElement[];
  private readonly pages: HTMLElement[];
  /** The pages written by the customer (applications.md, rule 147). */
  readonly html: HtmlLayers;
  private readonly backdrops = new Map<HTMLElement, HTMLElement>();
  private readonly neutral: HTMLElement;
  private readonly name: HTMLElement;
  private readonly hint: HTMLElement;
  private readonly badge: HTMLElement;
  private readonly note: HTMLElement;
  private readonly noteText: HTMLElement;
  private readonly widgets: WidgetLayer;
  private frontImage = 0;
  private frontVideo = 0;
  private frontPage = 0;
  private feedTimer: number | undefined;
  /** Told when the video in front ends its last play. */
  private clipOver: (() => void) | undefined;
  private split: HTMLElement | null = null;
  /** How the layer in front goes out when it came in through black, whatever comes after it (players.md, rule 7 ter). */
  private outThroughBlack: Transition | null = null;

  constructor(root: HTMLElement, offline: string) {
    const stage = element("section", "stage");
    this.stage = stage;
    const layer = <T extends HTMLElement>(tag: string, node = document.createElement(tag) as unknown as T): T => {
      const backdrop = element("div", "backdrop");
      node.className = "layer";
      stage.append(backdrop, node);
      this.backdrops.set(node, backdrop);
      return node;
    };
    this.images = [0, 1].map(() => {
      const image = layer<HTMLImageElement>("img");
      image.alt = "";
      return image;
    });
    const player = videoBridge(nativeBridge(), browserReadsH264);
    this.videos = [0, 1].map(() => {
      const video = layer<HTMLVideoElement>("video", player ? nativeVideo(player) : undefined);
      video.muted = true;
      video.playsInline = true;
      video.preload = "auto";
      playClip(video, () => {
        if (video === this.videos[this.frontVideo]) this.clipOver?.();
      });
      return video;
    });
    this.pages = [0, 1].map(() => {
      const page = element("div", "layer page-layer");
      stage.append(page);
      return page;
    });
    this.neutral = element("div", "neutral-screen");
    this.name = element("span", "name");
    this.hint = element("span", "hint");
    this.hint.hidden = true;
    this.neutral.append(wordmark(), this.name, this.hint);
    this.badge = element("span", "offline-badge", offline);
    this.badge.hidden = true;
    this.note = element("div", "status-note");
    this.note.setAttribute("role", "status");
    this.noteText = element("span", "text");
    this.note.append(element("span", "spinner"), this.noteText);
    this.note.hidden = true;
    stage.append(this.neutral);
    this.html = new HtmlLayers(stage, this.neutral);
    this.widgets = new WidgetLayer(stage);
    stage.append(this.badge, this.note);
    root.replaceChildren(stage);
  }

  /** Decodes the image in a hidden layer, dresses it (framing, backdrop, motion over `seconds`), then brings it in with `transition`. */
  async showImage(source: string, look: Look, seconds: number, transition: Transition): Promise<void> {
    const turn = ++this.asked;
    const back = this.images[1 - this.frontImage];
    back.src = source;
    await back.decode();
    if (turn !== this.asked) throw overtaken();
    dress(back, this.backdrops.get(back)!, look, source);
    move(back, motionOf(look), seconds);
    this.frontImage = 1 - this.frontImage;
    this.reveal(back, transition);
  }

  /**
   * Draws a composition (compositions.md, rule 27; ADR 0022) in a hidden layer with the engine of the composer, its media from
   * `sources` (kept files), once its fonts are there; then fades it in.
   */
  async showComposition(
    page: Page,
    sources: ReadonlyMap<string, string>,
    feeds: ReadonlyMap<string, FeedState> = new Map(),
    texts?: FeedTexts,
    weather?: { forecasts: ReadonlyMap<string, Forecast | null>; zone: string | undefined },
  ): Promise<void> {
    window.clearInterval(this.feedTimer);
    const turn = ++this.asked;
    const back = this.pages[1 - this.frontPage];
    await fontsReady(fontsOf(page));
    if (turn !== this.asked) throw overtaken();
    const empty: FeedState = { status: "empty", title: "", articles: [] };
    const drawn = drawPage(page, {
      source: (_media, src) => (src ? sources.get(src) ?? null : null),
      feed: (el) => (el.feed ? feeds.get(el.feed) ?? empty : empty),
      ...(texts ? { texts } : {}),
      weather: (el) => (el.weather ? weather?.forecasts.get(el.weather) ?? null : null),
      zone: weather?.zone,
      lang: document.documentElement.lang,
    });
    back.replaceChildren(drawn);
    fitInto(drawn, page, back.clientWidth || window.innerWidth, back.clientHeight || window.innerHeight, true);
    await Promise.all([...drawn.querySelectorAll("img")].map((image) => image.decode().catch(() => undefined)));
    if (turn !== this.asked) throw overtaken();
    this.frontPage = 1 - this.frontPage;
    this.reveal(back);
  }

  /**
   * Draws the articles of a feed (applications.md, rules 53 and 54) in a hidden layer, fades it in, then moves to the next article every
   * `show.secondsPerArticle`; `source` gives the kept picture of an article.
   */
  showFeed(show: FeedShow, title: string, articles: readonly FeedArticle[], source: (article: FeedArticle) => string | null, texts: FeedTexts): void {
    this.asked++;
    const back = this.pages[1 - this.frontPage];
    const started = Date.now();
    const draw = () => {
      const width = back.clientWidth || window.innerWidth;
      const height = back.clientHeight || window.innerHeight;
      const index = articleAt(Date.now() - started, show.secondsPerArticle, articles.length);
      back.replaceChildren(drawFeed({ show, title, articles, index, source, texts, lang: document.documentElement.lang, now: new Date(), portrait: height > width }, width));
    };
    draw();
    this.frontPage = 1 - this.frontPage;
    this.reveal(back);
    window.clearInterval(this.feedTimer);
    if (articles.length > 1) this.feedTimer = window.setInterval(draw, show.secondsPerArticle * 1000);
  }

  /**
   * Draws the weather of a place (applications.md, rules 72 to 75) in a hidden layer and fades it in, then draws it again every minute so
   * that the hour follows; returns false when the forecast holds no current hour.
   */
  showWeather(show: WeatherPageShow, forecast: Forecast, zone: string | undefined, texts: WeatherTexts): boolean {
    this.asked++;
    const back = this.pages[1 - this.frontPage];
    const draw = () => {
      const width = back.clientWidth || window.innerWidth;
      const height = back.clientHeight || window.innerHeight;
      const page = drawWeatherPage({ show, forecast, now: new Date(), zone, lang: document.documentElement.lang, texts, portrait: height > width }, width);
      if (page) back.replaceChildren(page);
      return !!page;
    };
    if (!draw()) return false;
    this.frontPage = 1 - this.frontPage;
    this.reveal(back);
    window.clearInterval(this.feedTimer);
    this.feedTimer = window.setInterval(draw, 60_000);
    return true;
  }

  /**
   * Draws a table (applications.md, rule 128) in a hidden layer, fades it in, then moves to the next page every `show.secondsPerPage`, from
   * `elapsed` ms after its start; `latest` gives the values again meanwhile, so that a table alone on its screen follows its sheet.
   */
  showTable(show: TableShow, first: SheetTable, elapsed: number, zone: string | undefined, texts: SheetTexts, latest: () => Promise<SheetTable | null>): void {
    this.asked++;
    const back = this.pages[1 - this.frontPage];
    const started = Date.now() - elapsed;
    let table = first;
    let drawn = "";
    let askedAt = Date.now();
    const draw = () => {
      const pages = pagesOf(table.rows.length, show.header, show.rowsPerPage);
      const page = articleAt(Date.now() - started, show.secondsPerPage, pages);
      const now = `${page} ${table.readAt}`;
      if (now === drawn) return;
      drawn = now;
      drawTable(back, { show, table, page, texts, lang: document.documentElement.lang, zone, now: new Date() });
    };
    draw();
    this.frontPage = 1 - this.frontPage;
    this.reveal(back);
    window.clearInterval(this.feedTimer);
    const timer = window.setInterval(() => {
      draw();
      if (Date.now() - askedAt < tableRefreshMs) return;
      askedAt = Date.now();
      void latest().then((next) => {
        // The number of pages stays the one the loop counted on: more or fewer come with the next turn.
        const pages = (rows: SheetTable["rows"]) => pagesOf(rows.length, show.header, show.rowsPerPage);
        if (next && timer === this.feedTimer && pages(next.rows) === pages(table.rows)) table = next;
      });
    }, 1000);
    this.feedTimer = timer;
  }

  /**
   * Draws a document (applications.md, rule 129) in a hidden layer, fades it in once its first pages are there, then moves it until its end,
   * from `elapsed` ms after its start.
   */
  async showDocument(show: DocumentShow, totalMs: number, elapsed: number, source: PageSource): Promise<void> {
    const turn = ++this.asked;
    const back = this.pages[1 - this.frontPage];
    if (!(await drawDocument(back, { show, totalMs, elapsedMs: elapsed, source, wanted: () => turn === this.asked }))) throw overtaken();
    this.frontPage = 1 - this.frontPage;
    this.reveal(back);
  }

  /** Brings in a page of the customer once it is drawn (applications.md, rule 147); the same page, kept on, stays as it is. */
  async showHtml(url: string, options: { reload: boolean; muted: boolean }, read: () => Promise<PagePackage>, transition: Transition, onBlocked: () => void): Promise<void> {
    const turn = ++this.asked;
    const layer = await this.html.ready(url, options, read, onBlocked);
    if (turn !== this.asked) throw overtaken();
    if (!layer.classList.contains("visible")) this.reveal(layer, transition);
  }

  /**
   * Splits the stage in parts for a scene (scenes.md, rule 15): side by side, or one above the other with `rows`, each its share of
   * `weights`, separated by a thin dark line; a band of the widgets shortens them all. Returns where each part draws; null weights end the split.
   */
  parts(weights: readonly number[] | null, rows = false): HTMLElement[] {
    this.split?.remove();
    this.split = null;
    if (!weights) return [];
    const black = this.outThroughBlack !== null;
    this.reveal(null);
    this.neutral.classList.remove("visible");
    this.stage.classList.remove("asleep");
    const split = element("div", `layer parts visible${rows ? " rows" : ""}`);
    const parts = weights.map((weight) => {
      const part = element("div", "part");
      part.style.flex = String(weight);
      return part;
    });
    split.append(...parts);
    this.stage.insertBefore(split, this.neutral);
    if (black) {
      split.style.opacity = "0";
      void split.offsetWidth;
      split.style.opacity = "";
    }
    this.split = split;
    return parts;
  }

  /** The widgets over everything the screen shows, at the company's time (players.md, rule 19); hidden in standby. */
  lay(widgets: readonly Widget[] | null | undefined, zone: string | null | undefined, news?: (url: string) => Promise<News | null>, forecast?: (url: string) => Promise<Forecast | null>, units?: string): void {
    this.widgets.show(widgets, zone, news, forecast, units);
  }

  /**
   * Turns the stage a quarter turn for a portrait screen (0, 90 or 270 degrees, clockwise); the style sheet turns it only while the window is landscape.
   * Then flips it left to right or top to bottom when the screen asks for it (players.md, rule 16 bis).
   */
  turn(rotation: number | undefined, mirrorX?: boolean | null, mirrorY?: boolean | null): void {
    this.stage.classList.remove("turn-90", "turn-270", "mirror-x", "mirror-y");
    const name = turnClass(rotation);
    if (name) this.stage.classList.add(name);
    this.stage.classList.add(...mirrorClasses(mirrorX, mirrorY));
  }

  /**
   * Loads the video in a hidden layer from the start of its clip, with its sound when it has some and the device lets
   * it (otherwise without), dresses it, then fades it in; the clip plays as many times as chosen, then stays on its last picture (rules 4 and 7).
   * Through black, what is shown goes out first (players.md, rule 7 ter).
   */
  async showVideo(source: string, clip: Clip, look: Look, transition: Transition): Promise<void> {
    const turn = ++this.asked;
    const black = transition.mode === "fade-black" ? transition : this.outThroughBlack;
    if (black) {
      await this.goOut(black);
      if (turn !== this.asked) throw overtaken();
    }
    const back = this.videos[1 - this.frontVideo];
    back.dataset.start = String(clip.start);
    back.dataset.end = clip.end === null ? "" : String(clip.end);
    // A later call may load the same layer meanwhile (a synchronized zone asks again at each share of the lap): only the call that loads
    // the layer last may empty it.
    const mine = String(turn);
    back.dataset.loading = mine;
    const own = () => back.dataset.loading === mine;
    try {
      // The video in front is emptied when the one in the back never gets ready: a Raspberry Pi may not decode two videos at once.
      await prepareVideo(back, source, clip, () => release(this.videos[this.frontVideo]));
      if (black) await firstPicture(back);
    } catch (error) {
      if (own()) {
        delete back.dataset.loading;
        release(back);
      }
      throw error;
    }
    if (!own()) throw overtaken();
    delete back.dataset.loading;
    if (turn !== this.asked) {
      release(back);
      throw overtaken();
    }
    dress(back, this.backdrops.get(back)!, look, framing(look).blur ? frameOf(back) : null);
    this.frontVideo = 1 - this.frontVideo;
    this.reveal(back, transition);
    // A video of a single picture keeps the second of its content, instead of coming back without pause.
    this.clipOver = back.duration - clip.start >= 1 ? clip.over : undefined;
  }

  /** The note at the bottom of the screen: what is loading (with a spinner when `busy`), or nothing. */
  status(text: string | null, busy = true): void {
    this.note.hidden = text === null;
    this.noteText.textContent = text ?? "";
    this.note.classList.toggle("busy", busy);
  }

  /** The same note in other words: the screen changed language (players.md, rule 13). */
  retext(text: string): void {
    this.noteText.textContent = text;
  }

  /** The text of the note shown now, or null. */
  get statusText(): string | null {
    return this.note.hidden ? null : this.noteText.textContent;
  }

  /** The words of the « Offline » badge, in the screen's language (players.md, rule 13). */
  offlineText(text: string): void {
    this.badge.textContent = text;
  }

  offline(isOffline: boolean): void {
    this.badge.hidden = !isOffline;
  }

  /** The screen of a suspended organization (facturation.md, rule 4): « Compte suspendu » in place of the content. */
  showSuspended(title: string, hint: string): void {
    this.showNeutral(title);
    this.neutral.classList.add("suspended");
    this.hint.textContent = hint;
    this.hint.hidden = false;
  }

  showNeutral(name: string): void {
    this.asked++;
    this.parts(null);
    this.stage.classList.remove("asleep");
    this.name.textContent = name;
    this.neutral.classList.remove("suspended");
    this.hint.hidden = true;
    this.neutral.classList.add("visible");
    this.reveal(null);
  }

  /** What it shows no longer moves on: the stage of a part that ends. */
  rest(): void {
    window.clearInterval(this.feedTimer);
    this.html.dispose();
  }

  /** Standby (ecrans.md, rule 44): black, no note, the videos stop. */
  blank(): void {
    this.asked++;
    this.parts(null);
    this.neutral.classList.remove("visible");
    this.stage.classList.add("asleep");
    this.reveal(null);
  }

  /**
   * First half of a transition through black: what is shown goes out while nothing else is asked of the device, then the videos give
   * back their decoder, so that the next one gets ready in the black (players.md, rule 7 ter).
   */
  private async goOut({ mode, milliseconds }: Transition): Promise<void> {
    this.clipOver = undefined;
    this.stage.dataset.transition = mode;
    this.stage.style.setProperty("--transition", `${milliseconds}ms`);
    const leaving = [...this.stage.querySelectorAll<HTMLElement>(":scope > .layer.visible:not(.parts), :scope > .backdrop.visible")];
    leaving.forEach((layer) => layer.classList.remove("visible"));
    await faded(leaving, milliseconds / 2);
    this.videos.forEach((video) => {
      if (!video.classList.contains("visible") && !video.dataset.loading) release(video);
    });
  }

  /**
   * Shows this layer alone, with its backdrop; the videos no longer shown stop. `transition` is how it comes in (applications.md,
   * rule 39): « fade » (the default), « fade-black » (the old one goes out before the new one comes in), « none », or « slide »
   * (the new one pushes the old one to the left), in `milliseconds` (rule 39 bis). What came in through black goes out through it too,
   * whatever the new one asks: the last video of a slideshow.
   */
  private reveal(layer: HTMLElement | null, transition: Transition = plainFade): void {
    const { mode, milliseconds } = this.outThroughBlack ?? transition;
    this.outThroughBlack = layer && transition.mode === "fade-black" ? transition : null;
    // Whatever was moving on its own stops drawing in a layer that may show something else; the one that comes in starts its own after.
    window.clearInterval(this.feedTimer);
    this.clipOver = undefined;
    const layers = [...this.images, ...this.videos, ...this.pages, ...this.html.layers];
    this.stage.dataset.transition = mode;
    this.stage.style.setProperty("--transition", `${milliseconds}ms`);
    const leaving = layers.filter((other) => other !== layer && other.classList.contains("visible"));
    this.stage.toggleAttribute("data-leaving", leaving.length > 0);
    if (layer && mode === "slide") {
      layer.style.transition = "none";
      layer.style.translate = "100% 0";
      void layer.offsetWidth;
      layer.style.transition = "";
      layer.style.translate = "0 0";
      leaving.forEach((other) => (other.style.translate = "-100% 0"));
    }
    layers.forEach((other) => {
      if (other !== layer) other.classList.remove("visible");
    });
    this.backdrops.forEach((backdrop, owner) => backdrop.classList.toggle("visible", owner === layer && backdrop.dataset.kind !== "none"));
    if (layer) {
      this.stage.classList.remove("asleep");
      layer.classList.add("visible");
      this.neutral.classList.remove("visible");
    }
    window.setTimeout(() => {
      layers.forEach((other) => {
        if (other !== layer) other.style.translate = "";
      });
      this.videos.forEach((video) => {
        if (video !== layer && !video.classList.contains("visible") && !video.dataset.loading) release(video);
      });
      this.pages.forEach((page) => {
        if (page !== layer && !page.classList.contains("visible")) page.replaceChildren();
      });
      this.html.tidy();
    }, Math.max(800, milliseconds));
  }
}
