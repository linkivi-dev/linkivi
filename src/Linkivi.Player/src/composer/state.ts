// What the composer holds: the page, what is chosen, the history for Annuler / Rétablir (compositions.md, rules 15 to 17).
import { blankPage, maxElements, round, type Element, type Page } from "../composition/page.ts";

export type Listener = (what: Change) => void;

/** « page »: the page changed (draw it again and save); « selection »: only what is chosen; « view »: the panels; « feed »: articles came. */
export type Change = "page" | "selection" | "view" | "feed";

export const historyLength = 100;

export class Store {
  page: Page;
  selected: string[] = [];
  private past: string[] = [];
  private future: string[] = [];
  private readonly listeners: Listener[] = [];
  private last: string;
  private clipboard: Element[] = [];
  private counter: number;

  constructor(page: Page | null) {
    this.page = page ?? blankPage();
    this.last = JSON.stringify(this.page);
    this.counter = 0;
    this.count();
  }

  /** The next ids never meet one the page already has. */
  private count(): void {
    this.counter = this.page.els.reduce((most, el) => Math.max(most, Number(el.id.replace(/\D/g, "")) || 0), this.counter);
  }

  on(listener: Listener): void {
    this.listeners.push(listener);
  }

  emit(what: Change): void {
    this.listeners.forEach((listener) => listener(what));
  }

  get chosen(): Element[] {
    return this.selected.map((id) => this.find(id)).filter((el): el is Element => el !== undefined);
  }

  find(id: string): Element | undefined {
    return this.page.els.find((el) => el.id === id);
  }

  nextId(): string {
    this.counter += 1;
    return `e${this.counter}`;
  }

  select(ids: string[]): void {
    this.selected = ids.filter((id) => this.find(id));
    this.emit("selection");
  }

  /** Remembers the page as it is now, so that Annuler comes back here; then tells the listeners. */
  commit(): void {
    const now = JSON.stringify(this.page);
    if (now === this.last) {
      this.emit("page");
      return;
    }
    this.past.push(this.last);
    if (this.past.length > historyLength) this.past.shift();
    this.future = [];
    this.last = now;
    this.selected = this.selected.filter((id) => this.find(id));
    this.emit("page");
  }

  get canUndo(): boolean {
    return this.past.length > 0;
  }

  get canRedo(): boolean {
    return this.future.length > 0;
  }

  undo(): void {
    const previous = this.past.pop();
    if (previous === undefined) return;
    this.future.push(this.last);
    this.restore(previous);
  }

  redo(): void {
    const next = this.future.pop();
    if (next === undefined) return;
    this.past.push(this.last);
    this.restore(next);
  }

  /** The whole page changes (a template, « Revenir à l'ouverture »); Annuler comes back to the page before. */
  replace(page: Page): void {
    this.page = page;
    this.count();
    this.selected = [];
    this.commit();
  }

  private restore(json: string): void {
    this.last = json;
    this.page = JSON.parse(json) as Page;
    this.count();
    this.selected = this.selected.filter((id) => this.find(id));
    this.emit("page");
  }

  /** Changes these settings of an element; `commit` false while a gesture goes on (the end commits). */
  update(id: string, patch: Partial<Element>, commit = true): void {
    const el = this.find(id);
    if (!el || (el.locked && touchesBox(patch))) return;
    Object.assign(el, patch);
    if (commit) this.commit();
  }

  /** Adds an element at the front and chooses it; false when the page is full (rule 24). */
  add(el: Element): boolean {
    if (this.page.els.length >= maxElements) return false;
    this.page.els.push(el);
    this.count();
    this.selected = [el.id];
    this.commit();
    return true;
  }

  remove(ids: string[]): void {
    this.page.els = this.page.els.filter((el) => !ids.includes(el.id));
    this.selected = this.selected.filter((id) => !ids.includes(id));
    this.commit();
  }

  /** Copies of the elements, a little lower and to the right, chosen instead. */
  duplicate(ids: string[], offset = 40): boolean {
    const copies = this.page.els.filter((el) => ids.includes(el.id)).map((el) => ({ ...el, id: this.nextId(), x: round(el.x + offset), y: round(el.y + offset), locked: false }));
    if (copies.length === 0 || this.page.els.length + copies.length > maxElements) return false;
    this.page.els.push(...copies);
    this.selected = copies.map((el) => el.id);
    this.commit();
    return true;
  }

  copy(ids: string[]): void {
    this.clipboard = this.page.els.filter((el) => ids.includes(el.id)).map((el) => ({ ...el }));
  }

  paste(): boolean {
    if (this.clipboard.length === 0 || this.page.els.length + this.clipboard.length > maxElements) return false;
    const copies = this.clipboard.map((el) => ({ ...el, id: this.nextId(), x: round(el.x + 40), y: round(el.y + 40) }));
    this.clipboard = copies.map((el) => ({ ...el }));
    this.page.els.push(...copies);
    this.selected = copies.map((el) => el.id);
    this.commit();
    return true;
  }

  /** « Premier plan », « Arrière-plan », one step forward or back, or to a place in the layers (from the back, 0). */
  order(ids: string[], where: "front" | "back" | "up" | "down" | number): void {
    const els = this.page.els;
    const moving = els.filter((el) => ids.includes(el.id));
    if (moving.length === 0) return;
    if (where === "front" || where === "back") {
      const rest = els.filter((el) => !ids.includes(el.id));
      this.page.els = where === "front" ? [...rest, ...moving] : [...moving, ...rest];
    } else if (typeof where === "number") {
      const rest = els.filter((el) => !ids.includes(el.id));
      rest.splice(Math.max(0, Math.min(rest.length, where)), 0, ...moving);
      this.page.els = rest;
    } else {
      const index = els.indexOf(moving[0]!);
      const target = where === "up" ? index + 1 : index - 1;
      if (target < 0 || target >= els.length) return;
      els.splice(index, 1);
      els.splice(target, 0, moving[0]!);
    }
    this.commit();
  }
}

function touchesBox(patch: Partial<Element>): boolean {
  return patch.x !== undefined || patch.y !== undefined || patch.w !== undefined || patch.h !== undefined || patch.rot !== undefined;
}
