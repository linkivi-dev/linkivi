// Saving by itself (compositions.md, rules 18 to 20): one second after the last change; the state at the top; « Recharger » when the
// composition changed elsewhere; the browser asks before leaving with a change not saved.
import { h, icon, t } from "./dom.ts";
import type { Editor } from "./editor.ts";
import { savePage } from "./upload.ts";

export type SaveState = "saved" | "saving" | "failed" | "idle";

export class Saver {
  readonly status: HTMLElement;
  private timer = 0;
  private saved: string | null;
  private running: Promise<void> | null = null;
  private stopped = false;
  private version: number;
  private id: string | null;
  private at: number | null;

  private readonly editor: Editor;

  constructor(editor: Editor) {
    this.editor = editor;
    this.status = h("span", { class: "ce-saved", role: "status", "aria-live": "polite" });
    this.version = editor.boot.version;
    this.id = editor.boot.id;
    this.at = editor.boot.at;
    this.saved = this.id ? this.snapshot() : null;
    this.show(this.id ? "saved" : "idle");
    editor.store.on((what) => {
      if (what === "page") this.soon();
    });
    window.addEventListener("beforeunload", (event) => {
      if (this.dirty && !this.stopped) {
        event.preventDefault();
        event.returnValue = "";
      }
    });
  }

  get dirty(): boolean {
    return this.snapshot() !== this.saved;
  }

  get isNew(): boolean {
    return this.id === null;
  }

  /** A new composition still blank is not created yet: closing the tool leaves nothing behind. */
  private get untouched(): boolean {
    const page = this.editor.page;
    return this.id === null && page.els.length === 0 && page.bg.toUpperCase() === "#FFFFFF" && !page.bgMedia;
  }

  private snapshot(): string {
    return JSON.stringify([this.editor.name, this.editor.page]);
  }

  /** Saves one second after the last change. */
  soon(): void {
    if (this.stopped) return;
    window.clearTimeout(this.timer);
    this.timer = window.setTimeout(() => void this.now(), 1000);
  }

  /** Saves what is not saved yet; waits for a save already on its way. */
  async now(): Promise<boolean> {
    window.clearTimeout(this.timer);
    while (this.running) await this.running;
    if (this.stopped) return false;
    if (!this.dirty || this.untouched) return true;
    let ok = false;
    this.running = (async () => {
      const sent = this.snapshot();
      this.show("saving");
      const boot = this.editor.boot;
      const answer = await savePage(this.id, this.version, this.editor.name, this.editor.page, boot.playlistId, this.at, { sceneId: boot.sceneId, part: boot.part, replaces: boot.replaces, fixed: boot.fixedPart, folder: boot.folder ?? null });
      switch (answer.kind) {
        case "saved":
          this.version = answer.version;
          if (this.id === null) {
            this.id = answer.id;
            const from = this.editor.boot.playlistId;
            history.replaceState(null, "", `/compositions/${answer.id}${from ? `?playlist=${from}` : ""}`);
          }
          this.saved = sent;
          ok = true;
          this.show(this.dirty ? "saving" : "saved");
          if (this.dirty) this.soon();
          break;
        case "changed":
          this.stop(t("ChangedElsewhere"));
          break;
        case "gone":
          this.stop(t("Gone"));
          break;
        case "plan":
          this.stop(t("PlanCompositions"));
          break;
        default:
          this.show("failed");
      }
    })();
    await this.running;
    this.running = null;
    return ok;
  }

  private show(state: SaveState): void {
    const parts: Node[] = [];
    if (state === "saved") parts.push(icon("cloud-check", true), document.createTextNode(t("Saved")));
    if (state === "saving") parts.push(document.createTextNode(t("Saving")));
    if (state === "failed") {
      parts.push(icon("alert", true), document.createTextNode(t("NotSaved")),
        h("button", { type: "button", class: "link-button", onclick: () => void this.now() }, t("Retry")));
    }
    this.status.className = `ce-saved ${state}`;
    this.status.replaceChildren(...parts);
  }

  /** Nothing more is saved: a message across the top with the way out (rule 20 and the cases of the spec). */
  private stop(message: string): void {
    this.stopped = true;
    const back = this.editor.boot.back;
    document.querySelector(".ce-banner")?.remove();
    document.querySelector(".ce")?.prepend(h("div", { class: "ce-banner", role: "alert" }, icon("alert", true), h("span", {}, message),
      h("a", { class: "btn btn-secondary btn-small", href: location.pathname }, t("Reload")),
      h("a", { class: "btn btn-ghost btn-small", href: back }, this.editor.boot.backLabel)));
    this.status.className = "ce-saved failed";
    this.status.replaceChildren(icon("alert", true), document.createTextNode(t("NotSaved")));
  }
}
