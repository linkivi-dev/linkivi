// The left rail (compositions.md, rule 5): what is added. Modèles, Texte, Médias, Éléments; a click puts it in the middle and
// chooses it, a drag puts it where it is dropped; a click on the open tab folds the panel.
import { drawPage, fitInto } from "../composition/render.ts";
import { icons } from "../composition/icons.ts";
import { resize, type Element, type Page } from "../composition/page.ts";
import { h, icon, t } from "./dom.ts";
import type { Editor, Panel } from "./editor.ts";
import { arrows, makeArrow, makeIcon, makeMedia, makeQr, makeRss, makeShape, makeWeather, makeCountdown, makeText, textSizes, type MediaItem, type TextKind } from "./factory.ts";
import { importFiles } from "./upload.ts";
import { templates, topics } from "./templates.ts";

const rail: [Panel, string, string][] = [["templates", "template", "Templates"], ["text", "type", "Text"], ["media", "image", "Media"], ["elements", "shapes", "Elements"], ["dynamic", "zap", "Dynamic"]];

export class Left {
  readonly rail: HTMLElement;
  readonly panel: HTMLElement;
  private shownPanel: string | null = null;

  private readonly editor: Editor;

  constructor(editor: Editor) {
    this.editor = editor;
    this.rail = h("nav", { class: "ce-rail", "aria-label": t("Add") });
    this.panel = h("aside", { class: "ce-panel" });
    editor.store.on((what) => {
      if (what !== "selection") this.render();
      else if (editor.ui.panel === "media") this.render();
    });
  }

  render(): void {
    const ui = this.editor.ui;
    this.rail.replaceChildren(...rail.map(([key, glyph, words]) =>
      h("button", { type: "button", class: ui.panel === key ? "on" : "", "aria-pressed": String(ui.panel === key), onclick: () => this.editor.view({ panel: ui.panel === key ? null : key, replacing: null }) }, icon(glyph), t(words))));
    const key = `${ui.panel}|${ui.mediaKind}|${ui.topic}|${ui.replacing}|${this.editor.mine.length}|${this.editor.media.length}`;
    if (key !== this.shownPanel || ui.panel === "media") {
      this.shownPanel = key;
      this.panel.replaceChildren(...this.content().filter((n): n is Node => n !== null));
    }
    this.panel.closest(".ce-main")?.classList.toggle("no-panel", ui.panel === null);
  }

  private content(): (Node | null)[] {
    switch (this.editor.ui.panel) {
      case "templates":
        return this.templates();
      case "text":
        return this.texts();
      case "media":
        return this.mediaPanel();
      case "elements":
        return this.elements();
      case "dynamic":
        return this.dynamic();
      default:
        return [];
    }
  }

  /** A tile that adds `make()` on click, or where it is dropped. */
  private adder(node: HTMLElement, make: () => Element): HTMLElement {
    node.draggable = true;
    node.addEventListener("click", () => this.editor.add(make()));
    node.addEventListener("dragstart", (event) => {
      this.editor.dragging = make;
      event.dataTransfer?.setData("text/plain", "");
      if (event.dataTransfer) event.dataTransfer.effectAllowed = "copy";
    });
    node.addEventListener("dragend", () => (this.editor.dragging = null));
    return node;
  }

  private id(): string {
    return this.editor.store.nextId();
  }

  private templates(): (Node | null)[] {
    const ui = this.editor.ui;
    const chip = (key: typeof ui.topic, words: string) => h("button", { type: "button", class: `chip${ui.topic === key ? " on" : ""}`, onclick: () => this.editor.view({ topic: key }) }, words);
    const page = this.editor.page;
    const tiles = ui.topic === "mine"
      ? this.editor.mine.map((mine) => thumb(mine.doc, mine.name, this.editor, () => this.editor.store.replace(resizeTo(mine.doc, page))))
      : templates.filter((tpl) => ui.topic === "all" || tpl.topic === ui.topic)
        .map((tpl) => thumb(tpl.make(page.w, page.h, t), t(`Tpl${tpl.key}`), this.editor, () => this.editor.store.replace(tpl.make(page.w, page.h, t))));
    return [
      h("div", { class: "ce-ph" }, t("Templates")),
      h("div", { class: "chips" }, chip("all", t("TopicAll")), ...topics.map((topic) => chip(topic, t(`Topic_${topic}`))), chip("mine", t("Mine", this.editor.mine.length))),
      tiles.length > 0 ? h("div", { class: "ce-tgrid" }, ...tiles) : h("p", { class: "ce-help" }, t("MineEmpty")),
      h("p", { class: "ce-help" }, t("TemplateHelp")),
    ];
  }

