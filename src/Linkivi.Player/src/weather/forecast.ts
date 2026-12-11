// The forecast of a place a weather widget shows (applications.md, rules 68 and 69; ADR 0030): asked every 30 minutes, kept on the
// device so that the screen still takes the current hour without network; hidden once the last kept hour is past.
import type { components } from "../contract.ts";

export type Forecast = components["schemas"]["PlayerWeather"];
type Hour = components["schemas"]["PlayerWeatherHour"];

/** A forecast is asked again when what is kept is 30 minutes old, or was never received (rule 68). */
export const weatherRefreshMs = 30 * 60_000;

/** The longest an hour of the forecast lasts: hourly for two days, then every 6 hours. */
const longestHourMs = 6 * 3_600_000;

interface Kept {
  at: number;
  forecast: Forecast;
}

const prefix = "linkivi.weather.";

function read(url: string): Kept | null {
  try {
    const text = localStorage.getItem(prefix + url);
    return text ? (JSON.parse(text) as Kept) : null;
  } catch {
    return null;
  }
}

function keep(url: string, forecast: Forecast, at: number): void {
  try {
    localStorage.setItem(prefix + url, JSON.stringify({ at, forecast }));
  } catch {
    // Storage full: asked again next time.
  }
}

/** The forecast: the kept one while it is fresh, otherwise asked again; the kept one when the server does not give any. */
export async function forecastOf(token: string, url: string, now = Date.now()): Promise<Forecast | null> {
  const kept = read(url);
  if (kept && now - kept.at < weatherRefreshMs) return kept.forecast;
  try {
    const response = await fetch(url, { headers: { Authorization: `Bearer ${token}` }, cache: "no-store" });
    if (response.ok) {
      const forecast = (await response.json()) as Forecast;
      keep(url, forecast, now);
      return forecast;
    }
  } catch {
    // No network: the kept forecast.
  }
  return kept?.forecast ?? null;
}

/** Forgets the forecasts of the places the state no longer shows. */
export function forgetOtherWeather(shown: readonly string[]): void {
  try {
    const keys: string[] = [];
    for (let k = 0; k < localStorage.length; k++) {
      const key = localStorage.key(k);
      if (key?.startsWith(prefix) && !shown.includes(key.slice(prefix.length))) keys.push(key);
    }
    keys.forEach((key) => localStorage.removeItem(key));
  } catch {
    // Nothing kept.
  }
}

/** The hour that holds `now`: the last one that started, while it lasts; none past the end of the forecast. */
export function hourAt(forecast: Forecast | null, now: Date): Hour | null {
  const time = now.getTime();
  let found: Hour | null = null;
  for (const hour of forecast?.hours ?? []) {
    const at = new Date(hour.at).getTime();
    if (at <= time) found = hour;
    else break;
  }
  return found && time - new Date(found.at).getTime() < longestHourMs ? found : null;
}

/** The date (« 2026-12-11 ») at the company's time `zone`. */
export function dateAt(now: Date, zone: string | undefined): string {
  return new Intl.DateTimeFormat("en-CA", { year: "numeric", month: "2-digit", day: "2-digit", timeZone: zone || undefined }).format(now);
}

/** A temperature in °C, in the widget's unit, rounded: « 14° ». */
export function degrees(celsius: number, unit: string | null | undefined): string {
  const value = unit === "f" ? (celsius * 9) / 5 + 32 : celsius;
  const rounded = Math.round(value);
  return `${rounded === 0 ? 0 : rounded}°`;
}

/** A wind in km/h, in the widget's unit: « 14 km/h » or « 9 mph ». */
export function windOf(kmh: number, unit: string | null | undefined): string {
  return unit === "f" ? `${Math.round(kmh / 1.609344)} mph` : `${Math.round(kmh)} km/h`;
}

export interface WeatherDayView {
  name: string;
  sky: string;
  max: string;
  min: string;
}

export interface WeatherView {
  sky: string;
  night: boolean;
  temperature: string;
  min: string | null;
  max: string | null;
  wind: string | null;
  days: WeatherDayView[];
}

interface WeatherWidget {
  show?: string | null;
  minMax?: boolean | null;
  wind?: boolean | null;
  unit?: string | null;
}

/**
 * What a weather widget shows at `now` (applications.md, rules 66 and 67): the sky and the temperature of the current hour, the lowest
 * and highest of today, the wind, and with « days » the 3 days after today; null when the forecast holds no current hour.
 */
export function weatherView(widget: WeatherWidget, forecast: Forecast | null, now: Date, zone: string | undefined, lang?: string): WeatherView | null {
  const hour = hourAt(forecast, now);
  if (!hour || !forecast) return null;
  const today = dateAt(now, zone);
  const day = forecast.days.find((d) => d.date === today);
  const name = new Intl.DateTimeFormat(lang, { weekday: "short", timeZone: "UTC" });
  return {
    sky: hour.sky,
    night: hour.night,
    temperature: degrees(hour.temperature, widget.unit),
    min: widget.minMax !== false && day ? degrees(day.min, widget.unit) : null,
    max: widget.minMax !== false && day ? degrees(day.max, widget.unit) : null,
    wind: widget.wind ? windOf(hour.wind, widget.unit) : null,
    days:
      widget.show === "days"
        ? forecast.days
            .filter((d) => d.date > today)
            .slice(0, 3)
            .map((d) => ({ name: name.format(new Date(`${d.date}T12:00:00Z`)), sky: d.sky, max: degrees(d.max, widget.unit), min: degrees(d.min, widget.unit) }))
        : [],
  };
}
