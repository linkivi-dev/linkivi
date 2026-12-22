// The composer's entry (ADR 0022): the full-screen tool on its page, and the drawings of compositions elsewhere in the back-office
// (rows of a playlist, preview of a reader), and the previews of a Flux RSS, a Météo, a Google Sheets and a Google Docs content.
import { blankPage, resize, type Page } from "../composition/page.ts";
import { drawPage, fitInto } from "../composition/render.ts";
import { Canvas } from "./canvas.ts";
import { h, icon, setup, t, type Texts } from "./dom.ts";
import { Editor, type Boot } from "./editor.ts";
import { wire } from "./gestures.ts";
import { Side } from "./layers.ts";
import { Left } from "./left.ts";
import { Saver } from "./save.ts";
import { start } from "./start.ts";
import { keys, topBar } from "./top.ts";
import { windowOf } from "./dialogs.ts";
import { documentPreviews } from "./documentPreview.ts";
import { feedPreviews } from "./feedPreview.ts";
import { sheetPreviews } from "./sheetPreview.ts";
import { weatherPreviews } from "./weatherPreview.ts";
import "../feed/feed.css";
import "../weather/page.css";
import "../sheet/sheet.css";
import "../document/document.css";

function read<T>(id: string): T | null {
  const node = document.getElementById(id);
  if (!node?.textContent) return null;
  try {
    return JSON.parse(node.textContent) as T;
  } catch {
    return null;
  }
}

function boot(host: HTMLElement): void {
  const data = read<Boot>("composer-data");
  if (!data) return;
  setup(read<Texts>("composer-texts") ?? {}, data.sprite);
  const size = data.size ?? (data.portrait ? { w: 1080, h: 1920 } : { w: 1920, h: 1080 });
  const first = data.doc ? (data.copy && (data.doc.w !== size.w || data.doc.h !== size.h) ? resize(data.doc, size.w, size.h) : data.doc) : blankPage(size.w, size.h);
  const editor = new Editor(data, first);
  const canvas = new Canvas(editor);
  const left = new Left(editor);
  const side = new Side(editor, canvas);
  const saver = new Saver(editor);
  const main = h("div", { class: "ce-main" }, left.rail, left.panel, canvas.root, side.root);
  const narrow = h("div", { class: "ce-narrow" }, h("b", {}, t("Narrow")), h("a", { class: "btn btn-secondary", href: data.back }, icon("arrow-left", true), data.backLabel));
  host.replaceChildren(topBar(editor, saver), main, narrow);
  wire(editor, canvas);
  keys(editor);
  canvas.root.querySelector("[data-shortcuts]")?.addEventListener("click", () => shortcuts());
  left.render();
  side.render();
  canvas.draw();
  if (data.copy) saver.soon();
  else if (!data.id) start(editor);
  canvas.draw();
  if (document.fonts) void document.fonts.ready.then(() => canvas.draw());
}

function shortcuts(): void {
  const lines: [string, string][] = [
    ["Ctrl + Z", "Undo"], ["Ctrl + Y", "Redo"], ["Ctrl + D", "Duplicate"], ["Ctrl + C / Ctrl + V", "CopyPaste"], ["Ctrl + A", "SelectAll"],
    ["Suppr", "Delete"], ["Échap", "Deselect"], ["← ↑ → ↓", "Nudge"], ["Maj", "ShiftHelp"], ["Entrée", "WriteText"],
  ];
  const close = () => veil.remove();
  const veil = windowOf(t("Shortcuts"), [h("div", { class: "modal-body" }, h("dl", { class: "ce-keys" }, ...lines.map(([k, words]) => [h("dt", {}, h("kbd", {}, k)), h("dd", {}, t(words))])))], [], close);
  document.querySelector(".ce")?.append(veil);
}

/** Every [data-composition] of the back-office: the page drawn by the same engine, fitted to its box. */
function drawings(): void {
  document.querySelectorAll<HTMLElement>("[data-composition]").forEach((box) => {
    if (box.dataset.drawn) return;
    let page: Page;
    try {
      page = JSON.parse(box.dataset.composition ?? "") as Page;
    } catch {
      return;
    }
    box.dataset.drawn = "1";
    const units = box.closest<HTMLElement>("[data-countdown-units]")?.dataset.countdownUnits;
    const zone = box.closest<HTMLElement>("[data-tz]")?.dataset.tz || undefined;
    const drawn = drawPage(page, {
      source: (media, src) => (media ? `/media/${media}${box.dataset.still ? "/thumbnail" : ""}` : src ?? null),
      still: !!box.dataset.still,
      zone,
      ...(units ? { texts: { CountdownUnits: units } } : {}),
    });
    box.replaceChildren(drawn);
    const fit = () => fitInto(drawn, page, box.clientWidth, box.clientHeight);
    fit();
    new ResizeObserver(fit).observe(box);
  });
}

function ready(): void {
  const host = document.getElementById("composer");
  if (host && !host.dataset.ready) {
    host.dataset.ready = "1";
    boot(host);
  }
  drawings();
  feedPreviews();
  weatherPreviews();
  sheetPreviews();
  documentPreviews();
}

if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", ready);
else ready();
document.addEventListener("enhancedload", ready);
document.addEventListener("linkivi:drawings", drawings);
