// The page of a composition (compositions.md; ADR 0022), as the server keeps it: pure data and pure logic, tested with node --test.

export type ElementType = "text" | "shape" | "image" | "video" | "qr" | "icon" | "rss" | "weather" | "countdown";
export type FeedPresentation = "list" | "article" | "ticker";
export type Speed = "slow" | "normal" | "fast";
export type ShapeKind = "rect" | "ellipse" | "pill" | "frame" | "line" | "arrow";
export type FontKey = "plex" | "montserrat" | "merriweather" | "bebas" | "mono";

export interface Element {
  id: string;
  type: ElementType;
  x: number;
  y: number;
  w: number;
  h: number;
  rot: number;
  opacity: number;
  locked?: boolean;
  hidden?: boolean;
  text?: string;
  font?: FontKey;
  size?: number;
  weight?: number;
  italic?: boolean;
  align?: "left" | "center" | "right";
  spacing?: "tight" | "normal" | "wide";
  color?: string;
  kind?: ShapeKind;
  fill?: string;
  stroke?: number | null;
  radius?: number | null;
  media?: string | null;
  /** The address of the media, added by the server for the player. */
  src?: string;
  fit?: "fill" | "whole";
  start?: number | null;
  end?: number | null;
  url?: string;
  back?: string;
  icon?: string;
  /** Flux RSS (rule 11 ter): `url` is the feed's address, `fill` its background (none: transparent). */
  pres?: FeedPresentation;
  count?: number;
  /** Flux RSS, one article at a time: seconds per article. */
  seconds?: number;
  /** Flux RSS, on one line. */
  speed?: Speed;
  showImage?: boolean;
  showSummary?: boolean;
  showDate?: boolean;
  showSource?: boolean;
  /** Flux RSS: where the player asks for its articles, added by the server. */
  feed?: string;
  /** Météo (rule 11 quater): `text` is the place's name, `lat` and `lon` its point; nothing until a place is chosen. */
  lat?: number | null;
  lon?: number | null;
  /** Météo: « now », or « days » with the next 3 days. */
  show?: "now" | "days";
  /** Météo: « c » (°C, km/h) or « f » (°F, mph). */
  unit?: "c" | "f";
  minMax?: boolean;
  wind?: boolean;
  /** Météo: where the player asks for the forecast of its place, added by the server. */
  weather?: string;
  /** Compte à rebours (rule 11 quinquies): « 2027-03-01T09:00 » at the company's time, or empty; `text` is its title. */
  at?: string;
  display?: "dhm" | "days" | "dhms";
  after?: "hide" | "text";
  done?: string;
}

export interface Page {
  v: number;
  w: number;
  h: number;
  bg: string;
  bgMedia?: string | null;
  bgSrc?: string;
  guides?: boolean;
  els: Element[];
}

export const fonts: Readonly<Record<FontKey, { family: string; label: string; bold: boolean }>> = {
  plex: { family: '"IBM Plex Sans", system-ui, sans-serif', label: "IBM Plex Sans", bold: true },
  montserrat: { family: '"Montserrat", system-ui, sans-serif', label: "Montserrat", bold: true },
  merriweather: { family: '"Merriweather", Georgia, serif', label: "Merriweather", bold: true },
  bebas: { family: '"Bebas Neue", Impact, sans-serif', label: "Bebas Neue", bold: false },
  mono: { family: '"JetBrains Mono", Consolas, monospace', label: "JetBrains Mono", bold: true },
};

export const spacings: Readonly<Record<string, string>> = { tight: "-0.02em", normal: "0", wide: "0.1em" };

export const landscape = { w: 1920, h: 1080 } as const;
export const portrait = { w: 1080, h: 1920 } as const;

export const maxElements = 200;

export function blankPage(w = 1920, h = 1080): Page {
  return { v: 1, w, h, bg: "#FFFFFF", guides: true, els: [] };
}

/** The rounding of corners in pixels: `radius` percent of the shorter side (0 to 50). */
export function cornerOf(el: Pick<Element, "w" | "h" | "radius">): number {
  return (Math.max(0, Math.min(50, el.radius ?? 0)) / 100) * Math.min(el.w, el.h);
}

/** A link a QR code can hold: http or https. */
export function isLink(url: string | undefined): boolean {
  if (!url) return false;
  try {
    const parsed = new URL(url);
    return parsed.protocol === "http:" || parsed.protocol === "https:";
  } catch {
    return false;
  }
}

/** The page at another size (rules 3 and 23): elements keep their place in proportion, texts and strokes follow the smaller ratio. */
export function resize(page: Page, w: number, h: number): Page {
  const sx = w / page.w;
  const sy = h / page.h;
  const s = Math.min(sx, sy);
  return {
    ...page,
    w,
    h,
    els: page.els.map((el) => {
      const keepsRatio = el.type === "shape" ? el.kind === "ellipse" || el.kind === "pill" : el.type !== "rss" && el.type !== "weather" && el.type !== "countdown";
      const width = keepsRatio && el.type !== "text" ? el.w * s : el.w * sx;
      const height = keepsRatio && el.type !== "text" ? el.h * s : el.h * sy;
      const cx = (el.x + el.w / 2) * sx;
      const cy = (el.y + el.h / 2) * sy;
      const next: Element = { ...el, x: round(cx - width / 2), y: round(cy - height / 2), w: round(width), h: round(height) };
      if (el.size !== undefined) next.size = round(el.size * s);
      if (typeof el.stroke === "number") next.stroke = Math.max(1, round(el.stroke * s));
      return next;
    }),
  };
}

/** The colours used on the page, the background first, each once (rule 13). */
export function coloursOf(page: Page): string[] {
  const seen: string[] = [];
  const add = (colour: string | undefined) => {
    if (colour && /^#[0-9A-F]{6}$/i.test(colour) && !seen.includes(colour.toUpperCase())) seen.push(colour.toUpperCase());
  };
  add(page.bg);
  page.els.forEach((el) => {
    add(el.color);
    add(el.fill);
    add(el.back);
  });
  return seen;
}

/** The fonts the page writes with, to load them before showing it. */
export function fontsOf(page: Page): string[] {
  return [...new Set(page.els.filter((el) => (el.type === "text" || el.type === "rss" || el.type === "weather" || el.type === "countdown") && !el.hidden).map((el) => fonts[el.font ?? "plex"]?.family ?? fonts.plex.family))];
}

/** The addresses of the media the page shows, for the player to keep them. */
export function sourcesOf(page: Page): string[] {
  return [...new Set([page.bgSrc, ...page.els.map((el) => el.src)].filter((src): src is string => !!src))];
}

/** The feeds the page reads on the player. */
export function feedsOfPage(page: Page): string[] {
  return [...new Set(page.els.filter((el) => el.type === "rss" && !el.hidden).map((el) => el.feed).filter((feed): feed is string => !!feed))];
}

/** The forecasts the page shows on the player. */
export function weathersOfPage(page: Page): string[] {
  return [...new Set(page.els.filter((el) => el.type === "weather" && !el.hidden).map((el) => el.weather).filter((url): url is string => !!url))];
}

export function round(value: number): number {
  return Math.round(value * 100) / 100;
}