  private texts(): (Node | null)[] {
    const kinds: [TextKind, string][] = [["title", "TextTitle"], ["subtitle", "TextSubtitle"], ["body", "TextBody"]];
    return [
      h("div", { class: "ce-ph" }, t("Text")),
      ...kinds.map(([kind, words]) => this.adder(
        h("button", { type: "button", class: `ce-ttile ${kind}` }, h("span", {}, t(words)), h("small", {}, `${textSizes[kind]} px`)),
        () => makeText(this.id(), kind, t(words), this.editor.page))),
      h("p", { class: "ce-help" }, t("TextHelp")),
    ];
  }

  private mediaPanel(): (Node | null)[] {
    const editor = this.editor;
    const ui = editor.ui;
    const used = new Set(editor.store.chosen.map((el) => el.media).filter((m): m is string => !!m));
    const shown = editor.media.filter((m) => m.video === (ui.mediaKind === "video") && m.name.toLocaleLowerCase().includes(ui.mediaSearch.toLocaleLowerCase()));
    const count = (video: boolean) => editor.media.filter((m) => m.video === video).length;
    const search = h("input", { type: "search", value: ui.mediaSearch, placeholder: ui.mediaKind === "video" ? t("SearchVideo") : t("SearchImage"), "aria-label": t("SearchMedia") });
    search.addEventListener("input", () => {
      ui.mediaSearch = search.value;
      grid.replaceChildren(...this.mediaTiles(editor.media.filter((m) => m.video === (ui.mediaKind === "video") && m.name.toLocaleLowerCase().includes(search.value.toLocaleLowerCase())), used));
    });
    search.addEventListener("keydown", (event) => event.stopPropagation());
    const grid = h("div", { class: "ce-mgrid" }, ...this.mediaTiles(shown, used));
    const file = h("input", { type: "file", class: "sr-only", multiple: true, accept: "image/*,video/*", "aria-label": t("Import") });
    file.addEventListener("change", () => void importFiles(editor, file.files));
    const kindTab = (video: boolean) => h("button", { type: "button", class: (ui.mediaKind === "video") === video ? "on" : "", onclick: () => editor.view({ mediaKind: video ? "video" : "image" }) },
      t(video ? "Videos" : "Images", count(video)));
    return [
      h("div", { class: "ce-ph" }, t("Media"), h("label", { class: "btn btn-secondary btn-small" }, icon("upload", true), t("Import"), file)),
      ui.replacing ? h("div", { class: "ce-replacing" }, ui.replacing === "bg" ? t("ChoosingBackground") : t("ChoosingReplacement"),
        h("button", { type: "button", class: "link-button", onclick: () => editor.view({ replacing: null }) }, t("Cancel"))) : null,
      h("div", { class: "ce-seg full" }, kindTab(false), kindTab(true)),
      h("div", { class: "field search" }, icon("search", true), search),
      grid,
      editor.media.length === 0 ? h("p", { class: "ce-help" }, t("NoMediaYet")) : null,
    ];
  }

  private mediaTiles(list: MediaItem[], used: Set<string>): HTMLElement[] {
    const editor = this.editor;
    return list.map((media) => {
      const tile = h("button", { type: "button", class: `ce-mthumb${used.has(media.id) ? " used" : ""}`, title: media.name, "aria-label": media.name },
        h("img", { src: `/media/${media.id}/thumbnail`, alt: "", loading: "lazy", draggable: "false" }),
        media.video ? h("span", { class: "dur" }, clock(media.duration)) : null);
      if (editor.ui.replacing) {
        tile.addEventListener("click", () => replace(editor, media));
        return tile;
      }
      return this.adder(tile, () => makeMedia(this.id(), media, editor.page));
    });
  }

  /** Elements that change by themselves on the screen: Flux RSS and Météo, each there while its application is installed and on, and the countdown, always there (rules 11 bis and 11 quinquies). */
  private dynamic(): (Node | null)[] {
    const boot = this.editor.boot;
    return [
      h("div", { class: "ce-ph" }, t("Dynamic")),
      h("p", { class: "ce-help" }, t("DynamicHelp")),
      boot.rss ? this.adder(h("button", { type: "button", class: "ce-wrow", "data-add": "rss" }, h("span", { class: "pastille is-rss" }, icon("rss", true)), h("span", {}, h("b", {}, t("KindRss")), h("small", {}, t("RssHint")))),
        () => makeRss(this.id(), this.editor.page)) : null,
      boot.weather ? this.adder(h("button", { type: "button", class: "ce-wrow", "data-add": "weather" }, h("span", { class: "pastille is-weather" }, icon("cloud-sun", true)), h("span", {}, h("b", {}, t("KindWeather")), h("small", {}, t("WeatherHint")))),
        () => makeWeather(this.id(), this.editor.page)) : null,
      this.adder(h("button", { type: "button", class: "ce-wrow", "data-add": "countdown" }, h("span", { class: "pastille is-countdown" }, icon("timer", true)), h("span", {}, h("b", {}, t("KindCountdown")), h("small", {}, t("CountdownHint")))),
        () => makeCountdown(this.id(), this.editor.page)),
      h("p", { class: "ce-help" }, t("DynamicAddHelp")),
    ];
  }

