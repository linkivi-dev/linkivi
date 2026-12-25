// The page editor (applications.md, rules 141 and 143): the three codes and the files on the left, the page beside them as it is written.
import { h, icon, t } from "../composer/dom.ts";
import { colored, escape, explain, type Part } from "./colors.ts";
import { fold, isWhole, usesInternet, type PagePackage } from "./document.ts";
import { blank, modelOf, textsOf } from "./models.ts";
import { Preview, type PreviewError } from "./preview.ts";
import { bytesOf, save, weight } from "./send.ts";

type Tab = Part | "files";

const tabs: readonly Tab[] = ["html", "css", "js", "files"];
const labels: Record<Part, string> = { html: "HTML", css: "CSS", js: "JavaScript" };

/** The page is drawn again once the typing stops. */
const pauseMs = 400;

export class PageEditor {
  private readonly root: HTMLElement;
  private readonly area: HTMLTextAreaElement;
  private readonly name: HTMLInputElement;
  private readonly preview: Preview;
  private page: PagePackage = { html: "", css: "", js: "", files: {} };
  private tab: Tab = "html";
  private changed = false;
  private leaving = false;
  /** The code written before another model was chosen. */
  private before: { name: string; page: PagePackage; model: string } | null = null;
  private model = blank;
  /** The window of the models, beside the editor of a new page only. */
  private readonly models: HTMLDialogElement | null;
  private error: PreviewError | "silent" | null = null;
  private refusal: string | null = null;
  private timer = 0;
  /** Counts the models asked for: only the last one is taken. */
  private asked = 0;
  private drawing: Promise<void> = Promise.resolve();

  constructor(root: HTMLElement) {
    this.root = root;
    this.models = root.parentElement!.querySelector("[data-models]");
    this.area = this.find("textarea");
    this.name = this.find("[data-page-name]");
    this.preview = new Preview(this.find("[data-stage]"), (error) => {
      this.error = error;
      this.tell();
    });
    this.listen();
    if (root.dataset.htmlEditor === "new") {
      void this.start(root.dataset.model!, true);
    } else {
      void this.load(root.dataset.htmlEditor!);
    }
  }

  private find<T extends HTMLElement>(selector: string): T {
    return this.root.querySelector<T>(selector)!;
  }

  private async load(id: string): Promise<void> {
    const button = this.find<HTMLButtonElement>("[data-save]");
    button.disabled = true;
    this.area.readOnly = true;
    try {
      const answer = await fetch(`/media/pages/${id}/content`, { credentials: "same-origin" });
      if (!answer.ok) throw new Error(String(answer.status));
      this.use({ name: this.root.dataset.name ?? "", page: (await answer.json()) as PagePackage });
      this.area.readOnly = false;
      button.disabled = false;
    } catch {
      this.refusal = t("JsLoadFailed");
      this.tell();
    }
  }

  /** Starts again from a model, chosen in the window of the models or in the editor. */
  private async start(model: string, first = false): Promise<void> {
    const button = this.find<HTMLButtonElement>("[data-save]");
    if (first) button.disabled = true;
    const turn = ++this.asked;
    let page: PagePackage;
    try {
      page = await modelOf(model);
    } catch {
      if (turn !== this.asked) return;
      this.refusal = t(button.disabled ? "JsLoadFailed" : "JsModelFailed");
      this.tell();
      return;
    }
    if (turn !== this.asked) return;
    button.disabled = false;
    const kept = this.changed ? { name: this.name.value, page: this.page, model: this.model } : this.before;
    this.changed = false;
    this.refusal = null;
    this.use({ name: this.showModel(model), page }, textsOf(page));
    this.before = first ? null : kept;
    this.tell();
    if (first && model === blank) this.name.select();
  }

  /** The picture and the name of the model beside « Changer de modèle »; the name that the page takes. */
  private showModel(model: string): string {
    this.model = model;
    const tile = this.models!.querySelector<HTMLElement>(`[data-model="${model}"]`)!;
    const name = tile.querySelector(".tile-name")!.textContent!;
    this.find("[data-model-name]").textContent = name;
    const picture = tile.querySelector("img");
    const shown = this.find<HTMLImageElement>("[data-model-picture]");
    shown.hidden = !picture;
    if (picture) shown.src = picture.src;
    return model === blank ? t("JsNewName") : name;
  }

  private use({ name, page }: { name: string; page: PagePackage }, tab: Tab = "html"): void {
    this.page = page;
    this.error = null;
    this.name.value = name;
    this.open(tab);
    window.clearTimeout(this.timer);
    this.draw();
  }

