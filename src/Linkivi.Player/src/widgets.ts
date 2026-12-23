// The widgets laid over what the screen shows (players.md, rule 19; applications.md, rules 22 to 27): the corners float over the
// picture, a band takes its own room and the picture shrinks; the clock keeps the company's time without network; hidden in standby.
import type { components } from "./contract.ts";
import { countdownPace, countdownView, unitsOf, type CountdownView } from "./countdown.ts";
import type { News } from "./feed/news.ts";
import { refreshMs } from "./feed/when.ts";
import { isQrLink, qrSvg } from "./qr.ts";
import { weatherView, type Forecast, type WeatherView } from "./weather/forecast.ts";
import { skyIcon } from "./weather/sky.ts";

export type Widget = components["schemas"]["PlayerWidget"];

/** Distance a scrolling text runs each second, in hundredths of the smaller side of the screen. */
const rates: Record<string, number> = { slow: 8, normal: 13, fast: 20 };

/** The messages of a scrolling text, one per line, joined on a single line. */
export function tickerLine(text: string | null | undefined): string {
  return (text ?? "")
    .split("\n")
    .map((line) => line.trim())
    .filter((line) => line.length > 0)
    .join("   •   ");
}

/** The latest titles of a feed for a Flux RSS widget (applications.md, rule 59): `count` of them, with the time of each when asked. */
export function feedLine(news: News | null, count: number | null | undefined, separator: string | null | undefined, time: boolean | null | undefined, zone?: string, lang?: string): string {
  const mark = separator === "dash" ? "—" : separator === "bar" ? "|" : "•";
  return (news?.articles ?? [])
    .slice(0, Math.max(1, count ?? 10))
    .map((article) => {
      if (!time || !article.date) return article.title;
      const at = new Intl.DateTimeFormat(lang, { hour: "2-digit", minute: "2-digit", hourCycle: "h23", timeZone: zone || undefined }).format(new Date(article.date));
      return `${at}  ${article.title}`;
    })
    .join(`   ${mark}   `);
}

/** The bands the widgets take: the content shrinks by as much (rule 19). */
export function bandsOf(widgets: readonly Widget[]): { top: boolean; bottom: boolean } {
  return { top: widgets.some((w) => w.place === "band-top"), bottom: widgets.some((w) => w.place === "band-bottom") };
}

/** Seconds for one run of a text `width` pixels wide on a screen whose smaller side is `side` pixels, at least 4. */
export function runSeconds(width: number, side: number, speed: string | null | undefined): number {
  const rate = ((rates[speed ?? ""] ?? rates.normal) * side) / 100;
  return rate > 0 ? Math.max(4, width / rate) : 30;
}

export interface ClockText {
  time: string;
  date: string;
  hour: number;
  minute: number;
}

/** The time and the date of a clock, at the company's time `zone` (IANA), in the device's language. */
export function clockText(widget: Widget, now: Date, zone: string | undefined, lang?: string): ClockText {
  const timeZone = zone || undefined;
  const time = new Intl.DateTimeFormat(
    lang,
    widget.hour24 === false
      ? { hour: "numeric", minute: "2-digit", hour12: true, timeZone }
      : { hour: "2-digit", minute: "2-digit", hourCycle: "h23", timeZone },
  ).format(now);
  const date =
    widget.date === "none"
      ? ""
      : new Intl.DateTimeFormat(
          lang,
          widget.date === "long"
            ? { weekday: "long", day: "numeric", month: "long", timeZone }
            : { weekday: "short", day: "numeric", month: "short", timeZone },
        ).format(now);
  const [hour, minute] = new Intl.DateTimeFormat("en-GB", { hour: "2-digit", minute: "2-digit", hourCycle: "h23", timeZone })
    .format(now)
    .split(":")
    .map(Number);
  return { time, date, hour, minute };
}

function node(tag: string, className: string, text?: string): HTMLElement {
  const element = document.createElement(tag);
  element.className = className;
  if (text !== undefined) element.textContent = text;
  return element;
}

const svg = "http://www.w3.org/2000/svg";

function dial(): SVGSVGElement {
  const face = document.createElementNS(svg, "svg");
  face.setAttribute("class", "wd-dial");
  face.setAttribute("viewBox", "0 0 100 100");
  const circle = document.createElementNS(svg, "circle");
  [["cx", "50"], ["cy", "50"], ["r", "46"]].forEach(([k, v]) => circle.setAttribute(k, v));
  face.append(circle);
  for (const [name, length] of [["h", "26"], ["m", "14"]]) {
    const hand = document.createElementNS(svg, "line");
    [["class", name], ["x1", "50"], ["y1", "50"], ["x2", "50"], ["y2", length]].forEach(([k, v]) => hand.setAttribute(k, v));
    face.append(hand);
  }
  return face;
}

