// The language of the screen (players.md, rule 13): the browser's on the code, the organization's once paired, kept for a start without network.
import type { Config, Texts } from "./config.ts";

const key = "linkivi.language";

/** The language to switch to: `wanted` when the page has its texts and it is not already `current`; null otherwise. */
export function nextLanguage(wanted: string | null | undefined, current: string, languages: Record<string, Texts>): string | null {
  return wanted && wanted !== current && languages[wanted] ? wanted : null;
}

/**
 * The note shown now in the new language: « Loading… » becomes « Chargement… », so the player that clears it by its words still does.
 * Null when no note is shown or it is not one of the player's texts.
 */
export function relabel(shown: string | null, before: Texts, after: Texts): string | null {
  if (shown === null) return null;
  const key = Object.keys(before).find((k) => before[k] === shown);
  return key !== undefined && after[key] !== undefined ? after[key] : null;
}

/** Shows the screen in `language` from now on: dates in that language, the player's notes in its texts. True when it changed. */
export function useLanguage(config: Config, language: string | null | undefined): boolean {
  const next = apply(config, language);
  if (!next) return false;
  try {
    localStorage.setItem(key, next);
  } catch {
    // Without storage the screen starts in the browser's language until its first state.
  }
  return true;
}

/** The organization's language kept on the device, for a paired screen that starts again. */
export function keptLanguage(): string | null {
  try {
    return localStorage.getItem(key);
  } catch {
    return null;
  }
}

/** The screen was removed: back to the browser's language for the code. */
export function forgetLanguage(config: Config): void {
  try {
    localStorage.removeItem(key);
  } catch {
    // Nothing kept.
  }
  apply(config, config.browserLanguage);
}

function apply(config: Config, language: string | null | undefined): string | null {
  const next = nextLanguage(language, document.documentElement.lang, config.languages);
  if (next) {
    Object.assign(config.texts, config.languages[next]);
    document.documentElement.lang = next;
  }
  return next;
}
