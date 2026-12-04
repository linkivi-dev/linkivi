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
    const answer = await fetch("/playlists/compositions/media", { method: "POST", body, headers: { RequestVerificationToken: token() }, credentials: "same-origin" });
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

export type SaveAnswer = { kind: "saved"; contentId: string; version: number } | { kind: "changed" } | { kind: "gone" } | { kind: "failed" };

export async function savePage(playlistId: string, contentId: string | null, version: number, name: string, doc: Page, at: number | null): Promise<SaveAnswer> {
  try {
    const answer = await fetch(`/playlists/${playlistId}/compositions/${contentId ?? "new"}`, {
      method: "PUT",
      credentials: "same-origin",
      headers: { "Content-Type": "application/json", RequestVerificationToken: token() },
      body: JSON.stringify({ version, name, doc, at }),
    });
    if (answer.status === 409) return { kind: "changed" };
    if (answer.status === 404) return { kind: "gone" };
    if (!answer.ok) return { kind: "failed" };
    const saved = (await answer.json()) as { contentId: string; version: number };
    return { kind: "saved", contentId: saved.contentId, version: saved.version };
  } catch {
    return { kind: "failed" };
  }
}

export async function saveTemplate(name: string, doc: Page): Promise<SavedTemplate | null> {
  try {
    const answer = await fetch("/playlists/compositions/templates", {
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
