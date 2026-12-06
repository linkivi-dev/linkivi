import { test } from "node:test";
import assert from "node:assert/strict";
import { articleAt, isDue, refreshMs, relativeDate, type FeedTexts } from "../src/feed/when.ts";
import { feedsOf, staleImages } from "../src/offline.ts";

const texts: FeedTexts = { FeedNow: "à l'instant", FeedMinutes: "il y a {0} min", FeedHours: "il y a {0} h", FeedYesterday: "hier", FeedRead: "Lire l'article" };
const now = new Date(2026, 11, 5, 15, 0, 0);
const ago = (minutes: number) => new Date(now.getTime() - minutes * 60_000).toISOString();

test("dates of articles read relative to now (applications.md, rule 50)", () => {
  assert.equal(relativeDate(ago(0), now, texts, "fr"), "à l'instant");
  assert.equal(relativeDate(ago(5), now, texts, "fr"), "il y a 5 min");
  assert.equal(relativeDate(ago(125), now, texts, "fr"), "il y a 2 h");
  assert.equal(relativeDate(new Date(2026, 11, 4, 20, 0).toISOString(), now, texts, "fr"), "hier");
  assert.equal(relativeDate(new Date(2026, 11, 3, 9, 0).toISOString(), now, texts, "fr"), "3 déc.");
  assert.equal(relativeDate(null, now, texts, "fr"), "");
  assert.equal(relativeDate("pas une date", now, texts, "fr"), "");
});

test("a feed is asked again after 15 minutes, or when nothing is kept (rule 51)", () => {
  assert.equal(isDue(null, 0), true);
  assert.equal(isDue(1000, 1000 + refreshMs - 1), false);
  assert.equal(isDue(1000, 1000 + refreshMs), true);
});

test("each article stays its duration, then the last one stays (rule 54)", () => {
  assert.equal(articleAt(0, 10, 5), 0);
  assert.equal(articleAt(9_999, 10, 5), 0);
  assert.equal(articleAt(10_000, 10, 5), 1);
  assert.equal(articleAt(500_000, 10, 5), 4);
  assert.equal(articleAt(5_000, 10, 0), 0);
});

test("the pictures of the feeds still shown are kept without network (rule 52)", () => {
  const feed = "/api/player/v1/feeds/abc";
  const kept = ["http://p/api/player/v1/feeds/abc/images/1", "http://p/api/player/v1/feeds/old/images/1", "http://p/api/player/v1/media/x"];
  assert.deepEqual(staleImages(kept, ["/api/player/v1/media/x"], [feed]), ["http://p/api/player/v1/feeds/old/images/1"]);
  assert.deepEqual(feedsOf({ feed: { url: feed } }), [feed]);
  assert.deepEqual(feedsOf({}), []);
});

test("the window's total reads the duration fields as the server does", async () => {
  const { secondsOf, totalOf } = await import("../src/composer/feedPreview.ts");
  assert.equal(secondsOf("90"), 90);
  assert.equal(secondsOf("1:30"), 90);
  assert.equal(secondsOf("1:x"), null);
  assert.equal(totalOf(5, 10), "5 × 10 s = 0:50");
  assert.equal(totalOf(2, 90), "2 × 1:30 = 3:00");
});

test("a feed keeps the pictures of its latest articles only", async () => {
  const { oldFeedImages } = await import("../src/offline.ts");
  const feed = "/api/player/v1/feeds/abc";
  const kept = [`http://h${feed}/images/1`, `http://h${feed}/images/2`, "http://h/api/player/v1/feeds/other/images/1", "http://h/api/player/v1/media/x"];
  assert.deepEqual(oldFeedImages(kept, feed, [`${feed}/images/2`]), [`http://h${feed}/images/1`]);
});

test("a feed widget runs its latest titles with the separator chosen", async () => {
  const { feedLine } = await import("../src/widgets.ts");
  const news = { title: "Horizon", articles: [{ title: "Un", date: "2026-12-05T08:05:00Z" }, { title: "Deux" }, { title: "Trois" }] };
  assert.equal(feedLine(news, 2, "dash", false), "Un   —   Deux");
  assert.equal(feedLine(news, 1, "dot", true, "UTC", "fr"), "08:05  Un");
  assert.equal(feedLine(null, 5, "bar", false), "");
});
