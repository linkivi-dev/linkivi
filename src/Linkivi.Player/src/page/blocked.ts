// The pages this screen could not show the last time they came (applications.md, rule 149): told with each sign of life.
import { nativeBridge } from "../native.ts";

const blocked = new Set<string>();
let tell: () => void = () => undefined;

/** « /api/player/v1/pages/{id} » → its id. */
function idOf(url: string): string {
  return url.slice(url.lastIndexOf("/") + 1);
}

export function onBlockedChange(listener: () => void): void {
  tell = listener;
}

export function setBlocked(url: string, isBlocked: boolean): void {
  if (blocked.has(url) === isBlocked) return;
  if (isBlocked) blocked.add(url);
  else blocked.delete(url);
  tell();
}

/** Those the screen still has to show. */
export function blockedPages(shown: readonly string[]): string[] {
  return [...blocked].filter((url) => shown.includes(url)).map(idOf);
}

const live: string[] = [];

/** The pages that run now: the Android app starts the player again when one of them freezes it. The last one is the first suspect. */
export function runs(url: string, isRunning: boolean): void {
  if (isRunning) live.push(url);
  else if (live.includes(url)) live.splice(live.lastIndexOf(url), 1);
  nativeBridge()?.watch?.(live[live.length - 1] ?? "");
}

let frozen: string | null = null;

/**
 * In the Android app a page can freeze the whole player: the app then starts it again and says which page it was (players.md, rule 21).
 * True once for that page: the loop passes over it, as over any page that blocked.
 */
export function frozeThePlayer(url: string): boolean {
  frozen ??= nativeBridge()?.frozen?.() ?? "";
  if (frozen !== url) return false;
  frozen = "";
  return true;
}
