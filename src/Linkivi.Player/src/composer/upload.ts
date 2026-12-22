// « Importer… » of the Médias tab (compositions.md, rule 5) and the calls that save (rules 18 to 21): the server's answers, nothing more.
import type { Page } from "../composition/page.ts";
import { t } from "./dom.ts";
import type { Editor, SavedTemplate } from "./editor.ts";
import type { MediaItem } from "./factory.ts";

export function token(): string {
  return document.querySelector<HTMLInputElement>('input[name="__RequestVerificationToken"]')?.value ?? "";
}

/** Why the offer refused a file, and the link that helps (medias.md, rules 10 bis and 10 ter). */
interface ImportNote {
  text: string;
  linkText: string | null;
  link: string | null;
}

interface CheckedFile {
  file: File;
  seconds: number;
  refusal: string | null;
}

/** import.js of the back office: the files compared with the offer before they are sent. */
interface ImportCheck {
  check(files: File[]): Promise<CheckedFile[]>;
  note(checked: CheckedFile): Promise<ImportNote | null>;
}

/** The files join the library and appear first in the tab; a video still converting comes later. */
export async function importFiles(editor: Editor, files: FileList | null): Promise<void> {
  if (!files || files.length === 0) return;
  const offer = (window as unknown as { linkiviImport?: ImportCheck }).linkiviImport;
  const checked = (await offer?.check(Array.from(files))) ?? Array.from(files).map((file) => ({ file, seconds: 0, refusal: null }));
  const over = checked.find((c) => c.refusal !== null);
  const early = over && offer ? await offer.note(over) : null;
  const taken = checked.filter((c) => c.refusal === null);
  if (early && taken.length === 0) {
    editor.toast(early.text, early);
    return;
  }
  const body = new FormData();
  (early ? taken : checked).forEach((c) => body.append("files", c.file));
  editor.toast(t("Importing"));
  try {
    const answer = await fetch("/compositions/media", { method: "POST", body, headers: { RequestVerificationToken: token() }, credentials: "same-origin" });
    if (!answer.ok) throw new Error(String(answer.status));
    const result = (await answer.json()) as { media: MediaItem[]; refused: string[]; converting: string[]; note: ImportNote | null };
    editor.media.unshift(...result.media);
    const note = early ?? result.note;
    const said = [
      note?.text ?? "",
      note !== null && result.note !== null ? "" : result.refused.length > 0 ? t("ImportRefused", result.refused.join(", ")) : "",
      result.converting.length > 0 ? t("ImportConverting", result.converting.join(", ")) : "",
    ].filter((s) => s !== "");
    editor.toast(said.length > 0 ? said.join(" ") : t("Imported"), note);
    const first = result.media[0];
    editor.view({ mediaKind: first?.video ? "video" : first ? "image" : editor.ui.mediaKind, mediaSearch: "" });
  } catch {
    editor.toast(t("ImportFailed"));
  }
}

export type SaveAnswer = { kind: "saved"; id: string; version: number } | { kind: "changed" } | { kind: "gone" } | { kind: "failed" };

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
