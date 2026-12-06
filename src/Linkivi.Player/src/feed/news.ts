// The articles of the feeds a screen shows (applications.md, rules 51 and 52; ADR 0024): asked every 15 minutes, kept on the device so
// that they still show without network.
import { isDue } from "./when.ts";
import type { FeedArticle } from "./render.ts";

export interface News {
  title: string;
  articles: FeedArticle[];
}

interface Kept {
  at: number;
  news: News;
}

const prefix = "linkivi.feed.";

function read(url: string): Kept | null {
  try {
    const text = localStorage.getItem(prefix + url);
    return text ? (JSON.parse(text) as Kept) : null;
  } catch {
    return null;
  }
}

function keep(url: string, news: News, at: number): void {
  try {
    localStorage.setItem(prefix + url, JSON.stringify({ at, news }));
  } catch {
    // Storage full: asked again next time.
  }
}

/** The latest articles: those kept while they are fresh, otherwise asked again; the kept ones when the server does not give any. */
export async function newsOf(token: string, url: string, now = Date.now()): Promise<News | null> {
  const kept = read(url);
  if (kept && !isDue(kept.at, now)) return kept.news;
  try {
    const response = await fetch(url, { headers: { Authorization: `Bearer ${token}` }, cache: "no-store" });
    if (response.ok) {
      const news = (await response.json()) as News;
      keep(url, news, now);
      return news;
    }
  } catch {
    // No network: the kept articles.
  }
  return kept?.news ?? null;
}

/** Forgets the articles of the feeds the state no longer shows. */
export function forgetOtherFeeds(shown: readonly string[]): void {
  try {
    const keys: string[] = [];
    for (let k = 0; k < localStorage.length; k++) {
      const key = localStorage.key(k);
      if (key?.startsWith(prefix) && !shown.includes(key.slice(prefix.length))) keys.push(key);
    }
    keys.forEach((key) => localStorage.removeItem(key));
  } catch {
    // Nothing kept.
  }
}
