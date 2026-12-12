// The « Compte à rebours » element of a composition (compositions.md, rule 11 quinquies; maquettes/widgets-qr-compte-a-rebours.html): its
// title, then the time left before its moment at the company's time, in the element's font, size, colour and alignment. On the screen it
// counts alone; after the date it shows its text until midnight, or nothing.
import { countdownPace, countdownView, unitsOf, type CountdownView } from "../countdown.ts";
import { fonts, type Element } from "./page.ts";

export interface CountdownDrawing {
  /** The company's time zone (IANA): the moment is at its time. */
  zone?: string | undefined;
  /** The words of the units, « j|h|min|s|J-{0} ». */
  texts?: { CountdownUnits?: string };
  /** Nothing moves (composer, thumbnails): an element with nothing to show shows its example, paler. */
  still?: boolean;
}

function part(tag: string, css: string, text?: string): HTMLElement {
  const node = document.createElement(tag);
  node.style.cssText = css;
  if (text !== undefined) node.textContent = text;
  return node;
}

function value(view: Exclude<CountdownView, null>, size: number): HTMLElement {
  const box = part("div", `font-weight:500;font-variant-numeric:tabular-nums;letter-spacing:-0.01em;white-space:nowrap;font-size:${view.kind === "days" ? size * 1.4 : size}px;`);
  if (view.kind !== "count") {
    box.textContent = view.text;
    if (view.kind === "after") box.style.whiteSpace = "normal";
    return box;
  }
  view.parts.forEach(([number, unit], i) => {
    box.append(i > 0 ? ` ${number}` : number, part("i", "font-style:normal;font-weight:400;font-size:.55em;opacity:.8;margin-left:.06em;", unit));
  });
  return box;
}

/** Fills the element's box with the countdown, and keeps it counting while it is on the page (not in the composer). */
export function countdown(node: HTMLElement, el: Element, drawing: CountdownDrawing): void {
  const units = unitsOf(drawing.texts?.CountdownUnits);
  const font = fonts[el.font ?? "plex"] ?? fonts.plex;
  const size = el.size ?? 64;
  const align = el.align === "center" ? "center" : el.align === "right" ? "flex-end" : "flex-start";
  const colour = /^#[0-9A-Fa-f]{6}$/.test(el.color ?? "") ? el.color : "#FFFFFF";
  const fill = /^#[0-9A-Fa-f]{6}$/.test(el.fill ?? "") ? el.fill : "transparent";
  const draw = (): void => {
    const shown = countdownView(el, new Date(), drawing.zone, units);
    node.replaceChildren();
    if (!shown && !drawing.still) return;
    const view = shown ?? { kind: "count" as const, parts: [["0", units.d], ["00", units.h], ["00", units.min]] as [string, string][] };
    const box = part("div", `position:absolute;inset:0;overflow:hidden;display:flex;flex-direction:column;justify-content:center;align-items:${align};gap:${size * 0.12}px;` +
      `padding:${size * 0.3}px;box-sizing:border-box;font-family:${font.family};line-height:1.1;color:${colour};background:${fill};opacity:${shown ? 1 : 0.45};`);
    if (el.text) box.append(part("div", `font-size:${size * 0.42}px;opacity:.85;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;max-width:100%;`, el.text));
    box.append(value(view, size));
    node.append(box);
  };
  draw();
  if (drawing.still) return;
  let seen = false;
  const since = Date.now();
  const timer = setInterval(() => {
    if (node.isConnected) seen = true;
    else if (seen || Date.now() - since > 60_000) return clearInterval(timer);
    draw();
  }, countdownPace(el.display));
}