  private open(tab: Tab): void {
    this.tab = tab;
    this.root.querySelectorAll<HTMLElement>("[data-tab]").forEach((button) => {
      const here = button.dataset.tab === tab;
      button.setAttribute("aria-selected", String(here));
      button.tabIndex = here ? 0 : -1;
    });
    this.find("[data-code]").hidden = tab === "files";
    this.find(".html-files").hidden = tab !== "files";
    if (tab === "files") {
      this.listFiles();
    } else {
      this.area.value = this.page[tab];
      this.area.setAttribute("aria-label", t("JsCode", labels[tab]));
      this.area.scrollTop = this.area.scrollLeft = 0;
      this.color();
    }
    this.tell();
  }

  private color(): void {
    if (this.tab === "files") return;
    this.find("pre").innerHTML = `${colored(this.page[this.tab], this.tab)}\n`;
    this.number();
    this.follow();
  }

  private number(): void {
    if (this.tab === "files") return;
    const wrong = this.error && this.error !== "silent" && this.error.part === this.tab ? this.error.line : 0;
    const count = this.page[this.tab].split("\n").length;
    this.find(".code-lines div").innerHTML = Array.from({ length: count }, (_, i) => `<span${i + 1 === wrong ? ' class="is-error"' : ""}>${i + 1}</span>`).join("");
  }

  private follow(): void {
    this.find("pre").style.transform = `translate(${-this.area.scrollLeft}px, ${-this.area.scrollTop}px)`;
    this.find(".code-lines div").style.transform = `translateY(${-this.area.scrollTop}px)`;
  }

  private draw(calm = false): void {
    this.timer = 0;
    this.drawing = this.preview.show(this.page, calm);
  }

  private change(): void {
    this.changed = true;
    this.before = null;
    this.refusal = null;
    window.clearTimeout(this.timer);
    this.timer = window.setTimeout(() => this.draw(true), pauseMs);
  }

  /** The line under the code: a refusal, the first error, what needs the Internet, or that all is well. */
  private tell(): void {
    const state = this.find("[data-state]");
    const net = usesInternet(this.page);
    const wrong = this.refusal ?? (this.error === "silent" ? t("JsSilent") : this.error ? this.words(this.error) : null);
    state.className = `code-state ${wrong ? "is-error" : net ? "is-net" : "is-ok"}`;
    state.replaceChildren(icon(wrong ? "alert" : net ? "wifi-off" : "check", true), h("span", {}, wrong ?? t(net ? "JsNet" : "JsOk")));
    if (this.before) {
      state.append(h("button", { type: "button", class: "link-button", onclick: () => this.takeBack() }, t("JsUndo")));
    }
    this.root.querySelectorAll<HTMLElement>("[data-tab]").forEach((button) => {
      button.classList.toggle("has-error", !!this.error && this.error !== "silent" && this.error.part === button.dataset.tab);
    });
    this.number();
  }

  private words(error: PreviewError): string {
    const said = explain(error.message, t);
    if (error.line <= 0) return t("JsError", said);
    return error.part === this.tab ? t("JsLine", error.line, said) : t("JsLineOf", error.line, labels[error.part], said);
  }

  private takeBack(): void {
    const before = this.before;
    this.before = null;
    if (before) {
      this.showModel(before.model);
      this.use(before, textsOf(before.page));
    }
    this.changed = true;
  }

  private listFiles(): void {
    const names = Object.keys(this.page.files);
    this.find("[data-files-none]").hidden = names.length > 0;
    this.find("[data-files]").replaceChildren(
      ...names.map((name) => {
        const file = this.page.files[name];
        const image = file.type.startsWith("image/") && file.data;
        return h(
          "li",
          { class: "file-row" },
          image ? h("img", { src: `data:${file.type};base64,${file.data}`, alt: "" }) : h("span", { class: "ic" }, icon("journal")),
          h("span", {}, h("b", { title: name }, name), h("small", {}, weight(bytesOf(file.data)))),
          h(
            "span",
            {},
            tagOf(name, file.type) ? h("button", { type: "button", class: "btn btn-secondary btn-small", onclick: () => this.insert(name) }, t("JsInsert")) : null,
            h("button", { type: "button", class: "icon-btn file-remove", "aria-label": t("JsRemove", name), title: t("JsRemove", name), onclick: () => this.remove(name) }, icon("trash", true)),
          ),
        );
      }),
    );
  }

  private insert(name: string): void {
    const tag = tagOf(name, this.page.files[name].type)!;
    const html = this.page.html;
    const end = isWhole(html) ? html.toLowerCase().lastIndexOf("</body") : -1;
    this.page.html = end >= 0 ? `${html.slice(0, end)}${tag}\n${html.slice(end)}` : `${html}${html && !html.endsWith("\n") ? "\n" : ""}${tag}`;
    this.change();
    this.open("html");
    this.area.scrollTop = this.area.scrollHeight;
  }

