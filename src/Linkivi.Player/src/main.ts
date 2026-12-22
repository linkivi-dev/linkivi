// The web player (spec players.md): the code until someone types it, then the screen.
import "./player.css";
import "./feed/feed.css";
import "./weather/page.css";
import "./sheet/sheet.css";
import "./document/document.css";
import { pairingStatus, requestCode, type PairingDevice } from "./api.ts";
import { readConfig } from "./config.ts";
import { startBoot } from "./boot.ts";
import { backoffSeconds } from "./schedule.ts";
import { Session } from "./session.ts";
import { forget } from "./store.ts";
import { codeView } from "./code.ts";
import { hideIdleCursor } from "./cursor.ts";
import { forgetLanguage, keptLanguage, useLanguage } from "./language.ts";

const tokenKey = "linkivi.screen-token";
const config = readConfig();
const root = document.getElementById("player") as HTMLElement;
if (savedToken()) useLanguage(config, keptLanguage());
const boot = startBoot(config.texts.Starting, `${config.type} ${config.version}`);
const sleep = (ms: number) => new Promise<void>((resolve) => window.setTimeout(resolve, ms));

function savedToken(): string | null {
  try {
    return localStorage.getItem(tokenKey);
  } catch {
    return null;
  }
}

function play(token: string): void {
  new Session(root, token, config, boot.ready, () => {
    try {
      localStorage.removeItem(tokenKey);
    } catch {
      // Nothing kept: the device asks for a code anyway.
    }
    void forget();
    forgetLanguage(config);
    void pair();
  }).run();
}

/** The web player, or the shell around it, and the size of its picture in pixels (ecrans.md, rule 3 bis; players.md, rule 20). */
function device(): PairingDevice {
  const ratio = window.devicePixelRatio || 1;
  return { device: config.type === "web" ? "browser" : config.type, width: Math.round(window.screen.width * ratio), height: Math.round(window.screen.height * ratio) };
}

/** Asks for a code, then waits until it is typed; a new code when it expires (ecrans.md, rule 1). */
async function pair(): Promise<void> {
  const view = codeView(root, config.texts, config.address);
  for (let attempt = 0; ; ) {
    let code;
    try {
      code = await requestCode(device());
      view.show(code.code);
      view.offline(false);
      boot.ready();
      attempt = 0;
    } catch {
      view.offline(true);
      boot.ready();
      await sleep(backoffSeconds(attempt++) * 1000);
      continue;
    }
    for (;;) {
      await sleep(config.pairingPollMs);
      let paired;
      try {
        paired = await pairingStatus(code.secret);
        view.offline(false);
      } catch {
        view.offline(true);
        continue;
      }
      if (paired === null) {
        break;
      }
      if (paired) {
        try {
          localStorage.setItem(tokenKey, code.secret);
        } catch {
          // Without storage the screen works until the page is reloaded.
        }
        await forget();
        play(code.secret);
        return;
      }
    }
  }
}

/** The page opens again without network (players.md, rule 10); without https the device just needs the network. */
function keepForOffline(): void {
  if ("serviceWorker" in navigator) {
    navigator.serviceWorker.register("/player-sw.js", { scope: "/player" }).catch(() => undefined);
  }
  void navigator.storage?.persist?.().catch(() => false);
}

keepForOffline();
hideIdleCursor(
  document.documentElement,
  (listener) => document.addEventListener("mousemove", listener, { passive: true }),
  (run, ms) => window.setTimeout(run, ms),
  (id) => window.clearTimeout(id),
);
const token = savedToken();
if (token) {
  play(token);
} else {
  void pair();
}
