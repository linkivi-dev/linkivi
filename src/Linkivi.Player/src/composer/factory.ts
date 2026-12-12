// The elements the left rail adds (compositions.md, rules 5, 9 to 11), at a size that suits the page.
import { resize, round, type Element, type Page, type ShapeKind } from "../composition/page.ts";

export type TextKind = "title" | "subtitle" | "body";

export interface MediaItem {
  id: string;
  name: string;
  w: number;
  h: number;
  video: boolean;
  duration: number;
}

export const textSizes: Readonly<Record<TextKind, number>> = { title: 96, subtitle: 56, body: 36 };

/** The six arrows of the « Éléments » tab: an arrow turned. */
export const arrows: readonly number[] = [0, 180, -90, 90, -45, 45];

/** The palette of the charte, after the colours of the page (rule 13). */
export const palette: readonly string[] = ["#0B1F3A", "#FFFFFF", "#2F6FAD", "#1E8E5A", "#F2A81D", "#C8372D", "#7B5CC4", "#000000"];

/** True for a colour on which white reads better than dark blue. */
export function isDark(colour: string): boolean {
  if (!/^#[0-9A-Fa-f]{6}$/.test(colour)) return false;
  const [r, g, b] = [1, 3, 5].map((i) => parseInt(colour.slice(i, i + 2), 16) / 255) as [number, number, number];
  return 0.2126 * r + 0.7152 * g + 0.0722 * b < 0.5;
}

/** The colour of a text or an icon put on this page. */
export function inkFor(page: Page): string {
  return isDark(page.bg) && !page.bgMedia ? "#FFFFFF" : "#0B1F3A";
}

/** How much larger than 1920 × 1080 the page is, so that what is added keeps its look on every format. */
export function unitOf(page: Page): number {
  return Math.min(page.w, page.h) / 1080;
}

function base(id: string, type: Element["type"], w: number, h: number, page: Page): Element {
  return { id, type, x: round((page.w - w) / 2), y: round((page.h - h) / 2), w: round(w), h: round(h), rot: 0, opacity: 1 };
}

export function makeText(id: string, kind: TextKind, words: string, page: Page): Element {
  const u = unitOf(page);
  const size = round(textSizes[kind] * u);
  const w = Math.min(page.w * 0.8, (kind === "body" ? 1000 : 1200) * u);
  return { ...base(id, "text", w, size * 1.15, page), text: words, font: "plex", size, weight: kind === "title" ? 700 : 400, align: "left", spacing: "normal", color: inkFor(page) };
}

export const shapeKinds: readonly ShapeKind[] = ["rect", "rect", "ellipse", "pill", "frame", "line"];

/** A shape of the grid: index 1 is the rounded rectangle. */
export function makeShape(id: string, kind: ShapeKind, page: Page, rounded = false): Element {
  const u = unitOf(page);
  const sizes: Record<ShapeKind, [number, number]> = { rect: [480, 320], ellipse: [360, 360], pill: [480, 160], frame: [480, 320], line: [480, 16], arrow: [400, 80] };
  const [w, h] = sizes[kind];
  const el: Element = { ...base(id, "shape", w * u, h * u, page), kind, fill: kind === "frame" || kind === "line" || kind === "arrow" ? inkFor(page) : "#2F6FAD" };
  if (kind === "frame" || kind === "line" || kind === "arrow") el.stroke = round((kind === "arrow" ? 12 : 8) * u);
  if (kind === "rect") el.radius = rounded ? 12 : 0;
  return el;
}

export function makeArrow(id: string, turn: number, page: Page): Element {
  return { ...makeShape(id, "arrow", page), rot: turn };
}

export function makeQr(id: string, page: Page): Element {
  const side = 300 * unitOf(page);
  return { ...base(id, "qr", side, side, page), url: "", color: "#0B1F3A", back: "#FFFFFF" };
}

export function makeIcon(id: string, name: string, page: Page): Element {
  const side = 200 * unitOf(page);
  return { ...base(id, "icon", side, side, page), icon: name, color: inkFor(page) };
}

/** A Flux RSS element (rule 11 ter): the list of titles, half the page wide, written like a body text in the page's ink. */
export function makeRss(id: string, page: Page): Element {
  const u = unitOf(page);
  const w = Math.min(page.w * 0.9, 900 * u);
  const h = Math.min(page.h * 0.9, 640 * u);
  return { ...base(id, "rss", w, h, page), url: "", pres: "list", count: 5, seconds: 10, speed: "normal", showImage: true, showSummary: false, showDate: true, showSource: false,
    font: "plex", size: round(40 * u), align: "left", color: inkFor(page) };
}

/** A Météo element (rule 11 quater): waits for its place; the sky and the temperature now, in the page's ink. */
export function makeWeather(id: string, page: Page): Element {
  const u = unitOf(page);
  return { ...base(id, "weather", Math.min(page.w * 0.9, 520 * u), Math.min(page.h * 0.9, 300 * u), page), text: "", lat: null, lon: null, show: "now", unit: "c",
    minMax: true, wind: false, font: "plex", size: round(48 * u), align: "left", color: inkFor(page) };
}

/** A Compte à rebours element (rule 11 quinquies): IBM Plex Sans 64 px in the page's ink, aligned left, on a transparent background, waiting for its date. */
export function makeCountdown(id: string, page: Page): Element {
  const u = unitOf(page);
  return { ...base(id, "countdown", Math.min(page.w * 0.9, 640 * u), Math.min(page.h * 0.9, 200 * u), page), text: "", at: "", display: "dhm", after: "hide", done: "",
    font: "plex", size: round(64 * u), align: "left", color: inkFor(page) };
}

/** An image or a video of the library, half the page at most, in its own proportions. */
export function makeMedia(id: string, media: MediaItem, page: Page): Element {
  const ratio = media.w > 0 && media.h > 0 ? media.w / media.h : 16 / 9;
  let w = page.w * 0.5;
  let h = w / ratio;
  if (h > page.h * 0.6) {
    h = page.h * 0.6;
    w = h * ratio;
  }
  return { ...base(id, media.video ? "video" : "image", w, h, page), media: media.id, fit: "fill", radius: 0 };
}

/** The element set at (x, y), its centre there, kept inside the page. */
export function placeAt(el: Element, x: number, y: number, page: Page): Element {
  const left = Math.max(0, Math.min(page.w - el.w, x - el.w / 2));
  const top = Math.max(0, Math.min(page.h - el.h, y - el.h / 2));
  return { ...el, x: round(left), y: round(top) };
}

/** The box that fills the page, for an image kept in its proportions it covers it (rule 8, « Remplir la page »). */
export function fillPage(page: Page): Pick<Element, "x" | "y" | "w" | "h" | "rot"> {
  return { x: 0, y: 0, w: page.w, h: page.h, rot: 0 };
}

/** The page before and after the last change of format; going back untouched gives the very page again. */
export interface Reformat {
  before: Page;
  after: string;
}

/** The page at another format (rule 3); back to the previous format with nothing changed meanwhile, the elements find their own size again. */
export function reformat(page: Page, w: number, h: number, last: Reformat | null): Page {
  if (last && last.before.w === w && last.before.h === h && JSON.stringify(page) === last.after) {
    return JSON.parse(JSON.stringify(last.before)) as Page;
  }
  return resize(page, w, h);
}
