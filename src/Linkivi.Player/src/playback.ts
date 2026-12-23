// The loop of images and videos of the published playlist (players.md, rules 7, 8 and 12); kept files first (rule 10);
// a content out of its period is skipped (applications.md, rule 8).
import { download, type PlayerState } from "./api.ts";
import type { Texts } from "./config.ts";
import { failedLately, localDay, retryFailedMs, skipped } from "./look.ts";
import { Lap } from "./lap.ts";
import { dropOldFeedImages, kept } from "./store.ts";
import { keptByShell, nativeBridge, uniqueFiles } from "./native.ts";
import { Unplayable } from "./video.ts";
import { Stage } from "./views.ts";
import { feedsOfPage, sourcesOf, weathersOfPage, type Page } from "./composition/page.ts";
import type { FeedState } from "./composition/rss.ts";
import { newsOf } from "./feed/news.ts";
import { momentAt } from "./sync.ts";
import { transitionOf } from "./transition.ts";
import type { FeedArticle } from "./feed/render.ts";
import { firstPages } from "./document/pages.ts";
import { pagesOf, tableOf } from "./sheet/table.ts";
import { forecastOf, type Forecast } from "./weather/forecast.ts";

/**
 * A feed without any article, a weather without the current hour or a table without any row: its content is skipped, without counting as broken (applications.md,
 * rules 52, 75 and 128).
 */
class NoArticle extends Error {}

/** A content that got ready after the loop moved on (its file came too late): it is not shown over the one that came after it. */
class TooLate extends Error {}


/** How long a content may take to show (download included) before it is skipped, then tried again a minute later (players.md, rule 12). */
const showingTimeoutMs = 3 * 60_000;

/** The content shown, or an error once it took too long: a content that never shows must not stop the loop. */
function watched<T>(showing: Promise<T>): Promise<T> {
  let timer = 0;
  const late = new Promise<never>((_, reject) => {
    timer = window.setTimeout(() => reject(new Error("The content took too long to show.")), showingTimeoutMs);
  });
  return Promise.race([showing, late]).finally(() => window.clearTimeout(timer));
}

export class Playback {
  private readonly stage: Stage;
  private readonly token: string;
  private readonly texts: Texts;
  private readonly onShown: (revision: string) => void;
  private readonly onError: (error: unknown) => void;
  /** The server's time, in ms since 1970 (ADR 0026). */
  private readonly clock: () => number;
  private generation = 0;
  /** The content asked last; one asked before that is no longer shown once ready. */
  private showing = 0;
  private timer: number | undefined;
  /** Moves on to the next content, while one is shown outside a synchronized zone; null otherwise. */
  private next: (() => void) | null = null;
  private sources = new Map<string, string>();
  /** The parts of a scene played as a content (scenes.md, rule 18), each with its own loop; empty otherwise. */
  private scene: Playback[] = [];
  private sceneShown: unknown = null;
  /** The company's time zone, for the date and the hours of the weather. */
  private zone: string | undefined;

  constructor(
    stage: Stage,
    token: string,
    texts: Texts,
    onShown: (revision: string) => void,
    onError: (error: unknown) => void,
    clock: () => number = Date.now,
  ) {
    this.clock = clock;
    this.stage = stage;
    this.token = token;
    this.texts = texts;
    this.onShown = onShown;
    this.onError = onError;
  }

  /** Starts the new state; the current image stays until the first new one is ready. */
  play(state: PlayerState): void {
    const generation = ++this.generation;
    this.next = null;
    this.zone = state.timeZone ?? undefined;
    window.clearTimeout(this.timer);
    this.stage.turn(state.rotation, state.mirrorX, state.mirrorY);
    const previous = this.sources;
    this.sources = new Map();
    let first = true;
    const shown = () => {
      if (first) {
        first = false;
        previous.forEach((source) => {
          if (source.startsWith("blob:")) URL.revokeObjectURL(source);
        });
        this.onShown(state.revision);
      }
    };
    if (state.suspended) {
      this.stage.showSuspended(this.texts.Suspended, this.texts.SuspendedHint);
      shown();
      return;
    }
    if (state.sync) {
      this.playInStep(state, generation, shown);
      return;
    }
    const failed = new Map<number, number>();
    let empty = 0;
    const count = state.images.length;
    const lap = new Lap(state.images);
    const after = () => lap.next(skipped(state.images, failedLately(failed, Date.now()), localDay(new Date())));
    const neutral = () => {
      this.stage.showNeutral(state.name);
      shown();
      this.timer = window.setTimeout(() => {
        const next = after();
        if (next !== null) void show(next);
        else neutral();
      }, retryFailedMs);
    };
    const show = async (index: number): Promise<void> => {
      if (generation !== this.generation) {
        return;
      }
      let seconds = state.images[index].durationSeconds;
      try {
        seconds = (await this.present(state, index, null)) ?? seconds;
        this.loaded();
        failed.delete(index);
        empty = 0;
      } catch (error) {
        this.loaded();
        if (generation !== this.generation) {
          return;
        }
        if (error instanceof NoArticle) {
          const next = ++empty < count ? after() : null;
          return next === null ? neutral() : show(next);
        }
        this.report(error);
        failed.set(index, Date.now());
        const next = after();
        return next === null ? neutral() : show(next);
      }
      if (generation !== this.generation) {
        return;
      }
      shown();
      this.next = () => {
        this.next = null;
        window.clearTimeout(this.timer);
        const next = after();
        if (next !== null) void show(next);
        else neutral();
      };
      this.timer = window.setTimeout(this.next, seconds * 1000);
    };
    const start = count === 0 ? null : after();
    if (start === null) {
      neutral();
    } else {
      void show(start);
    }
  }

