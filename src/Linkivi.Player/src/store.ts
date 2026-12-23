// What the device keeps to play without network (players.md, rule 10): the last state and its images.
import type { PlayerState } from "./api.ts";
import { nativeBridge } from "./native.ts";
import { feedsOf, filesOf, oldFeedImages, staleImages, weathersOf } from "./offline.ts";
import { forgetOtherFeeds } from "./feed/news.ts";
import { forgetOtherTables } from "./sheet/table.ts";
import { forgetOtherWeather } from "./weather/forecast.ts";
import { everyImage, everyWidget } from "./parts.ts";

const stateKey = "linkivi.screen-state";
const mediaCache = "linkivi-media";

export function savedState(): PlayerState | null {
  try {
    const text = localStorage.getItem(stateKey);
    return text ? (JSON.parse(text) as PlayerState) : null;
  } catch {
    return null;
  }
}

export function saveState(state: PlayerState): void {
  try {
    localStorage.setItem(stateKey, JSON.stringify(state));
  } catch {
    // Nothing kept: the device plays again once the network is back.
  }
}

/** The image cache; null where the browser has none (an address without https). */
async function media(): Promise<Cache | null> {
  try {
    return typeof caches === "undefined" ? null : await caches.open(mediaCache);
  } catch {
    return null;
  }
}

export async function keptImage(url: string): Promise<Blob | null> {
  const response = await (await media())?.match(url);
  return response ? response.blob() : null;
}

/** Keeps the image; a full storage only means it is downloaded again next time. */
export async function keepImage(url: string, image: Blob): Promise<void> {
  await keepResponse(url, new Response(image, { headers: { "Content-Type": image.type } }));
}

/** Writes the file to the device as it arrives; false when it could not be kept (no cache, storage full or refused). */
async function keepResponse(url: string, response: Response): Promise<boolean> {
  try {
    const cache = await media();
    if (!cache) return false;
    await cache.put(url, response);
    return true;
  } catch {
    return false;
  }
}

/**
 * Downloads the file again and replaces the copy kept, which stays until the new one is complete (rule 46). Without storage there is no copy
 * to replace: the file is read from the network each time it is played.
 */
export async function renew(url: string, fetch: () => Promise<Response>): Promise<void> {
  const cache = await media();
  if (cache) await cache.put(url, await fetch());
}

const fetching = new Map<string, Promise<Blob>>();
/** Who follows each download, and the share it reached: a file asked again while it downloads tells its share to every caller. */
const following = new Map<string, { share: number; listeners: Set<(share: number) => void> }>();

/**
 * The file kept on the device, or downloaded once and kept: a file asked again while it downloads waits for the same download, and
 * `onShare` hears its progress too (a video downloaded in the background showed « 0 % » until it was there). The download goes straight
 * to the device's storage and the file is read back from it, never held whole in memory (a big video on a Raspberry Pi would otherwise
 * fill its memory); without storage it is read from the network, and a refused write downloads it again.
 */
export async function kept(url: string, fetch: (onShare: (share: number) => void) => Promise<Response>, onShare?: (share: number) => void): Promise<Blob> {
  const known = await keptImage(url);
  if (known) return known;
  let pending = fetching.get(url);
  if (!pending) {
    const follow = { share: 0, listeners: new Set<(share: number) => void>() };
    following.set(url, follow);
    const tell = (share: number) => {
      follow.share = share;
      follow.listeners.forEach((listener) => listener(share));
    };
    pending = (async () => {
      const response = await fetch(tell);
      if (await keepResponse(url, response)) {
        const stored = await keptImage(url);
        if (stored) return stored;
      }
      return response.bodyUsed ? (await fetch(tell)).blob() : response.blob();
    })();
    fetching.set(url, pending);
    void pending
      .catch(() => undefined)
      .finally(() => {
        fetching.delete(url);
        following.delete(url);
      });
  }
  const follow = following.get(url);
  if (onShare && follow) {
    follow.listeners.add(onShare);
    if (follow.share > 0) onShare(follow.share);
    void pending.catch(() => undefined).finally(() => follow.listeners.delete(onShare));
  }
  return pending;
}

/** Drops the images the new state no longer shows, so the cache holds one playlist. */
export async function purge(state: PlayerState): Promise<void> {
  const shown = everyImage(state);
  const feeds = [...shown.flatMap(feedsOf), ...everyWidget(state).map((w) => w.feed).filter((f): f is string => !!f)];
  forgetOtherFeeds(feeds);
  forgetOtherWeather([...everyWidget(state).map((w) => w.weather), ...shown.flatMap(weathersOf)].filter((f): f is string => !!f));
  forgetOtherTables(shown.map((image) => image.table?.url).filter((f): f is string => !!f));
  const cache = await media();
  if (!cache) {
    return;
  }
  const kept = (await cache.keys()).map((request) => request.url);
  await Promise.all(staleImages(kept, shown.flatMap(filesOf), feeds).map((url) => cache.delete(url)));
}

/** Drops the kept pictures of a feed that its latest articles no longer use; returns their addresses. */
export async function dropOldFeedImages(feed: string, current: readonly string[]): Promise<string[]> {
  const cache = await media();
  if (!cache) {
    return [];
  }
  const old = oldFeedImages((await cache.keys()).map((request) => request.url), feed, current);
  await Promise.all(old.map((url) => cache.delete(url)));
  return old;
}

/** The screen was deleted or paired again: nothing of the previous one stays. */
export async function forget(): Promise<void> {
  nativeBridge()?.forget();
  forgetOtherFeeds([]);
  forgetOtherWeather([]);
  forgetOtherTables([]);
  try {
    localStorage.removeItem(stateKey);
  } catch {
    // Nothing was kept.
  }
  try {
    if (typeof caches !== "undefined") {
      await caches.delete(mediaCache);
    }
  } catch {
    // Nothing was kept.
  }
}
