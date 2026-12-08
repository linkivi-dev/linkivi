// « Nouvelle composition » (compositions.md, rules 2 and 3): the format at the left, already chosen from the screens; « Page vide »
// alone on the first row, then the templates. One click opens the page; closing keeps a blank page at the format chosen. The formats of a
// part of a scene come after the two of the whole screen (rule 2 bis); opened from a scene, the format of its part is already chosen.
import { blankPage, landscape, portrait, resize, type Page } from "../composition/page.ts";
import { stepper } from "./controls.ts";
import { windowOf } from "./dialogs.ts";
import { h, icon, t } from "./dom.ts";
import type { Editor } from "./editor.ts";
import { partDrawing, partFormats, partOf, type PartFormat } from "./formats.ts";
import { thumb } from "./left.ts";
import { templates, topics, type Topic } from "./templates.ts";

export function start(editor: Editor): void {
  let size: { w: number; h: number } = editor.boot.size ?? (editor.boot.portrait ? { ...portrait } : { ...landscape });
  let topic: Topic | "all" | "mine" = "all";
  const left = h("div", { class: "ce-start-left" });
  const right = h("div", { class: "ce-start-right" });
  const close = (page: Page) => {
    veil.remove();
    editor.store.replace(page);
  };
  const choice = (on: boolean, shape: string, words: string, hint: string, run: () => void) =>
    h("button", { type: "button", class: `ce-choice${on ? " on" : ""}`, "aria-pressed": String(on), onclick: run }, h("span", { class: shape }), h("span", {}, words, h("small", {}, hint)));

  const pick = (w: number, hh: number) => { size = { w, h: hh }; drawLeft(); drawRight(); };
  const partChoice = (format: PartFormat) =>
    h("button", { type: "button", class: `ce-choice${size.w === format.w && size.h === format.h ? " on" : ""}`, "data-format": format.key, onclick: () => pick(format.w, format.h) },
      partDrawing(format), h("span", {}, t(`Part_${format.key}`), h("small", {}, `${format.w} × ${format.h} · ${t(format.use)}`)));

  const drawLeft = () => {
    const isLand = size.w === landscape.w && size.h === landscape.h;
    const isPort = size.w === portrait.w && size.h === portrait.h;
    const custom = h("div", { class: "ce-custom", hidden: isLand || isPort || partOf(size.w, size.h) !== undefined },
      stepper(t("Width"), size.w, 320, 7680, 10, "px", (w) => { size = { ...size, w }; drawLeft(); drawRight(); }), h("span", {}, "×"),
      stepper(t("Height"), size.h, 320, 7680, 10, "px", (hh) => { size = { ...size, h: hh }; drawLeft(); drawRight(); }));
    left.replaceChildren(
      h("b", {}, t("Format")),
      h("span", { class: "ce-group" }, t("WholeScreen")),
      choice(isLand, "shape-l", t("Landscape"), t("LandscapeHint"), () => pick(landscape.w, landscape.h)),
      choice(isPort, "shape-p", t("Portrait"), t("PortraitHint"), () => pick(portrait.w, portrait.h)),
      h("span", { class: "ce-group" }, t("PartsLandscape")),
      ...partFormats.filter((f) => !f.portrait).map(partChoice),
      h("span", { class: "ce-group" }, t("PartsPortrait")),
      ...partFormats.filter((f) => f.portrait).map(partChoice),
      h("button", { type: "button", class: "link-button", onclick: () => (custom.hidden = !custom.hidden) }, t("OtherSize")),
      custom,
      h("p", { class: "ce-help push" }, t("FormatFromScreens")));
  };

  const drawRight = () => {
    const chip = (key: typeof topic, words: string) => h("button", { type: "button", class: `chip${topic === key ? " on" : ""}`, onclick: () => { topic = key; drawRight(); } }, words);
    const blank = h("button", { type: "button", class: "ce-tthumb blank-tile", "data-blank": true, onclick: () => close(blankPage(size.w, size.h)) },
      h("span", { class: "blank", style: `--ratio:${size.w} / ${size.h}` }, icon("plus")), h("b", {}, t("BlankPage")));
    const tiles = topic === "mine"
      ? editor.mine.map((mine) => thumb(mine.doc, mine.name, editor, () => close(mine.doc.w === size.w && mine.doc.h === size.h ? structuredCopy(mine.doc) : resize(structuredCopy(mine.doc), size.w, size.h))))
      : templates.filter((tpl) => topic === "all" || tpl.topic === topic).map((tpl) => thumb(tpl.make(size.w, size.h, t), t(`Tpl${tpl.key}`), editor, () => close(tpl.make(size.w, size.h, t))));
    right.replaceChildren(...[
      h("div", { class: "ce-start-head" }, h("b", {}, t("StartWith")),
        h("div", { class: "chips" }, chip("all", t("TopicAll")), ...topics.map((key) => chip(key, t(`Topic_${key}`))), chip("mine", t("Mine", editor.mine.length)))),
      h("div", { class: "ce-bigrid", style: `--cols:${columns(size.w)}` }, blank, h("span", { class: "ce-break", "aria-hidden": "true" }), ...tiles),
      topic === "mine" && tiles.length === 0 ? h("p", { class: "ce-help" }, t("MineEmpty")) : null].filter((n): n is HTMLDivElement | HTMLParagraphElement => n !== null));
  };

  drawLeft();
  drawRight();
  const cancel = () => close(blankPage(size.w, size.h));
  const veil = windowOf(t("NewComposition"), [h("div", { class: "ce-start" }, left, right)],
    [h("span", { class: "muted" }, t("StartHint")), h("button", { type: "button", class: "btn btn-secondary", onclick: cancel }, t("Cancel"))], cancel, true);
  document.querySelector(".ce")?.append(veil);
  veil.querySelector<HTMLElement>("[data-blank]")?.focus();
}

/** As many columns as keep every format at the same scale: four landscape pages per row, narrower pages more (eight at most). */
function columns(width: number): number {
  return Math.min(8, Math.max(4, Math.round((4 * landscape.w) / width)));
}

function structuredCopy(page: Page): Page {
  return JSON.parse(JSON.stringify(page)) as Page;
}
