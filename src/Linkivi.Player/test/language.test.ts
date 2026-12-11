import { test } from "node:test";
import assert from "node:assert/strict";
import { nextLanguage } from "../src/language.ts";
import type { Texts } from "../src/config.ts";

const languages = { fr: {} as Texts, en: {} as Texts };

test("a paired screen switches to its organization's language, whatever the browser's (players.md, rule 13)", () => {
  assert.equal(nextLanguage("fr", "en", languages), "fr");
  assert.equal(nextLanguage("en", "fr", languages), "en");
});

test("the screen keeps its language when the state names the same one, none, or one the page has no texts for", () => {
  assert.equal(nextLanguage("fr", "fr", languages), null);
  assert.equal(nextLanguage(null, "en", languages), null);
  assert.equal(nextLanguage(undefined, "en", languages), null);
  assert.equal(nextLanguage("de", "en", languages), null);
  assert.equal(nextLanguage("fr", "en", {}), null);
});
