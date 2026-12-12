// The right column (compositions.md, rule 6): « Réglages » and « Calques ». Calques: front at the top, drag to reorder,
// the eye hides, the padlock locks.
import type { Element } from "../composition/page.ts";
import type { Canvas } from "./canvas.ts";
import { h, icon, t } from "./dom.ts";
import type { Editor } from "./editor.ts";
import { settings } from "./settings.ts";

export function layerName(editor: Editor, el: Element): string {
  switch (el.type) {
    case "text":
      return (el.text ?? "").split("\n")[0]!.slice(0, 40) || t("KindText");
    case "image":
    case "video":
      return `${t(el.type === "video" ? "KindVideo" : "KindImage")} · ${editor.mediaNamed(el.media)?.name ?? t("NoMedia")}`;
    case "shape":
      return t(`Shape_${el.kind ?? "rect"}`);
    case "qr":
      return el.url ? `${t("KindQr")} · ${el.url.replace(/^https?:\/\//, "")}` : t("KindQr");
    case "icon":
      return t("KindIcon");
    case "rss":
      return editor.feedRead(el.url ?? "")?.title || t("KindRss");
    case "weather":
      return el.text ? `${t("KindWeather")} · ${el.text}` : t("KindWeather");
    case "countdown":
      return el.text ? `${t("KindCountdown")} · ${el.text}` : t("KindCountdown");
  }
}

const glyphs: Readonly<Record<Element["type"], string>> = { text: "type", image: "image", video: "play", shape: "shapes", qr: "qr", icon: "star", rss: "rss", weather: "cloud-sun", countdown: "timer" };

export class Side {
  readonly root: HTMLElement;
  private readonly tabs: HTMLElement;
  private readonly body: HTMLElement;

  private readonly editor: Editor;
  private readonly canvas: Canvas;

  constructor(editor: Editor, canvas: Canvas) {
    this.editor = editor;
    this.canvas = canvas;
    this.tabs = h("div", { class: "ce-tabs", role: "tablist" });
    this.body = h("div", { class: "ce-sbody" });
    this.root = h("aside", { class: "ce-side", "aria-label": t("Settings") }, this.tabs, this.body);
    editor.store.on(() => this.render());
  }

  render(): void {
    const editor = this.editor;
    if (editor.ui.editing) return;
    const tab = (key: "settings" | "layers", words: string, extra?: string) =>
      h("button", { type: "button", role: "tab", class: editor.ui.side === key ? "on" : "", "aria-selected": String(editor.ui.side === key), onclick: () => editor.view({ side: key }) },
        words, extra ? h("small", {}, extra) : null);
    this.tabs.replaceChildren(tab("settings", t("Settings")), tab("layers", t("Layers"), String(editor.page.els.length)));
    const scroll = this.body.scrollTop;
    this.body.replaceChildren(...(editor.ui.side === "settings" ? settings(editor, this.canvas) : this.layers()));
    this.body.scrollTop = scroll;
  }

  private layers(): HTMLElement[] {
    const store = this.editor.store;
    const els = store.page.els;
    let dragged: string | null = null;
    const rows = [...els].reverse().map((el) => {
      const index = els.indexOf(el);
      const node = h("div", { class: `ce-ly${store.selected.includes(el.id) ? " on" : ""}${el.hidden ? " hid" : ""}`, draggable: "true", "data-id": el.id },
        h("span", { class: "grip", "aria-hidden": "true" }, icon("grip", true)),
        h("span", { class: "th", style: `color:${el.color ?? el.fill ?? "currentColor"}` }, icon(glyphs[el.type], true)),
        h("button", { type: "button", class: "nm", onclick: (event: Event) => {
          const shift = (event as MouseEvent).shiftKey;
          store.select(shift ? (store.selected.includes(el.id) ? store.selected.filter((s) => s !== el.id) : [...store.selected, el.id]) : [el.id]);
        } }, layerName(this.editor, el)),
        h("button", { type: "button", class: `ic${el.hidden ? " on" : ""}`, title: el.hidden ? t("Show") : t("Hide"), "aria-label": el.hidden ? t("Show") : t("Hide"),
          onclick: () => { el.hidden = !el.hidden; store.commit(); } }, icon(el.hidden ? "eye-off" : "eye", true)),
        h("button", { type: "button", class: `ic${el.locked ? " on" : ""}`, title: el.locked ? t("Unlock") : t("Lock"), "aria-label": el.locked ? t("Unlock") : t("Lock"),
          onclick: () => { el.locked = !el.locked; store.commit(); } }, icon(el.locked ? "lock" : "unlock", true)));
      node.addEventListener("dragstart", (event) => {
        dragged = el.id;
        event.dataTransfer?.setData("text/plain", el.id);
        node.classList.add("dragging");
      });
      node.addEventListener("dragend", () => node.classList.remove("dragging"));
      node.addEventListener("dragover", (event) => {
        if (!dragged) return;
        event.preventDefault();
        node.classList.add("over");
      });
      node.addEventListener("dragleave", () => node.classList.remove("over"));
      node.addEventListener("drop", (event) => {
        event.preventDefault();
        if (dragged && dragged !== el.id) store.order([dragged], index);
        dragged = null;
      });
      return node;
    });
    return [
      h("p", { class: "ce-help" }, t("LayersHelp")),
      ...rows,
      h("div", { class: "ce-ly bg-row" }, h("span", { class: "grip" }), h("span", { class: "th", style: `background:${store.page.bg}` }),
        h("button", { type: "button", class: "nm", onclick: () => store.select([]) }, t("PageBackground"))),
    ];
  }
}
