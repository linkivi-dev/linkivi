// The settings of a Compte à rebours element (compositions.md, rule 11 quinquies): the title, the date and time at the company's time,
// the display, what it does after the date, then the text and the background, as for Météo.
import { fonts, type Element, type FontKey } from "../composition/page.ts";
import { help, iconBar, row, section, segmented, select, stepper, swatches } from "./controls.ts";
import { h, icon, t } from "./dom.ts";
import type { Editor } from "./editor.ts";

/** A text field kept on « change »; the keys stay in the field (no shortcut of the composer). */
function field(label: string, value: string, max: number, placeholder: string, type: string, keep: (text: string) => void): HTMLElement {
  const input = h("input", { class: "ce-input", type, maxlength: max, value, placeholder, "aria-label": label }) as HTMLInputElement;
  input.addEventListener("keydown", (event) => event.stopPropagation());
  input.addEventListener("change", () => keep(input.value.trim()));
  return input;
}

export function countdownSettings(editor: Editor, el: Element, set: (patch: Partial<Element>) => void, live: (patch: Partial<Element>) => void): HTMLElement[] {
  const zone = editor.boot.zone ?? Intl.DateTimeFormat().resolvedOptions().timeZone;
  return [
    h("div", { class: "ce-kind" }, h("span", { class: "k is-countdown" }, icon("timer", true)), t("KindCountdown")),
    section(t("CountdownTitle"), field(t("CountdownTitle"), el.text ?? "", 30, t("CountdownTitlePlaceholder"), "text", (text) => set({ text }))),
    section(t("CountdownAt"),
      field(t("CountdownAt"), el.at ?? "", 16, "", "datetime-local", (at) => set({ at })),
      help(t("CountdownAtHint", zone))),
    section(t("Show"),
      segmented<"dhm" | "days" | "dhms">(t("Show"), [["dhm", t("CountdownDhm")], ["days", t("CountdownDays")], ["dhms", t("CountdownDhms")]], el.display ?? "dhm", (display) => set({ display }), true)),
    section(t("CountdownAfter"),
      segmented<"hide" | "text">(t("CountdownAfter"), [["hide", t("CountdownHide")], ["text", t("CountdownText")]], el.after ?? "hide", (after) => set({ after }), true),
      el.after === "text" ? field(t("CountdownDone"), el.done ?? "", 40, t("CountdownDonePlaceholder"), "text", (done) => set({ done })) : null),
    section(t("KindText"),
      row(t("Font"), select(t("Font"), (Object.keys(fonts) as FontKey[]).map((key) => [key, fonts[key].label, `font-family:${fonts[key].family}`] as [FontKey, string, string]), el.font ?? "plex", (font) => set({ font }))),
      row(t("Size"), stepper(t("Size"), el.size ?? 64, 8, 1000, 4, "px", (size) => set({ size }))),
      row(t("Alignment"), iconBar([["left", "tx-l", t("TextLeft")], ["center", "tx-c", t("TextCenter")], ["right", "tx-r", t("TextRight")]], el.align ?? "left", (align) => set({ align }))),
      row(t("Colour"), swatches(t("Colour"), editor.page, el.color, (color) => set({ color }), (color) => live({ color })))),
    section(t("Background"),
      segmented(t("Background"), [["none", t("Transparent")], ["colour", t("ColourFill")]], el.fill ? "colour" : "none", (choice) => {
        if (choice === "colour") return set({ fill: el.fill ?? "#0B1F3A" });
        delete el.fill;
        editor.store.commit();
      }, true),
      el.fill ? swatches(t("Background"), editor.page, el.fill, (fill) => set({ fill }), (fill) => live({ fill })) : null),
  ];
}
