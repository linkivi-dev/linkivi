// The preview of a Météo content in its window (applications.md, rule 73): the real forecast of the chosen place, drawn by the player's
// own drawing, following the fields as they change; « Données réelles de Lausanne, lues à 09:30 » under it.
import { drawWeatherPage, type WeatherPageShow, type WeatherTexts } from "../weather/page.ts";
import type { Forecast } from "../weather/forecast.ts";

function showOf(form: HTMLFormElement): WeatherPageShow {
  const value = (name: string) => (form.elements.namedItem(name) as RadioNodeList | HTMLInputElement | null)?.value ?? "";
  const on = (name: string) => (form.elements.namedItem(name) as HTMLInputElement | null)?.checked ?? false;
  return {
    place: value("Location"),
    presentation: value("Presentation") === "today" ? "today" : "days",
    wind: on("Wind"),
    rain: on("Rain"),
    humidity: on("Humidity"),
    time: on("Time"),
    unit: value("Unit") === "f" ? "f" : "c",
    look: value("Look") || "dark",
  };
}

function textsOf(form: HTMLFormElement): WeatherTexts {
  try {
    return JSON.parse(form.querySelector("[data-weather-texts]")?.textContent ?? "{}") as WeatherTexts;
  } catch {
    return {};
  }
}

function wire(stage: HTMLElement): void {
  const form = stage.closest("form");
  if (!form) return;
  const zone = stage.dataset.tz || undefined;
  const lang = document.documentElement.lang || "fr";
  const texts = textsOf(form);
  const wait = stage.querySelector<HTMLElement>("[data-weather-wait]");
  const note = form.querySelector<HTMLElement>("[data-weather-note]");
  const forecasts = new Map<string, Forecast | null | undefined>();
  const point = () => {
    const lat = (form.elements.namedItem("Latitude") as HTMLInputElement | null)?.value ?? "";
    const lon = (form.elements.namedItem("Longitude") as HTMLInputElement | null)?.value ?? "";
    return lat && lon ? { lat, lon, key: `${lat},${lon}` } : null;
  };
  const waiting = (key: "empty" | "none") => {
    stage.querySelectorAll(".wxp").forEach((page) => page.remove());
    if (wait) {
      wait.hidden = false;
      const text = wait.querySelector("[data-weather-wait-text]");
      if (text) text.textContent = wait.dataset[key] ?? "";
    }
    if (note) note.textContent = "";
  };
  const draw = () => {
    if (!stage.isConnected) return;
    const at = point();
    if (!at) return waiting("empty");
    if (!forecasts.has(at.key)) {
      forecasts.set(at.key, undefined);
      fetch(`/weather/forecast?${new URLSearchParams({ lat: at.lat, lon: at.lon, tz: zone ?? "UTC" })}`, { credentials: "same-origin" })
        .then((response) => (response.ok ? (response.json() as Promise<Forecast>) : null))
        .catch(() => null)
        .then((forecast) => {
          forecasts.set(at.key, forecast);
          draw();
        });
      return;
    }
    const forecast = forecasts.get(at.key);
    if (forecast === undefined) return;
    const show = showOf(form);
    const portrait = stage.classList.contains("is-portrait") || !!form.querySelector('[name="preview-format"][value="portrait"]:checked');
    const page = forecast ? drawWeatherPage({ show, forecast, now: new Date(), zone, lang, texts, portrait }, stage.clientWidth) : null;
    if (!page || !forecast) return waiting("none");
    if (wait) wait.hidden = true;
    stage.querySelectorAll(".wxp").forEach((old) => old.remove());
    stage.append(page);
    if (note) {
      const read = new Intl.DateTimeFormat(lang, { hour: "2-digit", minute: "2-digit", hourCycle: "h23", timeZone: zone }).format(new Date(forecast.readAt));
      note.textContent = (note.dataset.template ?? "").replace("{0}", show.place).replace("{1}", read);
    }
  };
  form.addEventListener("input", draw);
  form.addEventListener("change", draw);
  new ResizeObserver(() => draw()).observe(stage);
  draw();
}

/** Wires every Météo preview of the page. */
export function weatherPreviews(): void {
  document.querySelectorAll<HTMLElement>("[data-weather-preview]").forEach(wire);
}
