// The settings of what is chosen (compositions.md, rules 6, 8 to 14 and 23): all visible, in open blocks, nothing hidden in a menu.
import { fonts, isLink, landscape, portrait, type Element, type FontKey, type Page } from "../composition/page.ts";
import { alignOnPage, alignTogether, distribute, grid, sameSize, spaceBy, type Box, type Side } from "./arrange.ts";
import type { Canvas } from "./canvas.ts";
import { button, help, iconBar, row, section, segmented, select, slider, stepper, swatches, toggle } from "./controls.ts";
import { h, icon, t } from "./dom.ts";
import type { Editor } from "./editor.ts";
import { fillPage, reformat, type Reformat } from "./factory.ts";
import { duplicate, remove } from "./actions.ts";
import { rssSettings } from "./rssSettings.ts";
import { countdownSettings } from "./countdownSettings.ts";
import { weatherSettings } from "./weatherSettings.ts";
import { partDrawing, partFormats, partOf } from "./formats.ts";

let lastFormat: Reformat | null = null;

const sides: [Side, string, string][] = [["l", "al-l", "AlignLeft"], ["c", "al-c", "AlignCenter"], ["r", "al-r", "AlignRight"], ["t", "al-t", "AlignTop"], ["m", "al-m", "AlignMiddle"], ["b", "al-b", "AlignBottom"]];

export function settings(editor: Editor, canvas: Canvas): HTMLElement[] {
  const chosen = editor.store.chosen;
  if (chosen.length === 0) return pageSettings(editor);
  if (chosen.length > 1) return multiSettings(editor, chosen);
  return elementSettings(editor, canvas, chosen[0]!);
}

function kind(glyph: string, words: string): HTMLElement {
  return h("div", { class: "ce-kind" }, h("span", { class: "k" }, icon(glyph, true)), words);
}

function pageSettings(editor: Editor): HTMLElement[] {
  const page = editor.page;
  const store = editor.store;
  const format = (w: number, hh: number) => {
    if (w === page.w && hh === page.h) return;
    const before = JSON.parse(JSON.stringify(page)) as Page;
    store.replace(reformat(page, w, hh, lastFormat));
    lastFormat = { before, after: JSON.stringify(editor.page) };
  };
  const card = (on: boolean, shape: string, words: string, size: string, run: () => void) =>
    h("button", { type: "button", class: `ce-fmt${on ? " on" : ""}`, "aria-pressed": String(on), onclick: run }, h("span", { class: shape }), h("span", {}, words, h("small", {}, size)));
  const custom = h("div", { class: "ce-custom", hidden: true },
    stepper(t("Width"), page.w, 320, 7680, 10, "px", (w) => format(w, page.h)), h("span", {}, "×"),
    stepper(t("Height"), page.h, 320, 7680, 10, "px", (hh) => format(page.w, hh)));
  const isLand = page.w === landscape.w && page.h === landscape.h;
  const isPort = page.w === portrait.w && page.h === portrait.h;
  custom.hidden = isLand || isPort || partOf(page.w, page.h) !== undefined;
  const parts = partFormats.map((f) =>
    h("button", { type: "button", class: `ce-fmt${page.w === f.w && page.h === f.h ? " on" : ""}`, "aria-pressed": String(page.w === f.w && page.h === f.h), "data-format": f.key, onclick: () => format(f.w, f.h) },
      partDrawing(f), h("span", {}, t(`Part_${f.key}`), h("small", {}, `${f.w} × ${f.h}`))));
  const background = editor.mediaNamed(page.bgMedia);
  return [
    kind("template", t("Page")),
    section(t("Format"),
      h("div", { class: "ce-fmts" },
        card(isLand, "shape-l", t("Landscape"), "1920 × 1080", () => format(landscape.w, landscape.h)),
        card(isPort, "shape-p", t("Portrait"), "1080 × 1920", () => format(portrait.w, portrait.h))),
      h("span", { class: "ce-group" }, t("PartsLandscape")),
      h("div", { class: "ce-fmts" }, ...parts.slice(0, 3)),
      h("span", { class: "ce-group" }, t("PartsPortrait")),
      h("div", { class: "ce-fmts" }, ...parts.slice(3)),
      h("button", { type: "button", class: "link-button", onclick: () => (custom.hidden = !custom.hidden) }, t("OtherSize")),
      custom,
      help(t("FormatHelp"))),
    section(t("Background"),
      swatches(t("Background"), page, page.bg, (bg) => { page.bg = bg; store.commit(); }),
      h("div", { class: "ce-row" },
        button("image", background ? t("ChangeBackgroundImage") : t("BackgroundImage"), () => editor.view({ panel: "media", mediaKind: "image", replacing: "bg" })),
        page.bgMedia ? h("button", { type: "button", class: "btn btn-danger-ghost btn-small", onclick: () => { page.bgMedia = null; store.commit(); } }, t("RemoveBackgroundImage")) : null)),
    section(t("Help"),
      toggle(t("Guides"), page.guides !== false, (on) => { page.guides = on; store.commit(); }),
      help(t("GuidesHelp"))),
  ];
}

