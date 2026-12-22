import { test } from "node:test";
import assert from "node:assert/strict";
import { firstPages, loadingOrder, placesOf, shownRatio, viewsOf, type DocumentPage, type DocumentShow } from "../src/document/pages.ts";
import { filesOf } from "../src/offline.ts";

const page = (url: string, part: Partial<DocumentPage> = {}): DocumentPage => ({ url, ratio: 1.4, left: 0, top: 0, right: 1, bottom: 1, ...part });
const show = (layout: string, count: number): DocumentShow => ({ pages: Array.from({ length: count }, (_, i) => page(`/m/${i}`)), layout, secondsPerView: 20, background: "#000000" });

test("cutting the margins makes what is left of the page larger (applications.md, rule 129 ter)", () => {
  assert.equal(shownRatio(page("a")), 1.4);
  assert.ok(Math.abs(shownRatio(page("a", { left: 0.1, right: 0.9, top: 0, bottom: 0.4 })) - 0.7) < 1e-9);
});

test("the screen changes once a page, or once for two pages", () => {
  assert.deepEqual(viewsOf(show("one", 3)), { perView: 1, views: 3 });
  assert.deepEqual(viewsOf(show("two", 3)), { perView: 2, views: 2 });
  assert.equal(firstPages(show("one", 3)).length, 1);
  assert.equal(firstPages(show("scroll", 3)).length, 2);
});

test("whole pages stay on the screen, side by side or one above the other", () => {
  for (const [width, height] of [[1920, 1080], [1080, 1920]]) {
    for (const ratios of [[1.4], [1.4, 1.4], [0.7, 0.7]]) {
      const places = placesOf(ratios, 2, width, height);
      for (const box of places) {
        assert.ok(box.left >= 0 && box.top >= 0 && box.left + box.width <= width && box.top + box.height <= height);
      }
      if (places.length === 2) {
        const [first, second] = places;
        assert.ok(height > width ? second.top > first.top + first.height : second.left > first.left + first.width);
      }
    }
  }
});

test("a last page alone stands in the middle, at the size of the others", () => {
  const [pair] = placesOf([1.4, 1.4], 2, 1920, 1080);
  const [alone] = placesOf([1.4], 2, 1920, 1080);
  assert.equal(alone.width, pair.width);
  assert.ok(Math.abs(alone.left + alone.width / 2 - 960) < 1e-6);
});

test("a document joined on its way loads the pages on the screen first", () => {
  assert.deepEqual(loadingOrder(5, 0), [0, 1, 2, 3, 4]);
  assert.deepEqual(loadingOrder(5, 0.6), [2, 3, 4, 0, 1]);
  assert.deepEqual(loadingOrder(1, 0.9), [0]);
});

test("every page of a document is kept to play without network", () => {
  assert.deepEqual(filesOf({ url: "", media: ["/m/0", "/m/1"] }), ["/m/0", "/m/1"]);
});
