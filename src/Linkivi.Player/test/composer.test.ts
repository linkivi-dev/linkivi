import assert from "node:assert/strict";
import { test } from "node:test";
import { blankPage, maxElements, portrait, type Element } from "../src/composition/page.ts";
import { cascade } from "../src/composer/editor.ts";
import { inkFor, isDark, makeMedia, makeRss, makeText, placeAt, reformat } from "../src/composer/factory.ts";
import { historyLength, Store } from "../src/composer/state.ts";
import { templates } from "../src/composer/templates.ts";

const text = (id: string): Element => makeText(id, "title", "Titre", blankPage());

test("Annuler and Rétablir go back and forth, a new change forgets what was undone", () => {
  const store = new Store(null);
  store.add(text("e1"));
  store.update("e1", { color: "#C8372D" });
  store.undo();
  assert.equal(store.find("e1")?.color, "#0B1F3A");
  store.redo();
  assert.equal(store.find("e1")?.color, "#C8372D");
  store.undo();
  store.update("e1", { text: "Bonjour" });
  assert.equal(store.canRedo, false);
});

test("the history keeps the last hundred changes", () => {
  const store = new Store(null);
  store.add(text("e1"));
  for (let i = 0; i < historyLength + 20; i++) store.update("e1", { x: i });
  let steps = 0;
  while (store.canUndo) {
    store.undo();
    steps++;
  }
  assert.equal(steps, historyLength);
});

test("a locked element keeps its box but its words can change", () => {
  const store = new Store(null);
  store.add({ ...text("e1"), locked: true });
  store.update("e1", { x: 5, text: "Bonjour" });
  assert.equal(store.find("e1")?.text, "Titre");
  store.update("e1", { text: "Bonjour" });
  assert.equal(store.find("e1")?.text, "Bonjour");
});

test("a full page refuses one more element, a copy or a paste", () => {
  const store = new Store({ ...blankPage(), els: Array.from({ length: maxElements }, (_, i) => text(`e${i + 1}`)) });
  assert.equal(store.add(text("x")), false);
  assert.equal(store.duplicate(["e1"]), false);
  store.copy(["e1"]);
  assert.equal(store.paste(), false);
});

test("a copy gets a new id, a little lower and to the right, and is chosen", () => {
  const store = new Store(null);
  store.add(text("e1"));
  store.duplicate(["e1"]);
  const [first, copy] = store.page.els as [Element, Element];
  assert.notEqual(copy.id, first.id);
  assert.equal(copy.x - first.x, 40);
  assert.deepEqual(store.selected, [copy.id]);
});

test("the layers move to the front, the back, one step, or to a place", () => {
  const store = new Store({ ...blankPage(), els: ["a", "b", "c"].map(text) });
  const order = () => store.page.els.map((el) => el.id).join("");
  store.order(["a"], "front");
  assert.equal(order(), "bca");
  store.order(["a"], "down");
  assert.equal(order(), "bac");
  store.order(["c"], 0);
  assert.equal(order(), "cba");
});

test("a new id never meets one of a template put on the page", () => {
  const store = new Store(null);
  store.replace({ ...blankPage(), els: [text("e7")] });
  assert.equal(store.nextId(), "e8");
});

test("an element added over another goes just below it, or aside when the page has no room left", () => {
  const first = text("e1");
  const page = { ...blankPage(), els: [first] };
  const second = cascade(text("e2"), page);
  assert.deepEqual([second.x, second.y], [first.x, first.y + first.h + 24]);
  const low = { ...first, y: 1000 };
  const aside = cascade({ ...text("e3"), y: 1000 }, { ...blankPage(), els: [low] });
  assert.equal(aside.x, low.x + 40);
});

test("what is added suits the page: white on a dark background, an image in its proportions, kept inside", () => {
  assert.equal(isDark("#0B1F3A"), true);
  assert.equal(isDark("#F5F7FA"), false);
  assert.equal(inkFor({ ...blankPage(), bg: "#0B1F3A" }), "#FFFFFF");
  const image = makeMedia("e1", { id: "m", name: "Façade", w: 1000, h: 1000, video: false, duration: 0 }, blankPage());
  assert.equal(image.w, image.h);
  const placed = placeAt(image, 0, 0, blankPage());
  assert.deepEqual([placed.x, placed.y], [0, 0]);
});

test("every template fits the page asked, in landscape, portrait or another size", () => {
  const t = (key: string) => key;
  for (const template of templates) {
    for (const [w, h] of [[1920, 1080], [1080, 1920], [3840, 2160], [1280, 1024]] as const) {
      const page = template.make(w, h, t);
      assert.deepEqual([page.w, page.h], [w, h], template.key);
      assert.ok(page.els.length > 0, template.key);
      page.els.forEach((el) => assert.ok(el.x >= -1 && el.y >= -1 && el.x + el.w <= w + 1 && el.y + el.h <= h + 1, `${template.key} ${w}×${h}`));
    }
  }
});

test("Paysage, Portrait, Paysage gives the page back as it was; a change in between resizes from the page as it is", () => {
  const page = blankPage();
  page.els.push(makeMedia("e1", { id: "m", name: "Forêt", w: 1920, h: 1080, video: false, duration: 0 }, page));
  const original = JSON.stringify(page);
  const tall = reformat(page, portrait.w, portrait.h, null);
  const last = { before: JSON.parse(original), after: JSON.stringify(tall) };
  assert.equal(JSON.stringify(reformat(tall, page.w, page.h, last)), original);
  const moved = { ...tall, els: tall.els.map((el) => ({ ...el, x: el.x + 10 })) };
  const back = reformat(moved, page.w, page.h, last);
  assert.ok(back.els[0]!.w < page.els[0]!.w);
});

test("a Flux RSS element starts as the list of five titles, in the middle, in the page's ink, without address", () => {
  const page = { ...blankPage(), bg: "#0B1F3A" };
  const el = makeRss("e1", page);
  assert.equal(el.type, "rss");
  assert.equal(el.url, "");
  assert.deepEqual([el.pres, el.count, el.showImage, el.showSummary, el.showDate, el.showSource], ["list", 5, true, false, true, false]);
  assert.equal(el.color, "#FFFFFF");
  assert.equal(el.fill, undefined);
  assert.equal(el.x + el.w / 2, page.w / 2);
});
