// Pure logic of playing without network (players.md, rule 10), tested with node --test.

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

function pathOf(url: string): string {
  return new URL(url, "http://player.invalid").pathname;
}

/** The address of the articles of a Flux RSS content, or nothing. */
export function feedsOf(item: { feed?: { url: string } | null }): string[] {
  return item.feed ? [item.feed.url] : [];
}

/** The files a content needs: its image or video, or every media of a composition (compositions.md, rule 27). */
export function filesOf(item: { url: string; composition?: string | null; media?: readonly string[] | null }): string[] {
  return item.composition ? [...(item.media ?? [])] : item.url ? [item.url] : [];
}
