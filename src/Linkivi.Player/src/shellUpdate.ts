// The device installs a later version of its player, asked from the back-office (players.md, rules 48 and 49; ADR 0052). The app or the launcher
// does it; the page only says where it stands. Once installed, this page is gone: the next sign of life gives the new version.
import { tellUpdate, Unauthorized, type PlayerUpdateNews } from "./api.ts";
import { nativeBridge } from "./native.ts";
import { piShell } from "./pi.ts";

const pause = (ms: number) => new Promise<void>((done) => window.setTimeout(done, ms));

/** « downloading:42 », « installing », « confirm » or « failed:download », as a shell says it; null for anything else. */
export function newsOfUpdate(state: string): PlayerUpdateNews | null {
  const [name, detail] = state.split(":");
  if (name === "downloading") return { state: name, percent: Math.min(100, Math.max(0, Math.floor(Number(detail)) || 0)), reason: null };
  if (name === "installing" || name === "confirm") return { state: name, percent: 100, reason: null };
  return name === "failed" ? { state: name, percent: 0, reason: detail || "install" } : null;
}

/**
 * Follows the update until it fails, the server gives it up or the page goes; `read` gives its state now. The same state is said again every 30 seconds while it
 * downloads, since the server gives up on a silent device; a question on the device may wait for a day.
 */
export async function followUpdate(
  read: () => string,
  tell: (news: PlayerUpdateNews) => Promise<boolean>,
  wait: (ms: number) => Promise<void> = pause,
  now: () => number = Date.now,
): Promise<void> {
  let last = "";
  let at = -Infinity;
  for (;;) {
    const state = read();
    const news = newsOfUpdate(state);
    if (news && (state !== last || (news.state === "downloading" && now() - at >= 30_000))) {
      try {
        if (!(await tell(news)) || news.state === "failed") return;
        [last, at] = [state, now()];
      } catch (error) {
        // A network cut: said again at the next turn. The screen deleted meanwhile: nobody listens any more.
        if (error instanceof Unauthorized) return;
      }
    }
    await wait(1000);
  }
}

export async function updatePlayer(token: string, id: string): Promise<void> {
  const tell = (news: PlayerUpdateNews) => tellUpdate(token, id, news);
  const bridge = nativeBridge();
  if (bridge?.update && bridge.updated) {
    bridge.update();
    await followUpdate(() => bridge.updated!(), tell);
    return;
  }
  const pi = piShell();
  if (!pi) {
    await tell({ state: "failed", percent: 0, reason: "unsupported" });
    return;
  }
  let state = "downloading:0";
  pi.update((said) => (state = said));
  await followUpdate(() => state, tell);
}
