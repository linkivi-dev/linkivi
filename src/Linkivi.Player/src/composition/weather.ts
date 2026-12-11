// The « Météo » element of a composition (compositions.md, rule 11 quater; maquettes/applications-meteo.html): the sky and the temperature
// of the place now, its name, the day's lowest and highest, the wind, and with « days » the next 3 days, in the element's font, size,
// colour and alignment, as the widget reads the forecast.
import { weatherView, type Forecast } from "../weather/forecast.ts";
import { skyIcon } from "../weather/sky.ts";
import { fonts, type Element } from "./page.ts";

export interface WeatherDrawing {
  /** The forecast of the element's place: undefined while it is asked, null when there is none; absent, the element shows its mark. */
  weather?: (el: Element) => Forecast | null | undefined;
  /** The company's time zone (IANA), for today and the hours. */
  zone?: string | undefined;
  lang?: string;
}

function part(tag: string, css: string, text?: string): HTMLElement {
  const node = document.createElement(tag);
  node.style.cssText = css;
  if (text !== undefined) node.textContent = text;
  return node;
}

function sky(sky: string, night: boolean, size: number): HTMLElement {
  const node = part("span", `display:inline-block;flex:none;width:${size}px;height:${size}px;`);
  node.innerHTML = skyIcon(sky, night).replace("<svg ", '<svg style="width:100%;height:100%;display:block" ');
  return node;
}

/** The mark of the element while it has no forecast to show: a sun behind a cloud and the place's name (composer, thumbnails). */
function placeholder(node: HTMLElement, el: Element): void {
  const unit = Math.min(el.w, el.h);
  const box = part("div", "position:absolute;inset:0;display:flex;align-items:center;justify-content:center;gap:4%;overflow:hidden;" +
    "border:2px dashed rgba(127,127,127,.5);border-radius:8px;");
  box.append(sky("partly", false, unit * 0.6));
  if (el.text) box.append(part("span", `font:500 ${Math.max(12, unit * 0.18)}px "IBM Plex Sans",sans-serif;color:#7f8a99;`, el.text));
  node.append(box);
}

/** Fills the element's box with the weather of its place; nothing on the screen without a forecast for the current hour. */
export function weather(node: HTMLElement, el: Element, drawing: WeatherDrawing): void {
  const forecast = drawing.weather?.(el);
  const view = forecast ? weatherView({ show: el.show ?? "now", minMax: el.minMax !== false, wind: !!el.wind, unit: el.unit ?? "c" }, forecast, new Date(), drawing.zone, drawing.lang) : null;
  if (!view) {
    if (forecast === null && drawing.weather && el.lat != null) return;
    return placeholder(node, el);
  }
  const font = fonts[el.font ?? "plex"] ?? fonts.plex;
  const size = el.size ?? 48;
  const align = el.align === "center" ? "center" : el.align === "right" ? "flex-end" : "flex-start";
  const colour = /^#[0-9A-Fa-f]{6}$/.test(el.color ?? "") ? el.color : "#0B1F3A";
  const fill = /^#[0-9A-Fa-f]{6}$/.test(el.fill ?? "") ? el.fill : "transparent";
  const box = part("div", `position:absolute;inset:0;overflow:hidden;display:flex;flex-direction:column;justify-content:center;align-items:${align};gap:${size * 0.3}px;` +
    `padding:${size * 0.4}px;box-sizing:border-box;font-family:${font.family};font-size:${size}px;line-height:1.1;color:${colour};background:${fill};`);
  const now = part("div", `display:flex;align-items:center;gap:${size * 0.35}px;`);
  const words = part("div", "display:flex;flex-direction:column;");
  words.append(part("b", `font-weight:500;font-size:${size * 1.5}px;line-height:1;`, view.temperature));
  if (el.text) words.append(part("span", `font-size:${size * 0.6}px;opacity:.8;`, el.text));
  now.append(sky(view.sky, view.night, size * 2), words);
  box.append(now);
  const facts = [view.min !== null && view.max !== null ? `↓ ${view.min}  ↑ ${view.max}` : "", view.wind ?? ""].filter(Boolean);
  if (facts.length) box.append(part("div", `font-size:${size * 0.55}px;opacity:.85;white-space:pre;`, facts.join("   ")));
  if (view.days.length) {
    const days = part("div", `display:flex;gap:${size * 0.5}px;`);
    for (const day of view.days) {
      const column = part("div", `display:flex;flex-direction:column;align-items:center;gap:${size * 0.1}px;font-size:${size * 0.5}px;`);
      column.append(part("span", "opacity:.75;", day.name), sky(day.sky, false, size * 0.9), part("b", "font-weight:500;", day.max));
      days.append(column);
    }
    box.append(days);
  }
  node.append(box);
}
