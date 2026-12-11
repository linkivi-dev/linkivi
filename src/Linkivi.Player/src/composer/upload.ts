// « Importer… » of the Médias tab (compositions.md, rule 5) and the calls that save (rules 18 to 21): the server's answers, nothing more.
import type { Page } from "../composition/page.ts";
import { t } from "./dom.ts";
import type { Editor, SavedTemplate } from "./editor.ts";
import type { MediaItem } from "./factory.ts";

export function token(): string {
  return document.querySelector<HTMLInputElement>('input[name="__RequestVerificationToken"]')?.value ?? "";
}

/** The files join the library and appear first in the tab; a video still converting comes later. */
export async function importFiles(editor: Editor, files: FileList | null): Promise<void> {
  if (!files || files.length === 0) return;
  const body = new FormData();
  Array.from(files).forEach((file) => body.append("files", file));
  editor.toast(t("Importing"));
  try {
    const answer = await fetch("/compositions/media", { method: "POST", body, headers: { RequestVerificationToken: token() }, credentials: "same-origin" });
    if (!answer.ok) throw new Error(String(answer.status));
    const result = (await answer.json()) as { media: MediaItem[]; refused: string[]; converting: string[] };
    editor.media.unshift(...result.media);
    const said = [
      result.refused.length > 0 ? t("ImportRefused", result.refused.join(", ")) : "",
      result.converting.length > 0 ? t("ImportConverting", result.converting.join(", ")) : "",
    ].filter((s) => s !== "");
    editor.toast(said.length > 0 ? said.join(" ") : t("Imported"));
    const first = result.media[0];
    editor.view({ mediaKind: first?.video ? "video" : first ? "image" : editor.ui.mediaKind, mediaSearch: "" });
  } catch {
    editor.toast(t("ImportFailed"));
  }
}

export type SaveAnswer = { kind: "saved"; id: string; version: number } | { kind: "changed" } | { kind: "gone" } | { kind: "plan" } | { kind: "failed" };

/** Where a new composition goes besides its list: the part of a scene, or the place of the composition it copies (compositions.md, rules 2 ter and 2 quater). */
export interface SaveTarget {
  sceneId: string | null;
  part: number | null;
  replaces: string | null;
  fixed: boolean;
  /** The folder of the Compositions page it was made in (interface.md, rule 21). */
  folder: string | null;
}

export async function savePage(id: string | null, version: number, name: string, doc: Page, playlistId: string | null, at: number | null, target?: SaveTarget): Promise<SaveAnswer> {
  try {
    const answer = await fetch(`/compositions/${id ?? "new"}`, {
      method: "PUT",
      credentials: "same-origin",
      headers: { "Content-Type": "application/json", RequestVerificationToken: token() },
      body: JSON.stringify({ version, name, doc, playlistId, at, ...(id === null && target ? target : {}) }),
    });
    if (answer.status === 409) return { kind: "changed" };
    if (answer.status === 404) return { kind: "gone" };
    if (answer.status === 403) return { kind: "plan" };
    if (!answer.ok) return { kind: "failed" };
    const saved = (await answer.json()) as { id: string; version: number };
    return { kind: "saved", id: saved.id, version: saved.version };
  } catch {
    return { kind: "failed" };
  }
}

export async function saveTemplate(name: string, doc: Page): Promise<SavedTemplate | null> {
  try {
    const answer = await fetch("/compositions/templates", {
      method: "PUT",
      credentials: "same-origin",
      headers: { "Content-Type": "application/json", RequestVerificationToken: token() },
      body: JSON.stringify({ name, doc }),
    });
    return answer.ok ? ((await answer.json()) as SavedTemplate) : null;
  } catch {
    return null;
  }
}
