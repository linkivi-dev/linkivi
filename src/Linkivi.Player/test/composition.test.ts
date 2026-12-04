import assert from "node:assert/strict";
import { test } from "node:test";
import { blankPage, coloursOf, cornerOf, fontsOf, isLink, resize, sourcesOf, type Element, type Page } from "../src/composition/page.ts";

const el = (patch: Partial<Element>): Element => ({ id: "e1", type: "shape", x: 0, y: 0, w: 100, h: 100, rot: 0, opacity: 1, ...patch });

test("a QR code holds only an http or https link", () => {
  assert.equal(isLink("https://horizon-sa.test/plan"), true);
  assert.equal(isLink("http://horizon-sa.test"), true);
  assert.equal(isLink("javascript:alert(1)"), false);
  assert.equal(isLink("horizon-sa.test"), false);
  assert.equal(isLink(""), false);
  assert.equal(isLink(undefined), false);
});

test("the corners are a share of the shorter side, never more than half", () => {
  assert.equal(cornerOf({ w: 400, h: 200, radius: 10 }), 20);
  assert.equal(cornerOf({ w: 400, h: 200, radius: 80 }), 100);
  assert.equal(cornerOf({ w: 400, h: 200, radius: null }), 0);
});

test("a page at another size keeps the places in proportion, texts follow the smaller ratio", () => {
  const page: Page = { ...blankPage(), els: [
    el({ id: "t", type: "text", x: 960 - 200, y: 0, w: 400, h: 60, size: 96 }),
    el({ id: "r", kind: "rect", x: 0, y: 540, w: 1920, h: 540 }),
    el({ id: "c", kind: "ellipse", x: 860, y: 440, w: 200, h: 200, stroke: 8 }),
  ] };
  const portrait = resize(page, 1080, 1920);
  const [text, band, circle] = portrait.els as [Element, Element, Element];
  assert.equal(text.size, 54);
  assert.equal(text.x + text.w / 2, 540);
  assert.deepEqual([band.x, band.y, band.w, band.h], [0, 960, 1080, 960]);
  assert.equal(circle.w, circle.h);
  assert.equal(circle.stroke, 4.5);
});

test("the colours of the page come once each, the background first", () => {
  const page: Page = { ...blankPage(), bg: "#0B1F3A", els: [el({ fill: "#ffffff" }), el({ id: "e2", type: "text", color: "#0b1f3a" }), el({ id: "e3", type: "qr", color: "#FFFFFF", back: "nope" })] };
  assert.deepEqual(coloursOf(page), ["#0B1F3A", "#FFFFFF"]);
});

test("the player keeps the media of the page and loads only the fonts shown", () => {
  const page: Page = { ...blankPage(), bgSrc: "/m/bg", els: [el({ type: "image", src: "/m/a" }), el({ id: "e2", type: "video", src: "/m/a" }), el({ id: "e3", type: "text", font: "bebas" }), el({ id: "e4", type: "text", font: "mono", hidden: true })] };
  assert.deepEqual(sourcesOf(page), ["/m/bg", "/m/a"]);
  assert.equal(fontsOf(page).length, 1);
  assert.match(fontsOf(page)[0]!, /Bebas Neue/);
});