function elementSettings(editor: Editor, canvas: Canvas, el: Element): HTMLElement[] {
  const store = editor.store;
  const set = (patch: Partial<Element>) => store.update(el.id, patch);
  const live = (patch: Partial<Element>) => {
    store.update(el.id, patch, false);
    canvas.redraw(el);
  };
  const colour = (label: string, key: "color" | "fill" | "back") =>
    row(label, swatches(label, editor.page, el[key], (c) => set({ [key]: c }), (c) => live({ [key]: c })));
  const corner = () => row(t("Corners"), slider(t("Corners"), el.radius ?? 0, 0, 50, (v) => `${v} %`, (v) => live({ radius: v }), (v) => set({ radius: v })));
  const opacity = section(t("Look"), el.type === "image" || el.type === "video" ? corner() : null,
    row(t("Opacity"), slider(t("Opacity"), Math.round(el.opacity * 100), 0, 100, (v) => `${v} %`, (v) => live({ opacity: v / 100 }), (v) => set({ opacity: v / 100 }))));
  const fills = el.type === "image" || el.type === "video" || el.type === "shape" || el.type === "rss" || el.type === "weather" || el.type === "countdown";
  const position = section(t("Position"),
    row(t("OnPage"), iconBar(sides.map(([k, g, w]) => [k, g, t(w)] as [Side, string, string]), null, (side) => set(alignOnPage(el, side, editor.page.w, editor.page.h)))),
    row(t("Rotation"), stepper(t("Rotation"), el.rot, -180, 180, 15, "°", (rot) => set({ rot }))),
    fills ? row("", button("fill-page", t("FillPage"), () => set(fillPage(editor.page)))) : null,
    toggle(t("Lock"), !!el.locked, (locked) => { el.locked = locked; store.commit(); }));
  switch (el.type) {
    case "text": {
      const font = fonts[el.font ?? "plex"] ?? fonts.plex;
      return [kind("type", t("KindText")),
        section(t("KindText"),
          row(t("Font"), select(t("Font"), (Object.keys(fonts) as FontKey[]).map((key) => [key, fonts[key].label, `font-family:${fonts[key].family}`] as [FontKey, string, string]), el.font ?? "plex", (f) => set({ font: f }))),
          row(t("Size"), stepper(t("Size"), el.size ?? 56, 8, 1000, 4, "px", (size) => set({ size }))),
          row(t("Style"), font.bold ? segmented(t("Style"), [[400, t("Normal")], [700, t("Bold")]], el.weight === 700 ? 700 : 400, (weight) => set({ weight })) : null,
            h("button", { type: "button", class: `ce-ibtn${el.italic ? " on" : ""}`, title: t("Italic"), "aria-label": t("Italic"), "aria-pressed": String(!!el.italic), onclick: () => set({ italic: !el.italic }) }, icon("italic", true))),
          row(t("Alignment"), iconBar([["left", "tx-l", t("TextLeft")], ["center", "tx-c", t("TextCenter")], ["right", "tx-r", t("TextRight")]], el.align ?? "left", (align) => set({ align }))),
          row(t("Spacing"), segmented(t("Spacing"), [["tight", t("Tight")], ["normal", t("NormalSpacing")], ["wide", t("Wide")]], el.spacing ?? "normal", (spacing) => set({ spacing }))),
          colour(t("Colour"), "color"),
          row("", button("edit", t("WriteText"), () => editor.write(el.id)))),
        position, opacity];
    }
    case "image":
    case "video": {
      const media = editor.mediaNamed(el.media);
      const video = el.type === "video";
      return [kind(video ? "play" : "image", video ? t("KindVideo") : t("KindImage")),
        section(video ? t("KindVideo") : t("KindImage"),
          h("div", { class: "ce-media-row" },
            media ? h("img", { class: "ce-media-thumb", src: `/media/${media.id}/thumbnail`, alt: "" }) : h("span", { class: "ce-media-thumb none" }, icon(video ? "play" : "image", true)),
            h("span", { class: "ce-media-name" }, media?.name ?? t("NoMedia"), media ? h("small", {}, `${media.w} × ${media.h}`) : null),
            button("replace", t("Replace"), () => editor.view({ panel: "media", mediaKind: video ? "video" : "image", replacing: el.id }))),
          row(t("Framing"), segmented(t("Framing"), [["fill", t("FitFill")], ["whole", t("FitWhole")]], el.fit ?? "fill", (fit) => set({ fit }))),
          video ? row(t("Start"), stepper(t("Start"), el.start ?? 0, 0, 86400, 1, "s", (v) => set({ start: v > 0 ? v : null }))) : null,
          video ? row(t("End"), stepper(t("End"), el.end ?? 0, 0, 86400, 1, "s", (v) => set({ end: v > 0 ? v : null }))) : null,
          video ? help(t("VideoHelp")) : null),
        position, opacity];
    }
    case "shape": {
      const line = el.kind === "line" || el.kind === "arrow";
      return [kind("shapes", t(`Shape_${el.kind ?? "rect"}`)),
        section(t("KindShape"),
          colour(t("Colour"), "fill"),
          el.kind === "frame" || line ? row(line ? t("Thickness") : t("Outline"), stepper(t("Thickness"), el.stroke ?? 8, 1, 200, 2, "px", (stroke) => set({ stroke }))) : null,
          el.kind === "rect" ? corner() : null),
        position, opacity];
    }
    case "qr":
      return [kind("qr", t("KindQr")),
        section(t("KindQr"), row(t("Link"), linkInput(el, set)), isLink(el.url) ? null : h("p", { class: "ce-error" }, t("LinkToFix")),
          colour(t("Colour"), "color"), colour(t("QrBack"), "back"), help(t("QrHelp"))),
        position, opacity];
    case "icon":
      return [kind("star", t("KindIcon")), section(t("KindIcon"), colour(t("Colour"), "color"), help(t("IconHelp"))), position, opacity];
    case "rss":
      return [...rssSettings(editor, el, set, live), position, opacity];
    case "weather":
      return [...weatherSettings(editor, el, set, live), position, opacity];
    case "countdown":
      return [...countdownSettings(editor, el, set, live), position, opacity];
  }
}