  /**
   * The loop of a synchronized zone (players.md, rules 28 to 30): each entry is shown in its share of the lap counted on the server's
   * clock, joined where it stands; an entry that fails keeps its share, the previous picture staying meanwhile.
   */
  private playInStep(state: PlayerState, generation: number, shown: () => void): void {
    const tick = async (): Promise<void> => {
      if (generation !== this.generation) {
        return;
      }
      const now = this.clock();
      const moment = momentAt(state.images, skipped(state.images, new Set(), localDay(new Date(now))), now);
      if (moment === null) {
        this.stage.showNeutral(state.name);
        shown();
        this.timer = window.setTimeout(() => void tick(), 60_000);
        return;
      }
      // A file that never gets ready (a stalled video) must not stop the loop: the next entry comes at its time anyway.
      const due = new Promise<void>((done) => window.setTimeout(done, Math.max(0, moment.endsAt - this.clock())));
      try {
        await Promise.race([this.present(state, moment.index, now - moment.elapsedMs), due]);
      } catch (error) {
        if (!(error instanceof NoArticle)) this.report(error);
      }
      this.loaded();
      if (generation !== this.generation) {
        return;
      }
      shown();
      const next = momentAt(state.images, skipped(state.images, new Set(), localDay(new Date(moment.endsAt))), moment.endsAt);
      if (next !== null) this.prefetch(state.images[next.index]);
      this.timer = window.setTimeout(() => void tick(), Math.max(0, moment.endsAt - this.clock()));
    };
    void tick();
  }

  /**
   * Shows one entry; in a synchronized zone, the entry began at `since` (ms, on the clock) and a video joins where it stands
   * once it is ready (players.md, rule 28); a feed or a table returns how long it lasts.
   */
  private async present(state: PlayerState, index: number, since: number | null): Promise<number | undefined> {
    const item = state.images[index];
    if (item.scene) {
      this.showScene(state, item.scene);
      return undefined;
    }
    const ticket = ++this.showing;
    const shown = await watched(this.presentOne(item, since, ticket));
    this.endScene();
    return shown;
  }

  /** Throws when another content began since this one: the loop gave up waiting for it. */
  private onTime(ticket: number): void {
    if (ticket !== this.showing) throw new TooLate();
  }

  private async presentOne(item: PlayerState["images"][number], since: number | null, ticket: number): Promise<number | undefined> {
    if (item.feed) {
      return this.showFeed(item.feed, ticket);
    }
    if (item.weather) {
      const forecast = await forecastOf(this.token, item.weather.url);
      this.onTime(ticket);
      if (!forecast || !this.stage.showWeather(item.weather, forecast, this.zone, this.texts)) throw new NoArticle();
      return undefined;
    }
    if (item.table) {
      return this.showTable(item.table, since, ticket);
    }
    if (item.document) {
      for (const page of firstPages(item.document)) await this.source(page.url);
      this.onTime(ticket);
      const elapsed = since === null ? 0 : this.clock() - since;
      await this.stage.showDocument(item.document, item.durationSeconds * 1000, elapsed, (url) => this.quietly(url));
      return undefined;
    }
    if (item.composition) {
      const page = JSON.parse(item.composition) as Page;
      const sources = new Map<string, string>();
      for (const url of sourcesOf(page)) sources.set(url, await this.source(url));
      const forecasts = new Map<string, Forecast | null>();
      for (const url of weathersOfPage(page)) forecasts.set(url, await forecastOf(this.token, url));
      const feeds = await this.feedsOf(page);
      this.onTime(ticket);
      await this.stage.showComposition(page, sources, feeds, this.texts, { forecasts, zone: this.zone });
      return undefined;
    }
    const source = await this.source(item.url);
    this.onTime(ticket);
    if (item.video) {
      const start = item.start ?? 0;
      const end = item.end ?? null;
      const clip = { start, end, volume: item.volume ?? 0, seconds: item.durationSeconds };
      // A synchronized zone keeps the share of each entry; elsewhere the next content comes as soon as the video is over.
      const timed = since === null ? { over: () => this.next?.() } : { elapsed: () => (this.clock() - since) / 1000 };
      await this.stage.showVideo(source, { ...clip, ...timed }, item, transitionOf(item));
    } else {
      await this.stage.showImage(source, item, item.durationSeconds, transitionOf(item));
    }
    return undefined;
  }

