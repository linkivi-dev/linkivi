// The web player (spec players.md): the code until someone types it, then the screen.
import "./player.css";
import { pairingStatus, requestCode } from "./api.ts";
import { readConfig } from "./config.ts";
import { backoffSeconds } from "./schedule.ts";
import { Session } from "./session.ts";
import { codeView } from "./views.ts";

const tokenKey = "linkivi.screen-token";
const config = readConfig();
const root = document.getElementById("player") as HTMLElement;
const sleep = (ms: number) => new Promise<void>((resolve) => window.setTimeout(resolve, ms));

function savedToken(): string | null {
  try {
    return localStorage.getItem(tokenKey);
  } catch {
    return null;
  }
}

function play(token: string): void {
  new Session(root, token, config, () => {
    try {
      localStorage.removeItem(tokenKey);
    } catch {
      // Nothing kept: the device asks for a code anyway.
    }
    void pair();
  }).run();
}

/** Asks for a code, then waits until it is typed; a new code when it expires (ecrans.md, rule 1). */
async function pair(): Promise<void> {
  const view = codeView(root, config.texts, config.address);
  for (let attempt = 0; ; ) {
    let code;
    try {
      code = await requestCode();
      view.show(code.code);
      view.offline(false);
      attempt = 0;
    } catch {
      view.offline(true);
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
        play(code.secret);
        return;
      }
    }
  }
}

const token = savedToken();
if (token) {
  play(token);
} else {
  void pair();
}
