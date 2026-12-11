// The weather of a place drawn full screen (applications.md, rules 72 to 75; maquettes/applications-meteo.html, D and E): the place and
// the date, the sky and the temperature of the current hour, the day's lowest and highest, what else is chosen, and the next 4 days. The
// same drawing in the player and in the back-office's preview. 1 em = 1 % of the width.
import { dateAt, degrees, hourAt, windOf, type Forecast } from "./forecast.ts";
import { skyIcon } from "./sky.ts";

export interface WeatherPageShow {
  place: string;
  presentation: string;
  wind: boolean;
  rain: boolean;
  humidity: boolean;
  time: boolean;
  unit: string;
  look: string;
}

/** The words of the drawing: the 8 skies (« SkyClear »…, « SkyClearNight »), « WeatherWind », « WeatherRain », « WeatherHumidity », « WeatherUpdated » ({0}), « WeatherCredit ». */
export type WeatherTexts = Record<string, string>;

export interface WeatherDrawing {
  show: WeatherPageShow;
  forecast: Forecast | null;
  now: Date;
  zone: string | undefined;
  lang: string;
  texts: WeatherTexts;
  portrait: boolean;
}

/** How many days follow today with « days » (rule 72). */
export const nextDays = 4;

function el(tag: string, className: string, text?: string): HTMLElement {
  const node = document.createElement(tag);
  node.className = className;
  if (text !== undefined) node.textContent = text;
  return node;
}

function icon(className: string, sky: string, night: boolean): HTMLElement {
  const node = el("span", className);
  node.innerHTML = skyIcon(sky, night);
  return node;
}

/** The sky in words: « Éclaircies », « Ciel clair » at night. */
export function skyWords(sky: string, night: boolean, texts: WeatherTexts): string {
  const key = `Sky${sky.charAt(0).toUpperCase()}${sky.slice(1)}`;
  return (night ? texts[`${key}Night`] : undefined) ?? texts[key] ?? "";
}

/** The rain of the hour, in mm, or in inches with « f »: « 0.4 mm », « 0.02 in ». */
export function rainOf(mm: number, unit: string): string {
  return unit === "f" ? `${(mm / 25.4).toFixed(2)} in` : `${Math.round(mm * 10) / 10} mm`;
}

/** The facts under the temperature, those chosen: wind, rain, humidity. */
function facts(drawing: WeatherDrawing, hour: NonNullable<ReturnType<typeof hourAt>>): HTMLElement[] {
  const { show, texts } = drawing;
  const items: [string, string][] = [];
  if (show.wind) items.push([texts.WeatherWind ?? "", windOf(hour.wind, show.unit)]);
  if (show.rain) items.push([texts.WeatherRain ?? "", rainOf(hour.rain ?? 0, show.unit)]);
  if (show.humidity) items.push([texts.WeatherHumidity ?? "", `${Math.round(hour.humidity ?? 0)} %`]);
  return items.map(([label, value]) => {
    const fact = el("span", "wxp-fact");
    fact.append(el("small", "", label), el("b", "", value));
    return fact;
  });
}

/** The page, or null when the forecast holds no current hour: the content is then skipped (rule 75). */
export function drawWeatherPage(drawing: WeatherDrawing, width: number): HTMLElement | null {
  const { show, forecast, now, zone, lang, texts } = drawing;
  const hour = hourAt(forecast, now);
  if (!hour || !forecast) return null;
  const today = dateAt(now, zone);
  const day = forecast.days.find((d) => d.date === today);
  const root = el("div", `wxp look-${show.look === "light" ? "light" : show.look === "color" ? "brand" : "dark"}`);
  root.classList.toggle("is-today", show.presentation === "today");
  root.classList.toggle("is-portrait", drawing.portrait);

  const head = el("div", "wxp-head");
  head.append(
    el("b", "wxp-place", show.place),
    el("span", "wxp-date", new Intl.DateTimeFormat(lang, { weekday: "long", day: "numeric", month: "long", timeZone: zone || undefined }).format(now)),
  );

  const main = el("div", "wxp-now");
  const text = el("div", "wxp-text");
  const temperature = el("div", "wxp-temp");
  temperature.append(el("b", "", degrees(hour.temperature, show.unit)), el("span", "wxp-sky", skyWords(hour.sky, hour.night, texts)));
  text.append(temperature);
  if (day) text.append(el("div", "wxp-minmax", `↓ ${degrees(day.min, show.unit)}   ↑ ${degrees(day.max, show.unit)}`));
  const shown = facts(drawing, hour);
  if (shown.length) {
    const row = el("div", "wxp-facts");
    row.append(...shown);
    text.append(row);
  }
  main.append(icon("wxp-icon", hour.sky, hour.night), text);
  root.append(head, main);

  if (show.presentation !== "today") {
    const name = new Intl.DateTimeFormat(lang, { weekday: "short", timeZone: "UTC" });
    const days = el("div", "wxp-days");
    for (const next of forecast.days.filter((d) => d.date > today).slice(0, nextDays)) {
      const column = el("div", "wxp-day");
      column.append(
        el("span", "wxp-day-name", name.format(new Date(`${next.date}T12:00:00Z`))),
        icon("wxp-day-icon", next.sky, false),
        el("b", "wxp-day-max", degrees(next.max, show.unit)),
        el("span", "wxp-day-min", degrees(next.min, show.unit)),
      );
      days.append(column);
    }
    root.append(days);
  }

  const foot = el("div", "wxp-foot");
  const read = new Intl.DateTimeFormat(lang, { hour: "2-digit", minute: "2-digit", hourCycle: "h23", timeZone: zone || undefined }).format(new Date(forecast.readAt));
  foot.append(el("span", "", show.time ? (texts.WeatherUpdated ?? "{0}").replace("{0}", read) : ""), el("span", "wxp-credit", texts.WeatherCredit ?? ""));
  root.append(foot);
  root.style.fontSize = `${(width / 100) * (drawing.portrait ? 1.6 : 1)}px`;
  return root;
}
