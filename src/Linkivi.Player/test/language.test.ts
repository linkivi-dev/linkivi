import { test } from "node:test";
import assert from "node:assert/strict";
import { forgetLanguage, keptLanguage, nextLanguage, relabel, useLanguage } from "../src/language.ts";
import type { Config, Texts } from "../src/config.ts";

const french = { Loading: "Chargement…", Offline: "Hors ligne", LocalCopy: "Lecture de la copie gardée sur l'appareil" } as unknown as Texts;
const english = { Loading: "Loading…", Offline: "Offline", LocalCopy: "Playing the copy kept on this device" } as unknown as Texts;
const languages = { fr: french, en: english };

/** A page opened by a browser in `lang`, with its storage. */
function page(lang: string): Config {
  const kept = new Map<string, string>();
  Object.assign(globalThis, {
    document: { documentElement: { lang } },
    localStorage: {
      getItem: (key: string) => kept.get(key) ?? null,
      setItem: (key: string, value: string) => void kept.set(key, value),
      removeItem: (key: string) => void kept.delete(key),
    },
  });
  return { texts: { ...languages[lang as "fr" | "en"] }, languages, browserLanguage: lang } as unknown as Config;
}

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

test("the organization's language changes the page, the player's texts and is kept on the device", () => {
  const config = page("en");

  assert.equal(useLanguage(config, "fr"), true);
  assert.equal(document.documentElement.lang, "fr");
  assert.equal(config.texts.Offline, "Hors ligne");
  assert.equal(keptLanguage(), "fr");
  assert.equal(useLanguage(config, "fr"), false);
});

test("a removed screen goes back to the browser's language and forgets the organization's", () => {
  const config = page("en");
  useLanguage(config, "fr");

  forgetLanguage(config);

  assert.equal(document.documentElement.lang, "en");
  assert.equal(config.texts.Loading, "Loading…");
  assert.equal(keptLanguage(), null);
});

test("the note shown when the language changes takes the new words, so the player still clears it", () => {
  assert.equal(relabel("Loading…", english, french), "Chargement…");
  assert.equal(relabel("Playing the copy kept on this device", english, french), "Lecture de la copie gardée sur l'appareil");
  assert.equal(relabel(null, english, french), null);
  assert.equal(relabel("Téléchargement… 42 %", english, french), null);
});
