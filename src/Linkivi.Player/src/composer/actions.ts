// The everyday actions on what is chosen (compositions.md, rules 7 and 17): the small bar, the right click and the keys share them.
import { t } from "./dom.ts";
import type { Editor } from "./editor.ts";

export interface Action {
  icon: string;
  label: string;
  run: () => void;
  danger?: boolean;
  /** Shown with its words in the small bar. */
  short?: boolean;
}

export function duplicate(editor: Editor): void {
  if (!editor.store.duplicate(editor.store.selected)) editor.toast(t("Full"));
}

export function remove(editor: Editor): void {
  editor.store.remove(editor.store.selected);
}

/** Locks what is chosen, or unlocks it when all of it is locked. */
export function toggleLock(editor: Editor): void {
  const chosen = editor.store.chosen;
  const lock = !chosen.every((el) => el.locked);
  chosen.forEach((el) => (el.locked = lock));
  editor.store.commit();
}

/** The actions, null for a separator. */
export function actions(editor: Editor): (Action | null)[] {
  const locked = editor.store.chosen.every((el) => el.locked);
  const ids = () => editor.store.selected;
  return [
    { icon: "copy", label: t("Duplicate"), run: () => duplicate(editor), short: true },
    null,
    { icon: "front", label: t("ToFront"), run: () => editor.store.order(ids(), "front") },
    { icon: "back", label: t("ToBack"), run: () => editor.store.order(ids(), "back") },
    { icon: locked ? "unlock" : "lock", label: locked ? t("Unlock") : t("Lock"), run: () => toggleLock(editor) },
    null,
    { icon: "trash", label: t("Delete"), run: () => remove(editor), danger: true },
  ];
}
