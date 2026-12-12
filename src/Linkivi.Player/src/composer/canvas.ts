// The page in the middle (compositions.md, rule 7): drawn by the shared engine, scaled to the space, with the frame of what is chosen,
// the small bar above it, the guides and the zoom bar.
import { drawPage, fill } from "../composition/render.ts";
import { round, type Element } from "../composition/page.ts";
import { bounds } from "./arrange.ts";
import { clamp, h, icon, t } from "./dom.ts";
import type { Editor } from "./editor.ts";
import { makeText } from "./factory.ts";
import { actions } from "./actions.ts";

const zooms = [0.1, 0.15, 0.2, 0.25, 0.33, 0.5, 0.67, 0.75, 1, 1.25, 1.5, 2];

export class Canvas {
  readonly root: HTMLElement;
  readonly scroll: HTMLElement;
  readonly stage: HTMLElement;
  readonly pageBox: HTMLElement;
  readonly overlay: HTMLElement;
  private drawn: HTMLElement | null = null;
  private readonly empty: HTMLElement;
  private readonly zoomValue: HTMLElement;
  private guides: { xs: number[]; ys: number[] } = { xs: [], ys: [] };
  private frame: { x: number; y: number; w: number; h: number } | null = null;

  private readonly editor: Editor;

  constructor(editor: Editor) {
    this.editor = editor;
    this.pageBox = h("div", { class: "ce-pagebox" });
    this.overlay = h("div", { class: "ce-overlay" });
    this.stage = h("div", { class: "ce-stage" }, this.pageBox, this.overlay);
    this.scroll = h("div", { class: "ce-scroll" }, this.stage);
    this.empty = h("div", { class: "ce-empty", hidden: true },
      h("div", { class: "in" }, h("b", {}, t("EmptyTitle")), t("EmptyText"),
        h("div", { class: "acts" },
          h("button", { class: "btn btn-secondary", type: "button", onclick: () => this.addTitle() }, icon("type", true), t("EmptyTitleButton")),
          h("button", { class: "btn btn-secondary", type: "button", onclick: () => editor.view({ panel: "media", replacing: null }) }, icon("image", true), t("EmptyImage")),
          h("button", { class: "btn btn-secondary", type: "button", onclick: () => editor.view({ panel: "templates" }) }, icon("template", true), t("EmptyTemplate")))));
    this.zoomValue = h("span", { class: "val" });
    const zoomBar = h("div", { class: "ce-zoom" },
      h("button", { class: "icon-btn", type: "button", title: t("ZoomOut"), "aria-label": t("ZoomOut"), onclick: () => this.step(-1) }, icon("minus", true)),
      this.zoomValue,
      h("button", { class: "icon-btn", type: "button", title: t("ZoomIn"), "aria-label": t("ZoomIn"), onclick: () => this.step(1) }, icon("plus", true)),
      h("button", { class: "btn btn-ghost btn-small", type: "button", onclick: () => editor.view({ zoom: null }) }, icon("fit", true), t("Fit")),
      h("button", { class: "icon-btn", type: "button", title: t("Shortcuts"), "aria-label": t("Shortcuts"), "data-shortcuts": true }, icon("keyboard", true)));
    this.root = h("div", { class: "ce-center" }, this.scroll, this.empty, zoomBar);
    new ResizeObserver(() => this.layout()).observe(this.root);
    this.scroll.addEventListener("wheel", (event) => {
      if (!event.ctrlKey) return;
      event.preventDefault();
      this.step(event.deltaY < 0 ? 1 : -1);
    }, { passive: false });
    editor.store.on((what) => {
      if (what === "page" || what === "feed") this.draw();
      else if (what === "view") this.layout();
      else this.decorate();
    });
  }

  get scale(): number {
    return this.editor.ui.scale;
  }

  /** The page drawn again, every element at its place; the texts tell their real height. */
  draw(): void {
    const page = this.editor.page;
    const node = drawPage(page, this.editor.drawing);
    if (this.drawn) this.drawn.replaceWith(node);
    else this.pageBox.append(node);
    this.drawn = node;
    this.measure();
    this.empty.hidden = page.els.length > 0 || document.querySelector(".ce-veil") !== null;
    this.layout();
  }

  /** The element drawn again alone, during a gesture or after a setting that does not change the page's order. */
  redraw(el: Element): void {
    const node = this.nodeOf(el.id);
    if (!node) return;
    node.style.left = `${el.x}px`;
    node.style.top = `${el.y}px`;
    node.style.width = `${el.w}px`;
    if (el.type !== "text") node.style.height = `${el.h}px`;
    node.style.transform = `rotate(${el.rot}deg)`;
    node.style.opacity = String(el.opacity);
    if (el.type === "text" || el.type === "shape" || el.type === "rss" || el.type === "weather" || el.type === "countdown") fill(node, el, this.editor.drawing);
    this.measure();
    this.decorate();
  }

  nodeOf(id: string): HTMLElement | null {
    return this.drawn?.querySelector<HTMLElement>(`[data-id="${CSS.escape(id)}"]`) ?? null;
  }

  /** A text's box is as tall as its lines: kept in the page without a step of history. */
  private measure(): void {
    this.editor.page.els.forEach((el) => {
      if (el.type !== "text" || el.hidden) return;
      const height = this.nodeOf(el.id)?.offsetHeight;
      if (height && Math.abs(height - el.h) > 0.5) el.h = round(height);
    });
  }