/** The weather of a widget: sky, temperature and place, lowest and highest, wind, then each next day with its own sky. */
export function weatherBox(view: WeatherView, label: string | null | undefined): HTMLElement {
  const box = node("span", "wd-weather");
  const sky = (name: string, night: boolean) => {
    const holder = node("span", "wd-icon");
    holder.innerHTML = skyIcon(name, night);
    return holder;
  };
  const column = node("span", "wd-col");
  column.append(node("b", "wd-temp", view.temperature));
  const place = (label ?? "").trim();
  if (place) column.append(node("small", "wd-where", place));
  const present = node("span", "wd-now");
  present.append(sky(view.sky, view.night), column);
  const side = node("span", "wd-side");
  if (view.min !== null && view.max !== null) {
    const range = node("span", "wd-minmax");
    range.append(node("span", "", `↓ ${view.min}`), node("span", "", `↑ ${view.max}`));
    side.append(range);
  }
  if (view.wind) side.append(node("span", "wd-wind", view.wind));
  if (side.childElementCount > 0) present.append(side);
  box.append(present);
  if (view.days.length > 0) {
    const days = node("span", "wd-days");
    for (const day of view.days) {
      const item = node("span", "wd-day");
      item.append(node("small", "", day.name), sky(day.sky, false), node("b", "", day.max));
      days.append(item);
    }
    box.append(days);
  }
  return box;
}

/** The time left of a countdown, its numbers each followed by its unit; the text after the date; or the days left. */
export function countdownBox(view: Exclude<CountdownView, null>, title: string | null | undefined): HTMLElement {
  const box = node("span", "wd-countdown");
  const words = (title ?? "").trim();
  if (words) box.append(node("small", "wd-cd-title", words));
  const value = node("b", `wd-cd-value${view.kind === "days" ? " is-days" : view.kind === "after" ? " is-after" : ""}`);
  if (view.kind === "count") {
    view.parts.forEach(([number, unit], i) => value.append(i > 0 ? ` ${number}` : number, node("i", "", unit)));
  } else {
    value.textContent = view.text;
  }
  box.append(value);
  return box;
}

/** A QR code, black on white whatever the look, with its text under it (applications.md, rule 80). */
export function qrBox(box: HTMLElement, link: string | null | undefined, text: string | null | undefined): void {
  const square = node("span", "wd-qr");
  square.innerHTML = isQrLink(link) ? qrSvg(link!, "#000") : "";
  box.append(square);
  const words = (text ?? "").trim();
  if (words) box.append(node("small", "wd-qr-text", words));
}

/** The layer of widgets of the stage. */
export class WidgetLayer {
  private readonly stage: HTMLElement;
  private readonly layer: HTMLElement;
  private widgets: readonly Widget[] = [];
  private zone: string | undefined;
  private timer: number | undefined;
  private feedTimer: number | undefined;
  private news: ((url: string) => Promise<News | null>) | undefined;
  private weatherTimer: number | undefined;
  private forecast: ((url: string) => Promise<Forecast | null>) | undefined;
  private units = unitsOf(undefined);
  private countTimer: number | undefined;

  constructor(stage: HTMLElement) {
    this.stage = stage;
    this.layer = node("div", "widgets");
    stage.append(this.layer);
    window.addEventListener("resize", () => this.pace());
  }

  /** Lays the published widgets; nothing changes when they are the same. */
  show(widgets: readonly Widget[] | null | undefined, zone: string | null | undefined, news?: (url: string) => Promise<News | null>, forecast?: (url: string) => Promise<Forecast | null>, units?: string): void {
    const next = widgets ?? [];
    if (units !== undefined) this.units = unitsOf(units);
    this.news = news ?? this.news;
    this.forecast = forecast ?? this.forecast;
    if (JSON.stringify(next) === JSON.stringify(this.widgets) && (zone ?? undefined) === this.zone) {
      return;
    }
    this.widgets = next;
    this.zone = zone ?? undefined;
    this.layer.replaceChildren(...next.map((widget) => this.draw(widget)));
    this.band();
    window.clearInterval(this.feedTimer);
    if (next.some((w) => w.kind === "rss")) {
      void this.feeds();
      this.feedTimer = window.setInterval(() => void this.feeds(), Math.min(refreshMs, 60_000));
    }
    window.clearInterval(this.weatherTimer);
    if (next.some((w) => w.kind === "weather")) {
      void this.weathers();
      this.weatherTimer = window.setInterval(() => void this.weathers(), 60_000);
    }
    window.clearInterval(this.countTimer);
    const counts = next.filter((w) => w.kind === "countdown");
    if (counts.length > 0) {
      this.count();
      this.countTimer = window.setInterval(() => this.count(), Math.min(...counts.map((w) => countdownPace(w.display))));
    }
    window.clearInterval(this.timer);
    if (next.some((w) => w.kind === "clock")) {
      this.tick();
      this.timer = window.setInterval(() => this.tick(), 5000);
    }
    window.requestAnimationFrame(() => this.pace());
  }

  /** The bands of the widgets shown: a feed without titles leaves its band to the content (rule 52). */
  private band(): void {
    const shown = this.widgets.filter((_, i) => !(this.layer.children[i] as HTMLElement | undefined)?.hidden);
    const bands = bandsOf(shown);
    this.stage.classList.toggle("band-top", bands.top);
    this.stage.classList.toggle("band-bottom", bands.bottom);
  }

