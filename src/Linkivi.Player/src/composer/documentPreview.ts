// The preview of a Google Docs content in its window (applications.md, rule 129 ter): the pages drawn by the player's own drawing, following
// the fields as they change. A click goes on to the next pages. The server gives the pages and the times of each choice.
import { drawDocument } from "../document/render.ts";
import type { DocumentPage } from "../document/pages.ts";
import { secondsOf } from "./feedPreview.ts";

interface DocumentData {
  /** The pages by « scroll », « whole », « scroll-trim » and « whole-trim ». */
  pages: Record<string, DocumentPage[]>;
  /** The seconds of « Défilement » by speed, « slow » or « slow-trim ». */
  seconds: Record<string, number>;
  backgrounds: Record<string, string>;
}

/** The fields that change the drawing. */
const drawn = ["Layout", "Speed", "Seconds", "Trim", "Surround"];

const clock = (seconds: number) => `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, "0")}`;

const fill = (template: string | undefined, ...values: (string | number)[]) => values.reduce<string>((text, value, i) => text.replace(`{${i}}`, String(value)), template ?? "");

function wire(form: HTMLFormElement, stage: HTMLElement): void {
  const node = form.querySelector("[data-document-data]");
  if (!node?.textContent) return;
  const data = JSON.parse(node.textContent) as DocumentData;
  const value = (name: string) => (form.elements.namedItem(name) as RadioNodeList | HTMLInputElement | null)?.value ?? "";
  let again = 0;
  let turn = 0;
  let elapsed = 0;
  let began = 0;

  const draw = async (): Promise<void> => {
    const mine = ++turn;
    window.clearTimeout(again);
    if (!stage.isConnected) return;
    const layout = value("Layout") || "scroll";
    const trim = (form.elements.namedItem("Trim") as HTMLInputElement | null)?.checked ? "-trim" : "";
    const pages = data.pages[(layout === "scroll" ? "scroll" : "whole") + trim];
    const each = Math.max(1, secondsOf(value("Seconds")) || 20);
    const views = Math.ceil(pages.length / (layout === "two" ? 2 : 1));
    const total = layout === "scroll" ? data.seconds[value("Speed") + trim] : views * each;
    form.querySelector("[data-document-speed]")!.textContent = clock(data.seconds[value("Speed") + trim]);
    form.querySelector("[data-document-each]")!.textContent = fill(form.dataset.totalTemplate, views, value("Seconds"));
    form.querySelector("[data-document-total]")!.textContent = clock(views * each);
    if (elapsed >= total * 1000) elapsed = 0;
    began = performance.now();
    const show = { pages, layout, secondsPerView: each, background: data.backgrounds[value("Surround")] ?? data.backgrounds.dark };
    try {
      const shown = await drawDocument(stage, { show, totalMs: total * 1000, elapsedMs: elapsed, source: (url) => Promise.resolve(url), wanted: () => mine === turn });
      if (shown) again = window.setTimeout(() => { elapsed = 0; void draw(); }, total * 1000 - elapsed);
    } catch {
      // A page that cannot be read: the preview keeps what it shows, and the next change draws again.
    }
  };

  form.addEventListener("input", (event) => {
    if (!drawn.includes((event.target as HTMLInputElement).name)) return;
    elapsed = 0;
    void draw();
  });
  const advance = () => {
    const layout = value("Layout");
    elapsed += performance.now() - began;
    const each = Math.max(1, secondsOf(value("Seconds")) || 20) * 1000;
    elapsed = layout === "scroll" ? elapsed + 8000 : (Math.floor(elapsed / each) + 1) * each;
    void draw();
  };
  stage.addEventListener("click", advance);
  stage.addEventListener("keydown", (event) => {
    if (event.key !== "Enter" && event.key !== " ") return;
    event.preventDefault();
    advance();
  });
  let size = "";
  new ResizeObserver(() => {
    const now = `${stage.clientWidth} ${stage.clientHeight}`;
    if (now === size) return;
    size = now;
    void draw();
  }).observe(stage);
}

const wired = new WeakSet<HTMLElement>();

/** Every Google Docs window not yet wired. */
export function documentPreviews(): void {
  document.querySelectorAll<HTMLElement>("[data-document-preview]").forEach((stage) => {
    const form = stage.closest("form");
    if (!form || wired.has(stage)) return;
    wired.add(stage);
    wire(form, stage);
  });
}
