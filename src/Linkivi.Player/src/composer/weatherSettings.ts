// The settings of a Météo element (compositions.md, rule 11 quater): the place found with « Rechercher » (never while typing, as for
// the widget), now or with 3 days, the lowest and highest, the wind, the unit, then the text and the background, as for Flux RSS.
import { fonts, type Element, type FontKey } from "../composition/page.ts";
import { help, iconBar, row, section, segmented, select, stepper, swatches, toggle } from "./controls.ts";
import { h, icon, t } from "./dom.ts";
import type { Editor } from "./editor.ts";

interface Place {
  name: string;
  region: string;
  latitude: number;
  longitude: number;
}

/** The place chosen, or the search that finds one. */
function placeBlock(el: Element, set: (patch: Partial<Element>) => void): HTMLElement {
  const query = h("input", { class: "ce-input", type: "search", maxlength: 80, placeholder: t("WeatherSearchPlaceholder"), "aria-label": t("WeatherPlace") });
  const status = help(t("WeatherSearchHint"));
  const results = h("div", { class: "ce-wx-results", hidden: true });
  const search = async () => {
    const text = query.value.trim();
    results.hidden = true;
    results.replaceChildren();
    if (!text) return void (status.textContent = t("WeatherInvalid"));
    status.textContent = t("WeatherSearching");
    let answer: { status?: string | number; places?: Place[] } | null = null;
    try {
      const response = await fetch(`/weather/places?${new URLSearchParams({ q: text, lang: document.documentElement.lang || "fr" })}`, { credentials: "same-origin" });
      answer = response.ok ? await response.json() : null;
    } catch {
      answer = null;
    }
    const places = answer?.places ?? [];
    if (places.length === 0) {
      status.textContent = t(answer === null || answer.status === "Unreachable" || answer.status === 3 ? "WeatherDown" : "WeatherNone");
      return;
    }
    status.textContent = t("WeatherFound");
    results.replaceChildren(...places.map((place) => h("button", { type: "button", class: "ce-wx-pick", onclick: () => set({ text: place.name, lat: place.latitude, lon: place.longitude }) },
      h("b", {}, place.name), h("small", {}, place.region))));
    results.hidden = false;
  };
  query.addEventListener("keydown", (event) => {
    event.stopPropagation();
    if (event.key !== "Enter") return;
    event.preventDefault();
    void search();
  });
  const finder = h("div", { class: "ce-wx-search" },
    h("div", { class: "ce-row" }, query, h("button", { type: "button", class: "btn btn-secondary btn-small", onclick: () => void search() }, t("WeatherSearch"))),
    status, results);
  if (el.lat == null || el.lon == null || !el.text) return section(t("WeatherPlace"), finder);
  const found = h("div", { class: "ce-wx-found" }, icon("pin", true), h("b", {}, el.text),
    h("button", { type: "button", class: "btn btn-secondary btn-small", onclick: () => { found.replaceWith(finder); query.focus(); } }, t("WeatherChange")));
  return section(t("WeatherPlace"), found);
}

export function weatherSettings(editor: Editor, el: Element, set: (patch: Partial<Element>) => void, live: (patch: Partial<Element>) => void): HTMLElement[] {
  return [
    h("div", { class: "ce-kind" }, h("span", { class: "k is-weather" }, icon("cloud-sun", true)), t("KindWeather")),
    placeBlock(el, set),
    section(t("Show"),
      segmented<"now" | "days">(t("Show"), [["now", t("WeatherNow")], ["days", t("WeatherDays")]], el.show ?? "now", (show) => set({ show }), true),
      toggle(t("WeatherMinMax"), el.minMax !== false, (minMax) => set({ minMax })),
      toggle(t("WeatherWind"), !!el.wind, (wind) => set({ wind })),
      row(t("WeatherUnit"), segmented<"c" | "f">(t("WeatherUnit"), [["c", "°C · km/h"], ["f", "°F · mph"]], el.unit ?? "c", (unit) => set({ unit })))),
    section(t("KindText"),
      row(t("Font"), select(t("Font"), (Object.keys(fonts) as FontKey[]).map((key) => [key, fonts[key].label, `font-family:${fonts[key].family}`] as [FontKey, string, string]), el.font ?? "plex", (font) => set({ font }))),
      row(t("Size"), stepper(t("Size"), el.size ?? 48, 8, 1000, 4, "px", (size) => set({ size }))),
      row(t("Alignment"), iconBar([["left", "tx-l", t("TextLeft")], ["center", "tx-c", t("TextCenter")], ["right", "tx-r", t("TextRight")]], el.align ?? "left", (align) => set({ align }))),
      row(t("Colour"), swatches(t("Colour"), editor.page, el.color, (color) => set({ color }), (color) => live({ color })))),
    section(t("Background"),
      segmented(t("Background"), [["none", t("Transparent")], ["colour", t("ColourFill")]], el.fill ? "colour" : "none", (choice) => {
        if (choice === "colour") return set({ fill: el.fill ?? "#0B1F3A" });
        delete el.fill;
        editor.store.commit();
      }, true),
      el.fill ? swatches(t("Background"), editor.page, el.fill, (fill) => set({ fill }), (fill) => live({ fill })) : null),
    help(t("WeatherCredit")),
  ];
}