  private remove(name: string): void {
    const files = { ...this.page.files };
    delete files[name];
    this.page.files = files;
    this.change();
    this.listFiles();
  }

  private async add(files: FileList): Promise<void> {
    const added = { ...this.page.files };
    for (const file of Array.from(files)) {
      const address = await new Promise<string>((done, fail) => {
        const reader = new FileReader();
        reader.onload = () => done(reader.result as string);
        reader.onerror = () => fail(reader.error);
        reader.readAsDataURL(file);
      });
      const clean = file.name.normalize("NFD").replace(/[\u0300-\u036f]/g, "").replace(/[^\w.-]+/g, "-");
      added[clean] = { type: file.type || "application/octet-stream", data: address.slice(address.indexOf(",") + 1) };
    }
    this.page.files = added;
    this.change();
    this.listFiles();
  }

  private async save(): Promise<void> {
    window.clearTimeout(this.timer);
    // The picture kept is the one of this code, not of what was there before the last keys or the last model.
    if (this.timer) this.draw(true);
    await this.drawing;
    const whole = isWhole(this.page.html);
    const still = await this.preview.still(whole);
    this.leaving = true;
    const refusal = await save(this.root, this.root.dataset.htmlEditor!, this.name.value, { ...this.page, still: still === null ? null : fold(still, this.page) });
    if (!refusal) return;
    this.leaving = false;
    this.refusal = refusal.text;
    this.tell();
    if (refusal.reason === "name") this.name.focus();
  }

  private listen(): void {
    const { area, root } = this;
    let free = false;
    area.addEventListener("input", () => {
      if (this.tab === "files") return;
      this.page[this.tab] = area.value;
      this.color();
      this.change();
    });
    area.addEventListener("scroll", () => this.follow());
    area.addEventListener("keydown", (event) => {
      if (event.key === "Escape") {
        free = true;
        event.stopPropagation();
      } else if (event.key === "Tab" && !free && !event.shiftKey) {
        event.preventDefault();
        // The only way that keeps the browser's own « Annuler ».
        document.execCommand("insertText", false, "  ");
      } else if (event.key !== "Shift") {
        free = false;
      }
    });
    this.find(".html-tabs").addEventListener("keydown", (event) => {
      const step = { ArrowRight: 1, ArrowLeft: -1 }[event.key];
      if (!step) return;
      this.open(tabs[(tabs.indexOf(this.tab) + step + tabs.length) % tabs.length]);
      this.find(`[data-tab="${this.tab}"]`).focus();
    });
    root.querySelectorAll<HTMLElement>("[data-tab]").forEach((button) => button.addEventListener("click", () => this.open(button.dataset.tab as Tab)));
    this.name.addEventListener("input", () => (this.changed = true));
    this.find("[data-restart]").addEventListener("click", () => this.draw());
    this.find("[data-save]").addEventListener("click", () => void this.save());
    this.find<HTMLInputElement>("[data-add-files]").addEventListener("change", (event) => {
      const input = event.target as HTMLInputElement;
      if (input.files) void this.add(input.files).finally(() => (input.value = ""));
    });
    root.addEventListener("change", (event) => {
      const input = event.target as HTMLInputElement;
      if (input.name === "preview-format") this.find("[data-stage]").classList.toggle("is-portrait", input.value === "portrait");
      if (input.name === "html-view") this.find(".modal-split-media").dataset.view = input.value;
    });
    const models = this.models;
    if (models) {
      this.find("[data-change-model]").addEventListener("click", () => models.showModal());
      models.addEventListener("click", (event) => {
        const target = event.target as HTMLElement;
        const tile = target.closest<HTMLElement>("[data-model]");
        if (tile) {
          event.preventDefault();
          void this.start(tile.dataset.model!);
        }
        if (tile || target === models || target.closest("[data-models-close]")) models.close();
      });
    }
    window.addEventListener("beforeunload", (event) => {
      if ((this.changed || this.before) && !this.leaving) event.preventDefault();
    });
  }
}

/** What « Insérer » writes for a file, or null when it is not something to place in the page. */
function tagOf(name: string, type: string): string | null {
  const path = escape(name);
  if (type.startsWith("image/")) return `<img src="${path}" alt="">`;
  if (type.startsWith("video/")) return `<video src="${path}" autoplay muted loop playsinline></video>`;
  if (type.startsWith("audio/")) return `<audio src="${path}" autoplay></audio>`;
  if (type === "text/css") return `<link rel="stylesheet" href="${path}">`;
  if (type.includes("javascript")) return `<script src="${path}"></script>`;
  return null;
}
