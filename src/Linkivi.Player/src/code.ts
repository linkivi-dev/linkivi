// The code screen (ecrans.md, rule 1; players.md, rule 5): the code in big, the instruction, the address, and a QR code
// that opens « Connecter un écran » with the code already typed (players.md, rule 5 bis).
import type { Texts } from "./config.ts";
import { qrSvg } from "./qr.ts";
import { formatCode } from "./schedule.ts";
import { element, wordmark } from "./views.ts";

export interface CodeView {
  show(code: string): void;
  offline(isOffline: boolean): void;
}

export { qrSvg };

/** The address a phone opens by scanning the code: the Screens page of the server that serves this player. */
export function connectLink(origin: string, code: string): string {
  return `${origin}/screens?connect=true&code=${encodeURIComponent(code)}`;
}

/** « No Internet connection » when the server does not answer; the QR code is hidden then, as it would lead nowhere. */
export function codeView(root: HTMLElement, texts: Texts, address: string, origin = location.origin): CodeView {
  const screen = element("section", "code-screen");
  const side = element("div", "code-side");
  const digits = element("div", "digits");
  const instruction = element("p", "instruction", texts.CodeInstruction);
  const where = element("span", "address", address);
  const offline = element("span", "offline-line", texts.NoConnection);
  offline.hidden = true;
  side.append(wordmark(), digits, instruction, where, offline);
  const qr = element("figure", "code-qr");
  const picture = element("div", "qr-picture");
  qr.append(picture, element("figcaption", "", texts.ScanCode));
  qr.hidden = true;
  screen.append(side, qr);
  root.replaceChildren(screen);
  return {
    show(code) {
      digits.textContent = formatCode(code);
      picture.innerHTML = qrSvg(connectLink(origin, code));
      picture.dataset["link"] = connectLink(origin, code);
      screen.classList.add("has-code");
      qr.hidden = screen.classList.contains("is-offline");
    },
    offline(isOffline) {
      offline.hidden = !isOffline;
      screen.classList.toggle("is-offline", isOffline);
      qr.hidden = isOffline || !screen.classList.contains("has-code");
    },
  };
}
