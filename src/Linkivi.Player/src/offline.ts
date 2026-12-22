// Pure logic of playing without network (players.md, rule 10), tested with node --test.
import { feedsOfPage, weathersOfPage, type Page } from "./composition/page.ts";

/** True when the server has not answered for `afterMs` or more. */
export function isOffline(lastAnswer: number, now: number, afterMs: number): boolean {
  return now - lastAnswer >= afterMs;
}

/** The kept images that the state no longer shows, compared by path; the images of the feeds it shows stay (applications.md, rule 52). */
export function staleImages(kept: readonly string[], shown: readonly string[], feeds: readonly string[] = []): string[] {
  const paths = new Set(shown.map(pathOf));
  const images = feeds.map((feed) => `${pathOf(feed)}/images/`);
  return kept.filter((url) => !paths.has(pathOf(url)) && !images.some((prefix) => pathOf(url).startsWith(prefix)));
}

/** The kept images of `feed` that none of its latest articles uses any more: a feed keeps the pictures of its last articles only (rule 52). */
export function oldFeedImages(kept: readonly string[], feed: string, current: readonly string[]): string[] {
  const prefix = `${pathOf(feed)}/images/`;
  const used = new Set(current.map(pathOf));
  return kept.filter((url) => pathOf(url).startsWith(prefix) && !used.has(pathOf(url)));
}

function pathOf(url: string): string {
  return new URL(url, "http://player.invalid").pathname;
}

/** The address of the articles of a Flux RSS content, or nothing. */
export function feedsOf(item: { feed?: { url: string } | null; composition?: string | null }): string[] {
  if (item.feed) return [item.feed.url];
  if (!item.composition) return [];
  try {
    return feedsOfPage(JSON.parse(item.composition) as Page);
  } catch {
    return [];
  }
}

/** The forecasts a content shows: its own (a Météo content), or those of the Météo elements of its page (compositions.md, rule 11 quater). */
export function weathersOf(item: { weather?: { url: string } | null; composition?: string | null }): string[] {
  if (item.weather) return [item.weather.url];
  if (!item.composition) return [];
  try {
    return weathersOfPage(JSON.parse(item.composition) as Page);
  } catch {
    return [];
  }
}

/** The files a content needs: its image or video, every media of a composition (compositions.md, rule 27) or every page of a document (applications.md, rule 129). */
export function filesOf(item: { url: string; media?: readonly string[] | null }): string[] {
  return item.media ? [...item.media] : item.url ? [item.url] : [];
}
