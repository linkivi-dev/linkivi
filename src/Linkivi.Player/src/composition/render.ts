// The one engine that draws a composition (ADR 0022): the composer, the previews of the back-office and the player use it.
// A page is drawn at its own size in pixels (1920 × 1080…) and scaled to its box by a transformation.
import qrcode from "qrcode-generator";
import { icons } from "./icons.ts";
import { cornerOf, fonts, isLink, spacings, type Element, type Page } from "./page.ts";
import { rss, type RssDrawing } from "./rss.ts";
import { countdown } from "./countdown.ts";
import { weather, type WeatherDrawing } from "./weather.ts";

export interface DrawOptions extends RssDrawing, WeatherDrawing {
  /** The feed's words, and the units of a countdown (« j|h|min|s|J-{0} »). */
  texts?: RssDrawing["texts"] & { CountdownUnits?: string };
  /** The address of a media of the page (an element's or the background's); null when it has none. */
  source?: (media: string | null | undefined, src: string | undefined) => string | null;
  /** Videos show their first image and do not play (composer, thumbnails). */
  still?: boolean;
}

const svgNs = "http://www.w3.org/2000/svg";

/** A colour « #RRGGBB », or the fallback: nothing else reaches a style or a drawing. */
export function hex(colour: string | undefined | null, fallback: string): string {
  return colour && /^#[0-9A-Fa-f]{6}$/.test(colour) ? colour : fallback;
}

function num(value: number | undefined | null, fallback: number): number {
  return typeof value === "number" && Number.isFinite(value) ? value : fallback;
}

function box(tag: string, className: string): HTMLElement {
  const node = document.createElement(tag);
  node.className = className;
  return node;
}

function svg(width: number, height: number, inner: string, extra = ""): SVGSVGElement {
  const node = document.createElementNS(svgNs, "svg");
  node.setAttribute("viewBox", `0 0 ${width} ${height}`);
  node.setAttribute("preserveAspectRatio", "none");
  node.setAttribute("width", "100%");
  node.setAttribute("height", "100%");
  if (extra) node.setAttribute("style", extra);
  node.innerHTML = inner;
  return node;
}

function defaultSource(_media: string | null | undefined, src: string | undefined): string | null {
  return src ?? null;
}

/** The whole page: background, then the elements from the back to the front. */
export function drawPage(page: Page, options: DrawOptions = {}): HTMLElement {
  const root = box("div", "cx-page");
  root.style.cssText = `position:relative;width:${num(page.w, 1920)}px;height:${num(page.h, 1080)}px;overflow:hidden;background:${hex(page.bg, "#FFFFFF")};transform-origin:0 0;`;
  const background = (options.source ?? defaultSource)(page.bgMedia, page.bgSrc);
  if (background) {
    const image = box("div", "cx-bg");
    image.style.cssText = "position:absolute;inset:0;background:center / cover no-repeat;";
    image.style.backgroundImage = `url("${background.replace(/"/g, "%22")}")`;
    root.append(image);
  }
  page.els.forEach((el) => {
    if (!el.hidden) root.append(drawElement(el, options));
  });
  return root;
}

/** One element at its place: its box, turned, then what its type draws inside. */
export function drawElement(el: Element, options: DrawOptions = {}): HTMLElement {
  const node = box("div", `cx-el cx-${el.type}`);
  node.dataset.id = el.id;
  node.style.cssText = `position:absolute;left:${num(el.x, 0)}px;top:${num(el.y, 0)}px;width:${num(el.w, 1)}px;height:${num(el.h, 1)}px;` +
    `transform:rotate(${num(el.rot, 0)}deg);opacity:${num(el.opacity, 1)};`;
  fill(node, el, options);
  return node;
}

