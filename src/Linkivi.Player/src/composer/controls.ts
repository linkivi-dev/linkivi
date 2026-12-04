// The small controls of the right column (maquette compositions-editeur.html): rows, steppers, segmented choices, icon bars,
// swatches, sliders and switches. Each calls back with the new value; the caller changes the page.
import { coloursOf, type Page } from "../composition/page.ts";
import { clamp, h, icon, t } from "./dom.ts";
import { palette } from "./factory.ts";

let counter = 0;
const uid = () => `ce-c${++counter}`;

export function section(title: string | null, ...children: (Node | null | false)[]): HTMLElement {
  return h("section", { class: "ce-sec" }, title ? h("b", {}, title) : null, ...children);
}

export function row(label: string, ...controls: (Node | null | false)[]): HTMLElement {
  return h("div", { class: "ce-row" }, h("span", { class: "ce-label" }, label), ...controls);
}

export function help(text: string): HTMLElement {
  return h("p", { class: "ce-help" }, text);
}

/** − value + ; the value can be typed, between min and max. */
export function stepper(label: string, value: number, min: number, max: number, step: number, unit: string, change: (value: number) => void): HTMLElement {
  const input = h("input", { class: "ce-num", type: "text", inputmode: "numeric", value: String(Math.round(value)), "aria-label": label });
  const set = (next: number) => {
    if (!Number.isFinite(next)) {
      input.value = String(Math.round(value));
      return;
    }
    change(clamp(Math.round(next), min, max));
  };
  input.addEventListener("change", () => set(Number(input.value.replace(",", "."))));
  input.addEventListener("keydown", (event) => {
    if (event.key === "Enter") input.blur();
    event.stopPropagation();
  });
  return h("span", { class: "ce-stepper" },
    h("button", { type: "button", "aria-label": t("Less", label), onclick: () => set(value - step) }, icon("minus", true)),
    input, h("small", {}, unit),
    h("button", { type: "button", "aria-label": t("MoreOf", label), onclick: () => set(value + step) }, icon("plus", true)));
}

/** A choice among words (« Normal / Gras », « Remplir / Image entière »). */
export function segmented<T extends string | number>(label: string, options: readonly [T, string][], value: T | undefined, change: (value: T) => void, full = false): HTMLElement {
  return h("div", { class: `ce-seg${full ? " full" : ""}`, role: "group", "aria-label": label },
    ...options.map(([key, words]) => h("button", { type: "button", class: key === value ? "on" : "", "aria-pressed": String(key === value), onclick: () => change(key) }, words)));
}

/** A row of small icon buttons; `value` marks the one that is on. */
export function iconBar<T extends string>(options: readonly [T, string, string][], value: T | null, run: (key: T) => void): HTMLElement {
  return h("div", { class: "ce-ibar" },
    ...options.map(([key, glyph, words]) => h("button", { type: "button", class: key === value ? "on" : "", title: words, "aria-label": words, "aria-pressed": value === null ? null : String(key === value), onclick: () => run(key) }, icon(glyph, true))));
}

/** The colours of the page, then the palette, then « + » for any colour (rule 13); `live` follows the colour picker. */
export function swatches(label: string, page: Page, value: string | undefined, change: (colour: string) => void, live?: (colour: string) => void): HTMLElement {
  const current = (value ?? "").toUpperCase();
  const used = coloursOf(page);
  const rest = palette.filter((c) => !used.includes(c));
  const swatch = (colour: string) => h("button", { type: "button", class: `ce-sw${colour === current ? " on" : ""}`, style: `background:${colour}`, title: colour, "aria-label": colour, "aria-pressed": String(colour === current), onclick: () => change(colour) });
  const id = uid();
  const picker = h("input", { id, class: "sr-only", type: "color", value: /^#[0-9A-F]{6}$/.test(current) ? current.toLowerCase() : "#2f6fad" });
  picker.addEventListener("input", () => live?.(picker.value.toUpperCase()));
  picker.addEventListener("change", () => change(picker.value.toUpperCase()));
  return h("div", { class: "ce-sws", role: "group", "aria-label": label },
    ...used.map(swatch), used.length > 0 ? h("span", { class: "ce-sw-gap" }) : null, ...rest.map(swatch),
    h("label", { class: "ce-sw add", for: id, title: t("OtherColour") }, icon("plus", true), picker));
}

/** A slider; `live` while it moves, `change` when let go. */
export function slider(label: string, value: number, min: number, max: number, show: (value: number) => string, live: (value: number) => void, change: (value: number) => void): HTMLElement {
  const input = h("input", { class: "ce-range", type: "range", min, max, step: 1, value, "aria-label": label });
  const out = h("span", { class: "ce-range-val" }, show(value));
  input.addEventListener("input", () => {
    out.textContent = show(Number(input.value));
    live(Number(input.value));
  });
  input.addEventListener("change", () => change(Number(input.value)));
  return h("span", { class: "ce-slider" }, input, out);
}

export function toggle(label: string, on: boolean, change: (on: boolean) => void): HTMLElement {
  const id = uid();
  const input = h("input", { id, class: "ce-switch", type: "checkbox", role: "switch", checked: on });
  input.addEventListener("change", () => change(input.checked));
  return h("div", { class: "ce-row" }, h("label", { class: "ce-label wide", for: id }, label), input);
}

export function select<T extends string>(label: string, options: readonly [T, string, string?][], value: T, change: (value: T) => void): HTMLElement {
  const node = h("select", { class: "ce-select", "aria-label": label },
    ...options.map(([key, words, style]) => h("option", { value: key, selected: key === value, style: style ?? null }, words)));
  node.addEventListener("change", () => change(node.value as T));
  return node;
}

export function button(glyph: string, words: string, run: () => void, extra = ""): HTMLButtonElement {
  return h("button", { class: `btn btn-secondary btn-small ${extra}`.trim(), type: "button", onclick: run }, icon(glyph, true), words);
}
