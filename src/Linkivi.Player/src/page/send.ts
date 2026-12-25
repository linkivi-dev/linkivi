// The page sent to the server, by the editor or by an import: the animated card of the actions, then the page that says it is done.
import { t } from "../composer/dom.ts";
import { token } from "../composer/upload.ts";
import type { PagePackage } from "./document.ts";

interface ActionCard {
  begin(kind: string): boolean;
  leave(kind: string): void;
  stop(): void;
}

const card = () => (window as unknown as { linkiviAction?: ActionCard }).linkiviAction;

export interface Refusal {
  text: string;
  /** « name »: the field to fill. */
  reason?: string;
}

/** Leaves for `host.dataset.done` once saved; otherwise why not. */
export async function save(host: HTMLElement, target: string, name: string, page: PagePackage): Promise<Refusal | null> {
  if (card()?.begin("save") === false) return null;
  try {
    const answer = await fetch(`/media/pages/${target}`, {
      method: "PUT",
      credentials: "same-origin",
      headers: { "Content-Type": "application/json", RequestVerificationToken: token() },
      body: JSON.stringify({ version: Number(host.dataset.version ?? 0), name, ...page, playlistId: host.dataset.playlist ?? null, at: host.dataset.at ? Number(host.dataset.at) : null }),
    });
    if (answer.ok) {
      card()?.leave("save");
      window.location.assign(host.dataset.done!);
      return null;
    }
    const said = (await answer.json().catch(() => ({}))) as Partial<Refusal>;
    card()?.stop();
    return { text: said.text ?? t("JsNoNetwork"), ...(said.reason ? { reason: said.reason } : {}) };
  } catch {
    card()?.stop();
    return { text: t("JsNoNetwork") };
  }
}

/** « 4,2 Mo », « 380 Ko ». */
export function weight(bytes: number): string {
  const language = document.documentElement.lang || "fr";
  return bytes >= 1024 * 1024
    ? t("JsMb", (bytes / (1024 * 1024)).toLocaleString(language, { maximumFractionDigits: 1 }))
    : t("JsKb", Math.max(1, Math.round(bytes / 1024)).toLocaleString(language));
}

export const maxBytes = 20 * 1024 * 1024;

export function bytesOf(data: string | null | undefined): number {
  return data ? Math.floor((data.length * 3) / 4) : 0;
}