  /**
   * A scene in the middle of the loop (scenes.md, rule 18): the stage splits, each part plays its own loop from its start until the next
   * content of the loop; only the first part has sound (the server mutes the others).
   */
  private showScene(state: PlayerState, scene: NonNullable<PlayerState["images"][number]["scene"]>): void {
    if (this.sceneShown === scene) return;
    this.endScene();
    this.sceneShown = scene;
    const roots = this.stage.parts(scene.parts.map((part) => part.weight), scene.split === "rows");
    this.scene = scene.parts.map((part, index) => {
      const playback = new Playback(new Stage(roots[index], ""), this.token, this.texts, () => undefined, this.onError, this.clock);
      playback.play({ ...state, images: part.images, sync: false, rotation: 0, mirrorX: false, mirrorY: false, widgets: null, parts: null, slots: null });
      return playback;
    });
  }

  /** The scene played as a content ends: its parts stop and the stage is whole again. */
  private endScene(): void {
    this.sceneShown = null;
    if (this.scene.length === 0) return;
    this.scene.forEach((part) => part.dispose());
    this.scene = [];
    this.stage.parts(null);
  }

  /** A picture that cannot be read is skipped without alarm; anything else is told. */
  private report(error: unknown): void {
    if (error instanceof Unplayable || !(error instanceof Error) || error.name !== "EncodingError") {
      this.onError(error);
    }
  }

  /**
   * Keeps every file of the version as soon as it arrives, those shown now first, then those of the programmed playlists, so that the
   * whole loop and every slot play without network too (players.md, rule 10; ADR 0020). A shell keeps them on its own disk (rule 23).
   */
  async keep(files: readonly string[]): Promise<void> {
    const bridge = nativeBridge();
    if (bridge) {
      bridge.keep(this.token, JSON.stringify(uniqueFiles(files)));
      return;
    }
    for (const url of uniqueFiles(files)) {
      try {
        await kept(url, (share) => download(this.token, url, share));
      } catch {
        // Tried again with the next state.
      }
    }
  }

  /**
   * The latest articles of a feed, their pictures kept on the device (rule 52), drawn by the stage; returns how long they last: the
   * articles received times the duration of each (rule 54).
   */
  private async showFeed(feed: NonNullable<PlayerState["images"][number]["feed"]>, ticket: number): Promise<number> {
    const news = await newsOf(this.token, feed.url);
    const articles = (news?.articles ?? []).slice(0, feed.articles);
    void this.dropOld(feed.url, (news?.articles ?? []).map((a) => a.image).filter((image): image is string => !!image));
    if (!news || articles.length === 0) throw new NoArticle();
    const pictures = new Map<string, string>();
    if (feed.image) {
      for (const article of articles) {
        if (!article.image) continue;
        try {
          pictures.set(article.image, await this.source(article.image));
        } catch {
          // Shown without its picture.
        }
      }
    }
    const source = (article: FeedArticle) => (article.image ? pictures.get(article.image) ?? null : null);
    this.onTime(ticket);
    this.stage.showFeed(feed, news.title, articles, source, this.texts);
    return articles.length * feed.secondsPerArticle;
  }

  /**
   * The latest values of a Google Sheets content (rule 128), page after page; returns how long they last: the pages the rows received make
   * times the duration of each. In a synchronized zone the pages are counted from the start of the entry, as on the other screens.
   */
  private async showTable(show: NonNullable<PlayerState["images"][number]["table"]>, since: number | null, ticket: number): Promise<number> {
    const table = await tableOf(this.token, show.url);
    this.onTime(ticket);
    const pages = pagesOf(table?.rows.length ?? 0, show.header, show.rowsPerPage);
    if (!table || pages === 0) throw new NoArticle();
    this.stage.showTable(show, table, since === null ? 0 : this.clock() - since, this.zone, this.texts, () => tableOf(this.token, show.url));
    return pages * show.secondsPerPage;
  }