  /** The titles of each feed widget, asked again when due (rule 51); hidden while its feed gives none. */
  private async feeds(): Promise<void> {
    const lang = document.documentElement.lang || navigator.language;
    const boxes = [...this.layer.children] as (HTMLElement & { widget?: Widget })[];
    for (const box of boxes) {
      const widget = box.widget;
      if (widget?.kind !== "rss" || !widget.feed || !this.news) continue;
      const line = feedLine(await this.news(widget.feed), widget.count, widget.separator, widget.time, this.zone, lang);
      const text = box.querySelector<HTMLElement>(".wd-run > span");
      if (text && text.textContent !== line) text.textContent = line;
      box.hidden = line.length === 0;
    }
    this.band();
    this.pace();
  }

  /**
   * The sky and the temperatures of each weather widget at the current hour, its forecast asked again when due (applications.md,
   * rules 66 to 69); hidden while it has no forecast for the current hour.
   */
  private async weathers(): Promise<void> {
    const lang = document.documentElement.lang || navigator.language;
    const boxes = [...this.layer.children] as (HTMLElement & { widget?: Widget })[];
    for (const box of boxes) {
      const widget = box.widget;
      if (widget?.kind !== "weather" || !widget.weather || !this.forecast) continue;
      const view = weatherView(widget, await this.forecast(widget.weather), new Date(), this.zone, lang);
      box.hidden = view === null;
      if (view) box.replaceChildren(weatherBox(view, widget.label));
    }
    this.band();
  }

  private draw(widget: Widget): HTMLElement {
    const band = widget.place.startsWith("band");
    const box = node("div", band ? `wd-band wd-${widget.place} wd-${widget.look}${widget.align ? ` wd-align-${widget.align}` : ""}` : `wd-corner wd-${widget.place} wd-${widget.size} wd-${widget.look}`);
    box.dataset.wd = widget.kind;
    if (widget.kind === "rss") {
      const label = (widget.label ?? "").trim();
      box.append(label ? node("b", "wd-label", label) : node("b", "wd-label wd-rss-badge", "RSS"));
      const run = node("span", "wd-run");
      const text = node("span", "");
      text.dataset.speed = widget.speed ?? "normal";
      run.append(text);
      box.append(run);
      box.hidden = true;
      (box as HTMLElement & { widget?: Widget }).widget = widget;
    } else if (widget.kind === "ticker") {
      const label = (widget.label ?? "").trim();
      if (label) box.append(node("b", "wd-label", label));
      const run = node("span", "wd-run");
      const text = node("span", "", tickerLine(widget.text));
      text.dataset.speed = widget.speed ?? "normal";
      run.append(text);
      box.append(run);
    } else if (widget.kind === "weather") {
      box.hidden = true;
      (box as HTMLElement & { widget?: Widget }).widget = widget;
    } else if (widget.kind === "qrcode") {
      box.classList.add("wd-stack");
      qrBox(box, widget.link, widget.text);
    } else if (widget.kind === "countdown") {
      box.hidden = true;
      (box as HTMLElement & { widget?: Widget }).widget = widget;
    } else if (widget.kind === "clock") {
      const clock = node("span", "wd-clock");
      clock.dataset.face = widget.face ?? "digital";
      const column = node("span", "wd-col");
      column.append(node("b", "wd-time"), node("small", "wd-date"));
      clock.append(dial(), column);
      box.append(clock);
      (box as HTMLElement & { widget?: Widget }).widget = widget;
    } else {
      box.append(node("span", "wd-text", widget.text ?? ""));
    }
    return box;
  }

  /** Each countdown at the present moment (rule 82); hidden when it has nothing to show (after the date). */
  private count(): void {
    const now = new Date();
    this.layer.querySelectorAll<HTMLElement & { widget?: Widget }>("[data-wd=countdown]").forEach((box) => {
      if (!box.widget) return;
      const view = countdownView(box.widget, now, this.zone, this.units);
      box.hidden = view === null;
      if (view) box.replaceChildren(countdownBox(view, box.widget.text));
    });
    this.band();
  }

  private tick(): void {
    const now = new Date();
    const lang = document.documentElement.lang || navigator.language;
    this.layer.querySelectorAll<HTMLElement & { widget?: Widget }>("[data-wd=clock]").forEach((box) => {
      if (!box.widget) return;
      const { time, date, hour, minute } = clockText(box.widget, now, this.zone, lang);
      box.querySelector(".wd-time")!.textContent = time;
      box.querySelector(".wd-date")!.textContent = date;
      box.querySelector(".h")?.setAttribute("transform", `rotate(${(hour % 12) * 30 + minute / 2} 50 50)`);
      box.querySelector(".m")?.setAttribute("transform", `rotate(${minute * 6} 50 50)`);
    });
  }

  /** The same distance each second, whatever the length of the text. */
  private pace(): void {
    const side = Math.min(this.stage.clientWidth, this.stage.clientHeight);
    this.layer.querySelectorAll<HTMLElement>(".wd-run > span").forEach((text) => {
      text.style.animationDuration = `${runSeconds(text.scrollWidth, side, text.dataset.speed)}s`;
    });
  }
}