  private elements(): (Node | null)[] {
    const page = this.editor.page;
    const ui = this.editor.ui;
    const shape = (key: string, words: string, make: () => Element) => this.adder(h("button", { type: "button", class: "ce-shp", title: words, "aria-label": words }, h("i", { class: `s-${key}` })), make);
    const shapes = [
      shape("rect", t("Shape_rect"), () => makeShape(this.id(), "rect", page)),
      shape("rounded", t("Shape_rounded"), () => makeShape(this.id(), "rect", page, true)),
      shape("ellipse", t("Shape_ellipse"), () => makeShape(this.id(), "ellipse", page)),
      shape("pill", t("Shape_pill"), () => makeShape(this.id(), "pill", page)),
      shape("frame", t("Shape_frame"), () => makeShape(this.id(), "frame", page)),
      shape("line", t("Shape_line"), () => makeShape(this.id(), "line", page)),
      ...arrows.map((turn) => this.adder(h("button", { type: "button", class: "ce-shp", title: t("Shape_arrow"), "aria-label": t("Shape_arrow") },
        h("span", { class: "arrow", style: `transform:rotate(${turn}deg)` }, icon("arrow-right", true))), () => makeArrow(this.id(), turn, page))),
    ];
    const names = Object.keys(icons);
    const search = h("input", { type: "search", value: ui.iconSearch, placeholder: t("SearchIcon"), "aria-label": t("SearchIcon") });
    const grid = h("div", { class: "ce-igrid" });
    const fillIcons = () => grid.replaceChildren(...names.filter((n) => n.includes(search.value.trim().toLowerCase())).map((name) =>
      this.adder(h("button", { type: "button", title: name, "aria-label": name }, iconDrawing(name)), () => makeIcon(this.id(), name, page))));
    search.addEventListener("input", () => {
      ui.iconSearch = search.value;
      fillIcons();
    });
    search.addEventListener("keydown", (event) => event.stopPropagation());
    fillIcons();
    return [
      h("div", { class: "ce-ph" }, t("Elements")),
      h("div", { class: "ce-grp" }, t("ShapesArrows")),
      h("div", { class: "ce-sgrid" }, ...shapes),
      h("div", { class: "ce-grp" }, t("KindQr")),
      this.adder(h("button", { type: "button", class: "ce-wrow" }, h("span", { class: "pastille" }, icon("qr", true)), h("span", {}, h("b", {}, t("KindQr")), h("small", {}, t("QrHint")))), () => makeQr(this.id(), page)),
      h("div", { class: "ce-grp" }, t("Icons"), h("span", {}, String(names.length))),
      h("div", { class: "field search" }, icon("search", true), search),
      grid,
    ];
  }
}

/** The media chosen becomes the media of the element being replaced, or the background (rules 10 and 14). */
function replace(editor: Editor, media: MediaItem): void {
  const target = editor.ui.replacing;
  editor.ui.replacing = null;
  if (target === "bg") {
    editor.page.bgMedia = media.id;
    editor.store.commit();
    return;
  }
  const el = target ? editor.store.find(target) : undefined;
  if (!el) return;
  editor.store.update(el.id, { type: media.video ? "video" : "image", media: media.id });
}

/** One of « Mes modèles » at the size of the page, as a copy. */
function resizeTo(doc: Page, page: Page): Page {
  const copy = JSON.parse(JSON.stringify(doc)) as Page;
  return copy.w === page.w && copy.h === page.h ? copy : resize(copy, page.w, page.h);
}

/** A small drawing of a page, by the engine itself. */
export function thumb(doc: Page, name: string, editor: Editor, pick: () => void): HTMLElement {
  const mini = h("span", { class: "mini", style: `--ratio:${doc.w} / ${doc.h}` });
  mini.setAttribute("aria-hidden", "true");
  const tile = h("button", { type: "button", class: "ce-tthumb", "aria-label": name, onclick: pick }, mini, h("b", {}, name));
  requestAnimationFrame(() => {
    const drawn = drawPage(doc, { source: editor.source, still: true });
    mini.append(drawn);
    fitInto(drawn, doc, mini.clientWidth, mini.clientHeight);
  });
  return tile;
}

function iconDrawing(name: string): SVGSVGElement {
  const node = document.createElementNS("http://www.w3.org/2000/svg", "svg");
  node.setAttribute("viewBox", "0 0 24 24");
  node.setAttribute("class", "i");
  node.innerHTML = icons[name] ?? "";
  return node;
}

function clock(seconds: number): string {
  const s = Math.round(seconds);
  return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, "0")}`;
}