  /**
   * The articles of the Flux RSS elements of a page (compositions.md, rule 11 ter), their pictures kept on the device; a feed without
   * article leaves its element empty.
   */
  private async feedsOf(page: Page): Promise<Map<string, FeedState>> {
    const feeds = new Map<string, FeedState>();
    for (const url of feedsOfPage(page)) {
      const news = await newsOf(this.token, url);
      const pictured = page.els.some((el) => el.feed === url && el.showImage && el.pres !== "ticker");
      const articles: FeedArticle[] = [];
      for (const article of (news?.articles ?? []).slice(0, 20)) {
        let image: string | null = null;
        if (pictured && article.image) {
          try {
            image = await this.source(article.image);
          } catch {
            // Shown without its picture.
          }
        }
        articles.push({ ...article, image });
      }
      feeds.set(url, { status: news && articles.length > 0 ? "found" : "empty", title: news?.title ?? "", articles });
    }
    return feeds;
  }

  /** The pictures of articles gone from the feed leave the device and the memory. */
  private async dropOld(feed: string, current: readonly string[]): Promise<void> {
    const prefix = `${feed}/images/`;
    const used = new Set(current);
    for (const [url, source] of [...this.sources]) {
      if (url.startsWith(prefix) && !used.has(url)) {
        if (source.startsWith("blob:")) URL.revokeObjectURL(source);
        this.sources.delete(url);
      }
    }
    await dropOldFeedImages(feed, current).catch(() => []);
  }

  stop(): void {
    this.generation++;
    this.next = null;
    window.clearTimeout(this.timer);
    this.endScene();
  }

  /** Stops for good, the files it read leaving the memory: a part of a scene that ends. */
  dispose(): void {
    this.stop();
    this.showing++;
    this.stage.rest();
    this.sources.forEach((source) => {
      if (source.startsWith("blob:")) URL.revokeObjectURL(source);
    });
    this.sources.clear();
  }

  /** Standby: nothing on the screen until the next state or slot (ecrans.md, rule 44). */
  sleep(revision: string): void {
    this.stop();
    this.stage.blank();
    this.onShown(revision);
  }

  /** The file of the next entry of a synchronized loop, fetched without a note so that it is ready at its time. */
  private prefetch(item: PlayerState["images"][number]): void {
    if (item.feed || item.weather || item.table || item.composition || item.scene) return;
    const url = item.document ? item.document.pages[0]?.url : item.url;
    if (!url || this.sources.has(url)) return;
    const bridge = nativeBridge();
    if (bridge) {
      bridge.file(url);
      return;
    }
    void this.quietly(url).catch(() => undefined);
  }

  /** A file fetched without a note: nobody waits for it. */
  private async quietly(url: string): Promise<string> {
    const ready = this.sources.get(url);
    if (ready !== undefined) return ready;
    const bridge = nativeBridge();
    const found = bridge
      ? await keptByShell(bridge, url, () => undefined, (ms) => new Promise((done) => window.setTimeout(done, ms)))
      : await kept(url, (share) => download(this.token, url, share));
    const known = this.sources.get(url);
    if (known !== undefined) return known;
    const source = typeof found === "string" ? found : URL.createObjectURL(found);
    this.sources.set(url, source);
    return source;
  }

  private async source(url: string): Promise<string> {
    const known = this.sources.get(url);
    if (known !== undefined) {
      return known;
    }
    const bridge = nativeBridge();
    if (bridge) {
      const local = await this.download((onShare) => keptByShell(bridge, url, onShare, (ms) => new Promise((done) => window.setTimeout(done, ms))));
      this.sources.set(url, local);
      return local;
    }
    const blob = await this.download((onShare) => kept(url, (share) => download(this.token, url, share), onShare));
    const source = URL.createObjectURL(blob);
    this.sources.set(url, source);
    return source;
  }

  /** A download that lasts more than a moment shows the loading note with its share, then « Loading… » until the file is shown. */
  private async download<T>(fetching: (onShare: (share: number) => void) => Promise<T>): Promise<T> {
    let share = 0;
    let visible = false;
    const show = () => this.stage.status(this.texts.Downloading.replace("{0}", String(Math.floor(share * 100))));
    const timer = window.setTimeout(() => {
      visible = true;
      show();
    }, 400);
    try {
      return await fetching((received) => {
        share = received;
        if (visible) show();
      });
    } finally {
      window.clearTimeout(timer);
      if (visible) this.stage.status(this.texts.Loading);
    }
  }

  /** The file is shown (or skipped): the loading note goes. */
  private loaded(): void {
    if (this.stage.statusText === this.texts.Loading) this.stage.status(null);
  }
}
