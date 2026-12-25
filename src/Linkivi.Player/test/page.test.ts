import { test } from "node:test";
import assert from "node:assert/strict";
import { buildPage, encode, fold, isWhole, usesInternet, type PagePackage } from "../src/page/document.ts";
import { blockedPages, setBlocked } from "../src/page/blocked.ts";

const svg = { type: "image/svg+xml", data: encode("<svg/>") };
const page = (over: Partial<PagePackage>): PagePackage => ({ html: "", css: "", js: "", files: {}, ...over });
const uri = (type: string, text: string) => `data:${type};base64,${encode(text)}`;

test("the three codes make one document, the script last", () => {
  const { text } = buildPage(page({ html: "<h1>Été</h1>", css: "h1{color:red}", js: "go()" }));
  assert.ok(text.startsWith("<!DOCTYPE html>"));
  assert.ok(text.indexOf("h1{color:red}") < text.indexOf("<h1>Été</h1>"));
  assert.ok(text.indexOf("<h1>Été</h1>") < text.indexOf("go()"));
});

test("a page is muted only in a part of a scene without sound, its errors still in their place", () => {
  const sound = page({ html: "<audio autoplay></audio>", js: "go()" });
  assert.ok(!buildPage(sound).text.includes("muted"));
  const built = buildPage(sound, { muted: true });
  assert.ok(built.text.indexOf("muted=true") < built.text.indexOf("<audio"));
  assert.equal(built.text.split("\n")[built.jsAt], "go()");
});

test("an error is placed in the code of the person", () => {
  const built = buildPage(page({ html: "a\nb\nTHIRD", css: "x{}\ny{}", js: "one\ntwo" }));
  const lines = built.text.split("\n");
  assert.equal(lines[built.htmlAt + 2], "THIRD");
  assert.equal(lines[built.jsAt + 1], "two");
});

test("an error is placed in a whole document too", () => {
  const built = buildPage(page({ html: "<!doctype html>\n<html><head>\n<title>x</title></head>\n<body>\nFIFTH\n</body></html>", js: "one\ntwo" }));
  const lines = built.text.split("\n");
  assert.equal(lines[built.htmlAt + 4], "FIFTH");
  assert.equal(lines[built.jsAt + 1], "two");
  assert.ok(built.text.trimEnd().endsWith("</body></html>"));
});

test("the files are put in the code, wherever it names them", () => {
  const files = { "logo.svg": svg, "img/a b.png": { type: "image/png", data: "AAAA" } };
  const { text } = buildPage(
    page({ html: `<img src="logo.svg"><img src=./logo.svg ><img srcset="img/a%20b.png 1x, logo.svg 2x">`, css: "a{background:url(img/a%20b.png)}", js: "x.src = 'logo.svg?v=2'", files }),
  );
  assert.ok(!/logo\.svg|a%20b/.test(text));
  assert.ok(text.includes("data:image/png;base64,AAAA 1x, " + uri("image/svg+xml", "<svg/>") + " 2x"));
});

test("a style sheet finds its files from its own folder, and a loop between files ends", () => {
  const files = {
    "css/a.css": { type: "text/css", data: encode('@import "b.css";i{background:url(../logo.svg)}') },
    "css/b.css": { type: "text/css", data: encode('@import "a.css";') },
    "logo.svg": svg,
  };
  const { text } = buildPage(page({ html: '<link rel="stylesheet" href="css/a.css">', files }));
  const sheet = Buffer.from(/href="data:text\/css;base64,([^"]+)"/.exec(text)![1], "base64").toString();
  assert.ok(sheet.includes(uri("image/svg+xml", "<svg/>")));
  assert.ok(sheet.includes(uri("text/css", '@import "a.css";')));
});

test("the code of the person cannot close the tags around it", () => {
  const { text } = buildPage(page({ html: "<p>x</p>", css: "a{}</style><b>", js: 'x = "</script><b>"' }));
  assert.ok(!text.includes("a{}</style>") && !text.includes('"</script>'));
});

test("what is not a file of the page stays as it is written", () => {
  const { text } = buildPage(page({ html: '<img src="https://example.com/logo.svg"><img src="other.svg">', files: { "logo.svg": svg } }));
  assert.ok(text.includes('"https://example.com/logo.svg"') && text.includes('"other.svg"'));
});

test("a whole document is told from a piece of page", () => {
  assert.ok(isWhole("<html lang=fr>") && isWhole("<!DOCTYPE html>") && !isWhole("<header>x</header>"));
});

test("the parts that need the Internet are found", () => {
  assert.ok(usesInternet(page({ html: '<img src="https://a.ch/x.png">' })));
  assert.ok(usesInternet(page({ css: "@import '//a.ch/x.css'" })));
  assert.ok(usesInternet(page({ js: 'fetch("https://a.ch")' })));
  assert.ok(!usesInternet(page({ html: '<a href="https://a.ch">x</a><svg xmlns="http://www.w3.org/2000/svg"/>' })));
});

test("the still names its files again", () => {
  assert.equal(fold(`<img src="${uri("image/svg+xml", "<svg/>")}">`, page({ files: { "logo.svg": svg } })), '<img src="logo.svg">');
});

test("only the blocked pages the screen still shows are told", () => {
  setBlocked("/api/player/v1/pages/one", true);
  setBlocked("/api/player/v1/pages/two", true);
  assert.deepEqual(blockedPages(["/api/player/v1/pages/one"]), ["one"]);
  setBlocked("/api/player/v1/pages/one", false);
  assert.deepEqual(blockedPages(["/api/player/v1/pages/one", "/api/player/v1/pages/two"]), ["two"]);
});