/** Draws again what the element shows, keeping its box (the composer changes one setting). */
export function fill(node: HTMLElement, el: Element, options: DrawOptions = {}): void {
  node.replaceChildren();
  switch (el.type) {
    case "text":
      text(node, el);
      break;
    case "shape":
      shape(node, el);
      break;
    case "image":
    case "video":
      media(node, el, options);
      break;
    case "qr":
      node.append(qr(el));
      break;
    case "rss":
      rss(node, el, options);
      break;
    case "weather":
      weather(node, el, options);
      break;
    case "countdown":
      countdown(node, el, options);
      break;
    case "icon":
      node.append(svg(24, 24, icons[el.icon ?? ""] ?? icons["star"] ?? "", `fill:none;stroke:${hex(el.color, "#0B1F3A")};stroke-width:1.75;stroke-linecap:round;stroke-linejoin:round;overflow:visible`));
      node.firstElementChild!.setAttribute("preserveAspectRatio", "xMidYMid meet");
      break;
  }
}

function text(node: HTMLElement, el: Element): void {
  const font = fonts[el.font ?? "plex"] ?? fonts.plex;
  node.style.height = "auto";
  node.style.minHeight = "1px";
  const inner = box("div", "cx-words");
  inner.style.cssText = `font-family:${font.family};font-size:${num(el.size, 56)}px;font-weight:${font.bold && el.weight === 700 ? 700 : 400};` +
    `font-style:${el.italic ? "italic" : "normal"};text-align:${el.align === "center" || el.align === "right" ? el.align : "left"};letter-spacing:${spacings[el.spacing ?? "normal"] ?? "0"};` +
    `color:${hex(el.color, "#0B1F3A")};line-height:1.15;white-space:pre-wrap;overflow-wrap:break-word;`;
  inner.textContent = el.text ?? "";
  node.append(inner);
}

function shape(node: HTMLElement, el: Element): void {
  const colour = hex(el.fill, "#2F6FAD");
  const stroke = num(el.stroke, 8);
  if (el.kind === "line" || el.kind === "arrow") {
    const head = Math.min(el.h * 0.9, Math.max(stroke * 3, el.h * 0.5));
    const mid = el.h / 2;
    const shaftEnd = el.kind === "arrow" ? Math.max(0, el.w - head * 0.8) : el.w;
    let inner = `<line x1="0" y1="${mid}" x2="${shaftEnd}" y2="${mid}" stroke="${colour}" stroke-width="${stroke}" stroke-linecap="${el.kind === "arrow" ? "butt" : "round"}"/>`;
    if (el.kind === "arrow") {
      inner += `<path d="M${el.w - head} ${mid - head / 2} L${el.w} ${mid} L${el.w - head} ${mid + head / 2} Z" fill="${colour}"/>`;
    }
    node.append(svg(el.w, el.h, inner, "overflow:visible"));
    return;
  }
  const part = box("div", "cx-shape");
  const radius = el.kind === "ellipse" ? "50%" : el.kind === "pill" ? `${Math.min(el.w, el.h) / 2}px` : `${cornerOf(el)}px`;
  part.style.cssText = `width:100%;height:100%;border-radius:${radius};box-sizing:border-box;` +
    (el.kind === "frame" ? `border:${stroke}px solid ${colour};background:transparent;` : `background:${colour};`);
  node.append(part);
}

