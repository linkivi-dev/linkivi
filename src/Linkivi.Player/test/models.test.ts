import { test } from "node:test";
import assert from "node:assert/strict";
import { readdirSync, readFileSync } from "node:fs";
import { buildPage, usesInternet } from "../src/page/document.ts";
import { readModel, textsOf } from "../src/page/models.ts";

const folder = new URL("../../Linkivi.Host/wwwroot/page-models/", import.meta.url);
const now = new Date(2026, 11, 25, 23, 30);

test("a model gives its three codes, its files, its texts in one language and its dates", () => {
  const source = `<style>
h1 { color: red; }
</style>
<!-- {{Le titre|The title}} -->
<h1>{{Bonjour|Hello}}</h1>
<script>
const date = "%day+10%", before = "%day-25%";
</script>
<template data-file="logo.svg"><svg/></template>`;
  const page = readModel(source, true, now);
  assert.equal(page.css, "h1 { color: red; }");
  assert.equal(page.html, "<!-- Le titre -->\n<h1>Bonjour</h1>");
  assert.equal(page.js, 'const date = "2027-01-04", before = "2026-11-30";');
  assert.deepEqual(page.files, { "logo.svg": { type: "image/svg+xml", data: btoa("<svg/>") } });
  assert.equal(readModel(source, false, now).html, "<!-- The title -->\n<h1>Hello</h1>");
});

test("the editor opens where the texts are", () => {
  const page = { css: "", files: {} };
  assert.equal(textsOf({ ...page, html: "<h1>Bonjour</h1>", js: "go()" }), "html");
  assert.equal(textsOf({ ...page, html: '<!-- a --><h1 id="a"></h1>', js: "go()" }), "js");
  assert.equal(textsOf({ ...page, html: "", js: "" }), "html");
});

for (const file of readdirSync(folder).filter((name) => name.endsWith(".html"))) {
  test(`the model ${file} is whole in both languages, without the Internet`, () => {
    const source = readFileSync(new URL(file, folder), "utf8");
    for (const french of [true, false]) {
      const page = readModel(source, french, now);
      const code = `${page.html}\n${page.css}\n${page.js}`;
      assert.ok(page.css && (page.html || page.js));
      assert.doesNotMatch(code, /\{\{|%day|<template|<\/?style|<\/?script/);
      assert.doesNotThrow(() => new Function(page.js));
      assert.ok(!usesInternet(page));
      assert.ok(Object.values(page.files).every((held) => held.type));
      assert.ok(buildPage(page).text.length > 500);
    }
  });
}
