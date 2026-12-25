// The articles of the Flux RSS elements of a page (compositions.md, rule 11 ter), their pictures kept on the device.
import type { News } from "../feed/news.ts";
import type { FeedArticle } from "../feed/render.ts";
import { feedsOfPage, type Page } from "./page.ts";
import type { FeedState } from "./rss.ts";

/** A feed without article leaves its element empty. */
export async function feedsFor(page: Page, newsOf: (url: string) => Promise<News | null>, source: (url: string) => Promise<string>): Promise<Map<string, FeedState>> {
  const feeds = new Map<string, FeedState>();
  for (const url of feedsOfPage(page)) {
    const news = await newsOf(url);
    const pictured = page.els.some((el) => el.feed === url && el.showImage && el.pres !== "ticker");
    const articles: FeedArticle[] = [];
    for (const article of (news?.articles ?? []).slice(0, 20)) {
      let image: string | null = null;
      if (pictured && article.image) {
        try {
          image = await source(article.image);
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