function media(node: HTMLElement, el: Element, options: DrawOptions): void {
  const source = (options.source ?? defaultSource)(el.media, el.src);
  const corner = `${cornerOf(el)}px`;
  if (!source) {
    const empty = box("div", "cx-empty");
    empty.style.cssText = `width:100%;height:100%;border-radius:${corner};background:#C5CED9;display:grid;place-items:center;`;
    empty.append(svg(24, 24, icons[el.type === "video" ? "play" : "image"] ?? "", "width:20%;height:20%;fill:none;stroke:#5A6B80;stroke-width:1.5"));
    empty.firstElementChild!.setAttribute("preserveAspectRatio", "xMidYMid meet");
    node.append(empty);
    return;
  }
  const fit = el.fit === "whole" ? "contain" : "cover";
  if (el.type === "image") {
    const image = document.createElement("img");
    image.alt = "";
    image.draggable = false;
    image.src = source;
    image.style.cssText = `display:block;width:100%;height:100%;object-fit:${fit};border-radius:${corner};`;
    node.append(image);
    return;
  }
  const video = document.createElement("video");
  video.muted = true;
  video.playsInline = true;
  video.loop = el.end == null && !el.start;
  video.preload = "auto";
  video.style.cssText = `display:block;width:100%;height:100%;object-fit:${fit};border-radius:${corner};`;
  const start = el.start ?? 0;
  video.src = source;
  video.addEventListener("loadedmetadata", () => {
    video.currentTime = start;
  });
  if (!options.still) {
    video.autoplay = true;
    video.addEventListener("timeupdate", () => {
      if (el.end != null && video.currentTime >= el.end) video.currentTime = start;
    });
    video.addEventListener("ended", () => {
      video.currentTime = start;
      void video.play().catch(() => undefined);
    });
  }
  node.append(video);
}

/** The QR code of the link, in its colours; a missing or wrong link shows a crossed box (rule 11). */
export function qr(el: Pick<Element, "url" | "color" | "back">): SVGSVGElement {
  const dark = hex(el.color, "#0B1F3A");
  const light = hex(el.back, "#FFFFFF");
  if (!isLink(el.url)) {
    return svg(100, 100, `<rect width="100" height="100" fill="${light}" stroke="${dark}" stroke-width="2"/><path d="M0 0L100 100M100 0L0 100" stroke="${dark}" stroke-width="2"/>`);
  }
  const code = qrcode(0, "M");
  code.addData(asciiLink(el.url ?? ""));
  code.make();
  const count = code.getModuleCount();
  const margin = 2;
  const size = count + margin * 2;
  let path = "";
  for (let row = 0; row < count; row++) {
    for (let col = 0; col < count; col++) {
      if (code.isDark(row, col)) path += `M${col + margin} ${row + margin}h1v1h-1z`;
    }
  }
  const node = svg(size, size, `<rect width="${size}" height="${size}" fill="${light}"/><path d="${path}" fill="${dark}"/>`);
  node.setAttribute("preserveAspectRatio", "xMidYMid meet");
  node.setAttribute("shape-rendering", "crispEdges");
  return node;
}

/**
 * Scales a drawn page into its box, centred (whole page shown); returns the scale. With <near>, a page whose shape is within 10 % of the
 * box fills it, its edges cut, instead of showing bands (compositions.md, rule 2 quater).
 */
export function fitInto(root: HTMLElement, page: Page, width: number, height: number, near = false): number {
  const close = near && width > 0 && height > 0 && Math.abs(page.w / page.h / (width / height) - 1) <= 0.1 + 1e-9;
  const scale = (close ? Math.max : Math.min)(width / page.w, height / page.h);
  root.style.position = "absolute";
  root.style.left = `${(width - page.w * scale) / 2}px`;
  root.style.top = `${(height - page.h * scale) / 2}px`;
  root.style.transform = `scale(${scale})`;
  return scale;
}

/** Waits (2 s at most) for the fonts of the page, so that its texts never show in another font first. */
export async function fontsReady(families: readonly string[]): Promise<void> {
  if (typeof document === "undefined" || !document.fonts) return;
  const loads = families.reduce<Promise<unknown>[]>((all, family) => all.concat([400, 700].map((weight) => document.fonts.load(`${weight} 40px ${family}`).catch(() => []))), []);
  await Promise.race([Promise.all(loads), new Promise((resolve) => setTimeout(resolve, 2000))]);
}

/** A link written in ASCII (Punycode, %XX), so that every phone opens the same address; any other text as it is. */
function asciiLink(text: string): string {
  try {
    return new URL(text).href;
  } catch {
    return text;
  }
}