function linkInput(el: Element, set: (patch: Partial<Element>) => void): HTMLElement {
  const input = h("input", { class: "ce-input", type: "url", value: el.url ?? "", maxlength: 500, placeholder: "https://", "aria-label": t("Link") });
  input.addEventListener("change", () => set({ url: input.value.trim() }));
  input.addEventListener("keydown", (event) => {
    if (event.key === "Enter") input.blur();
    event.stopPropagation();
  });
  return input;
}

let gap = 40;

function multiSettings(editor: Editor, chosen: Element[]): HTMLElement[] {
  const store = editor.store;
  const apply = (moves: Map<string, Partial<Box>>) => {
    moves.forEach((move, id) => {
      const el = store.find(id);
      if (el && !el.locked) Object.assign(el, move);
    });
    store.commit();
  };
  return [
    kind("layers", t("Chosen", chosen.length)),
    section(t("AlignTogether"), iconBar(sides.map(([k, g, w]) => [k, g, t(w)] as [Side, string, string]), null, (side) => apply(alignTogether(chosen, side)))),
    section(t("Space"),
      row(t("Distribute"), iconBar([["h", "dist-h", t("DistributeH")], ["v", "dist-v", t("DistributeV")]], null, (axis) => apply(distribute(chosen, axis)))),
      row(t("Gap"), stepper(t("Gap"), gap, 0, 2000, 10, "px", (v) => { gap = v; apply(spaceBy(chosen, v)); }), button("grid", t("Grid"), () => apply(grid(chosen, gap))))),
    section(t("Size"), h("div", { class: "ce-row" }, button("same-w", t("SameWidth"), () => apply(sameSize(chosen, "w"))), button("same-h", t("SameHeight"), () => apply(sameSize(chosen, "h"))))),
    section(null,
      h("div", { class: "ce-row" }, button("copy", t("Duplicate"), () => duplicate(editor)), button("trash", t("Delete"), () => remove(editor), "btn-danger-ghost")),
      help(t("MultiHelp"))),
  ];
}
