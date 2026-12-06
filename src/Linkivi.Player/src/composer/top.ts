// The top of the composer (compositions.md, rule 4): back to the list or the Compositions page, the lists that use it, the name, the saving state, Annuler and Rétablir, the menu ⋯,
// « Aperçu » and « Terminé »; and the keys of rule 17.
import type { Page } from "../composition/page.ts";
import { duplicate, remove } from "./actions.ts";
import { askName, confirmDanger, preview } from "./dialogs.ts";
import { h, icon, t } from "./dom.ts";
import type { Editor } from "./editor.ts";
import type { Saver } from "./save.ts";
import { saveTemplate } from "./upload.ts";

export function topBar(editor: Editor, saver: Saver): HTMLElement {
  const back = editor.boot.back;
  const name = h("input", { class: "ce-name", type: "text", value: editor.name, maxlength: 60, "aria-label": t("Name") });
  name.addEventListener("change", () => {
    const next = name.value.trim();
    if (next) editor.name = next;
    name.value = editor.name;
    saver.soon();
  });
  name.addEventListener("keydown", (event) => {
    event.stopPropagation();
    if (event.key === "Enter" || event.key === "Escape") name.blur();
  });
  const undo = h("button", { type: "button", class: "icon-btn lg", title: t("Undo"), "aria-label": t("Undo"), onclick: () => editor.store.undo() }, icon("undo"));
  const redo = h("button", { type: "button", class: "icon-btn lg", title: t("Redo"), "aria-label": t("Redo"), onclick: () => editor.store.redo() }, icon("redo"));
  const refresh = () => {
    undo.disabled = !editor.store.canUndo;
    redo.disabled = !editor.store.canRedo;
  };
  editor.store.on(refresh);
  refresh();

  const menu = h("div", { class: "ce-menu down", role: "menu", hidden: true },
    h("button", { type: "button", role: "menuitem", onclick: () => { menu.hidden = true; void keepAsTemplate(editor); } }, icon("template", true), t("SaveAsTemplate")),
    h("hr"),
    h("button", { type: "button", role: "menuitem", class: "danger", onclick: () => { menu.hidden = true; void revert(editor); } }, icon("undo", true), t("Revert")));
  const more = h("button", { type: "button", class: "icon-btn lg", title: t("More"), "aria-label": t("More"), "aria-haspopup": "menu", onclick: () => (menu.hidden = !menu.hidden) }, icon("more"));
  document.addEventListener("pointerdown", (event) => {
    if (!menu.hidden && !menu.contains(event.target as Node) && !more.contains(event.target as Node)) menu.hidden = true;
  });

  const finish = async () => {
    if (saver.isNew && editor.page.els.length === 0 && !saver.dirty) {
      location.href = back;
      return;
    }
    if (await saver.now()) location.href = `${back}${back.includes("?") ? "&" : "?"}done=Saved`;
  };
  return h("header", { class: "ce-top" },
    h("a", { class: "btn btn-ghost btn-small", href: back }, icon("arrow-left", true), editor.boot.backLabel),
    h("span", { class: "ce-vsep" }), name, saver.status, usedIn(editor.boot.usedIn),
    h("span", { class: "ce-grow" }), undo, redo, h("span", { class: "ce-grow" }),
    h("span", { class: "ce-more" }, more, menu),
    h("button", { type: "button", class: "btn btn-secondary", onclick: () => preview(editor.page, editor.preview) }, icon("eye", true), t("Preview")),
    h("button", { type: "button", class: "btn btn-primary", "data-done": true, onclick: () => void finish() }, icon("check", true), t("Done")));
}

/** « Dans 2 listes : Accueil, Siège · part au prochain « Publier » » (compositions.md, rule 1 sexies); nothing when no list uses it. */
function usedIn(lists: string[]): HTMLElement | null {
  if (lists.length === 0) return null;
  const words = t(lists.length === 1 ? "UsedInOne" : "UsedInMany", String(lists.length), lists.join(", "));
  return h("span", { class: "ce-used", title: words }, icon("list", true), words);
}

async function keepAsTemplate(editor: Editor): Promise<void> {
  const name = await askName(t("SaveAsTemplateTitle"), t("TemplateName"), editor.name, t("Save"), 60);
  if (!name) return;
  const saved = await saveTemplate(name, editor.page);
  if (!saved) {
    editor.toast(t("TemplateFailed"));
    return;
  }
  editor.mine.unshift(saved);
  editor.toast(t("TemplateSaved", saved.name));
  editor.store.emit("view");
}

async function revert(editor: Editor): Promise<void> {
  if (!(await confirmDanger(t("RevertTitle"), t("RevertText"), t("Revert")))) return;
  editor.store.replace(JSON.parse(editor.opened) as Page);
}

/** The keys of the composer, when no field has the focus (rule 17). */
export function keys(editor: Editor): void {
  const store = editor.store;
  document.addEventListener("keydown", (event) => {
    const target = event.target as HTMLElement;
    if (editor.ui.editing || target.isContentEditable || /^(INPUT|TEXTAREA|SELECT)$/.test(target.tagName) || document.querySelector(".ce-veil, .ce-pv")) return;
    const ctrl = event.ctrlKey || event.metaKey;
    const key = event.key.toLowerCase();
    const done = () => event.preventDefault();
    if (ctrl && key === "z" && !event.shiftKey) { done(); store.undo(); }
    else if (ctrl && (key === "y" || (key === "z" && event.shiftKey))) { done(); store.redo(); }
    else if (ctrl && key === "d") { done(); duplicate(editor); }
    else if (ctrl && key === "c") { store.copy(store.selected); }
    else if (ctrl && key === "v") { done(); if (!store.paste()) editor.toast(t("Full")); }
    else if (ctrl && key === "a") { done(); store.select(store.page.els.filter((el) => !el.hidden).map((el) => el.id)); }
    else if (key === "delete" || key === "backspace") { if (store.selected.length > 0) { done(); remove(editor); } }
    else if (key === "escape") { store.select([]); }
    else if (key === "enter" && store.chosen.length === 1 && store.chosen[0]!.type === "text") { done(); editor.write(store.chosen[0]!.id); }
    else if (key.startsWith("arrow") && store.selected.length > 0) {
      done();
      const step = event.shiftKey ? 10 : 1;
      const dx = key === "arrowleft" ? -step : key === "arrowright" ? step : 0;
      const dy = key === "arrowup" ? -step : key === "arrowdown" ? step : 0;
      store.chosen.filter((el) => !el.locked).forEach((el) => {
        el.x = Math.round((el.x + dx) * 100) / 100;
        el.y = Math.round((el.y + dy) * 100) / 100;
      });
      store.commit();
    }
  });
}
