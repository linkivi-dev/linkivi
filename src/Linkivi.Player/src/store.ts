// What the device keeps to play without network (players.md, rule 10): the last state and its images.
import type { PlayerState } from "./api.ts";
import { nativeBridge } from "./native.ts";
import { feedsOf, filesOf, oldFeedImages, staleImages } from "./offline.ts";
import { forgetOtherFeeds } from "./feed/news.ts";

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
  try {
    await (await media())?.put(url, new Response(image, { headers: { "Content-Type": image.type } }));
  } catch {
    // Storage full or refused.
  }
}

/** Drops the images the new state no longer shows, so the cache holds one playlist. */
export async function purge(state: PlayerState): Promise<void> {
  const shown = [...state.images, ...(state.slots ?? []).flatMap((slot) => slot.images)];
  const feeds = [...shown.flatMap(feedsOf), ...(state.widgets ?? []).map((w) => w.feed).filter((f): f is string => !!f)];
  forgetOtherFeeds(feeds);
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