  /** The page scaled to the space (or to the zoom chosen) and centred. */
  layout(): void {
    const page = this.editor.page;
    const width = this.scroll.clientWidth;
    const height = this.scroll.clientHeight;
    if (width === 0 || height === 0) return;
    const fit = Math.min((width - 96) / page.w, (height - 140) / page.h);
    const scale = this.editor.ui.zoom ?? Math.max(0.02, fit);
    this.editor.ui.scale = scale;
    const stageW = Math.max(width, page.w * scale + 96);
    const stageH = Math.max(height, page.h * scale + 140);
    this.stage.style.width = `${stageW}px`;
    this.stage.style.height = `${stageH}px`;
    this.pageBox.style.cssText = `left:${(stageW - page.w * scale) / 2}px;top:${Math.max(48, (stageH - page.h * scale) / 2 - 24)}px;width:${page.w * scale}px;height:${page.h * scale}px`;
    if (this.drawn) this.drawn.style.transform = `scale(${scale})`;
    this.zoomValue.textContent = `${Math.round(scale * 100)} %`;
    this.decorate();
  }

  private step(direction: 1 | -1): void {
    const now = this.scale;
    const next = direction > 0 ? zooms.find((z) => z > now + 0.001) : [...zooms].reverse().find((z) => z < now - 0.001);
    this.editor.view({ zoom: next ?? now });
  }

  /** Page pixels from a pointer on the screen. */
  toPage(clientX: number, clientY: number): { x: number; y: number } {
    const box = this.pageBox.getBoundingClientRect();
    return { x: (clientX - box.left) / this.scale, y: (clientY - box.top) / this.scale };
  }

  showGuides(xs: number[], ys: number[]): void {
    this.guides = { xs, ys };
    this.decorate();
  }

  showFrame(frame: { x: number; y: number; w: number; h: number } | null): void {
    this.frame = frame;
    this.decorate();
  }

  /** The frames of what is chosen, its handles, the guides and the small bar, in screen pixels over the page. */
  decorate(): void {
    const s = this.scale;
    const left = this.pageBox.offsetLeft;
    const top = this.pageBox.offsetTop;
    const at = (x: number, y: number, w: number, hh: number) => `left:${left + x * s}px;top:${top + y * s}px;width:${w * s}px;height:${hh * s}px`;
    const chosen = this.editor.store.chosen;
    const parts: Node[] = [];
    if (chosen.length === 1 && this.editor.ui.editing === null) {
      const el = chosen[0]!;
      const frame = h("div", { class: `ce-sel${el.locked ? " locked" : ""}`, style: `${at(el.x, el.y, el.w, el.h)};transform:rotate(${el.rot}deg)` });
      if (!el.locked) {
        (["nw", "ne", "sw", "se"] as const).forEach((corner) => frame.append(h("i", { class: `h-${corner}`, "data-handle": corner })));
        frame.append(h("span", { class: "rot", "data-handle": "rot", title: t("Rotate") }));
      }
      parts.push(frame);
    } else if (chosen.length > 1) {
      chosen.forEach((el) => parts.push(h("div", { class: "ce-sel multi", style: `${at(el.x, el.y, el.w, el.h)};transform:rotate(${el.rot}deg)` })));
      const all = bounds(chosen);
      parts.push(h("div", { class: "ce-sel group", style: at(all.x, all.y, all.w, all.h) }));
    }
    this.guides.xs.forEach((x) => parts.push(h("div", { class: "ce-guide v", style: `left:${left + x * s}px;top:${top - 16}px;height:${this.editor.page.h * s + 32}px` })));
    this.guides.ys.forEach((y) => parts.push(h("div", { class: "ce-guide hz", style: `top:${top + y * s}px;left:${left - 16}px;width:${this.editor.page.w * s + 32}px` })));
    if (this.frame) parts.push(h("div", { class: "ce-marquee", style: at(this.frame.x, this.frame.y, this.frame.w, this.frame.h) }));
    if (chosen.length > 0 && this.editor.ui.editing === null && this.frame === null && this.guides.xs.length + this.guides.ys.length === 0) {
      const all = bounds(chosen);
      parts.push(this.floatBar(left + all.x * s, top + all.y * s, top + (all.y + all.h) * s));
    }
    this.overlay.replaceChildren(...parts);
  }

  /** Dupliquer, Premier plan, Arrière-plan, Verrouiller, Supprimer, above what is chosen (below when there is no room). */
  private floatBar(x: number, above: number, below: number): HTMLElement {
    const bar = h("div", { class: "ce-float", role: "toolbar", "aria-label": t("QuickActions") },
      ...actions(this.editor).map((action) => action === null ? h("span", { class: "sep" }) :
        h("button", { class: `btn${action.danger ? " del" : ""}`, type: "button", title: action.label, "aria-label": action.label, onclick: action.run },
          icon(action.icon, true), action.short ? action.label : null)));
    const y = above - 54 > this.scroll.scrollTop + 4 ? above - 54 : below + 40;
    bar.style.left = `${clamp(x, 8, this.stage.offsetWidth - 380)}px`;
    bar.style.top = `${y}px`;
    return bar;
  }

  private addTitle(): void {
    const store = this.editor.store;
    this.editor.add(makeText(store.nextId(), "title", t("NewTitle"), this.editor.page));
  }
}
