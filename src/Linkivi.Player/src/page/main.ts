// The pages of the customer in the back-office (wwwroot/pages/pages.js): thumbnails, previews, the window that starts one and the editor.
import { setup, type Texts } from "../composer/dom.ts";
import type { PagePackage } from "./document.ts";
import { PageEditor } from "./editor.ts";
import { modelOf } from "./models.ts";
import { Preview } from "./preview.ts";
import { startWindow } from "./start.ts";
import { followThumbs } from "./thumbs.ts";

const all = (selector: string) => Array.from(document.querySelectorAll<HTMLElement>(selector));

const texts = document.querySelector<HTMLElement>("[data-html-texts]");
if (texts) setup(JSON.parse(texts.textContent ?? "{}") as Texts, texts.dataset.sprite!);

followThumbs(all("[data-page-thumb]"));

// The models are written by Linkivi: they run as they will on the screen.
all("[data-model-thumb]").forEach((thumb) => void new Preview(thumb, () => undefined).show(modelOf(thumb.dataset.modelThumb!).page));

for (const host of all("[data-page-preview]")) {
  const preview = new Preview(host, (error) => {
    if (error !== "silent") return;
    const said = document.createElement("p");
    said.className = "page-silent";
    said.textContent = host.dataset.silent!;
    host.replaceChildren(said);
  });
  void fetch(host.dataset.pagePreview!, { credentials: "same-origin" })
    .then(async (answer) => (answer.ok ? preview.show((await answer.json()) as PagePackage) : undefined))
    .catch(() => undefined);
  follow(host);
}

all("[data-html-start]").forEach(startWindow);
all("[data-html-editor]").forEach((root) => new PageEditor(root));

const search = document.querySelector<HTMLInputElement>("[data-page-search]");
search?.addEventListener("input", () => {
  const text = search.value.trim().toLocaleLowerCase();
  const items = all(".pages-picker .picker-grid > li");
  items.forEach((item) => (item.hidden = !item.querySelector<HTMLElement>(".tile")!.dataset.name!.toLocaleLowerCase().includes(text)));
  document.querySelector<HTMLElement>("[data-page-none]")!.hidden = items.some((item) => !item.hidden);
});

/** The transition of the content, played on the preview when it is changed. */
function follow(host: HTMLElement): void {
  const form = host.closest("form");
  const chosen = (name: string) => form?.querySelector<HTMLInputElement>(`[name="${name}"]:checked`)?.value;
  form?.addEventListener("change", (event) => {
    const name = (event.target as HTMLInputElement).name;
    if (name === "preview-format") host.classList.toggle("is-portrait", chosen(name) === "portrait");
    if ((name !== "Transition" && name !== "TransitionSpeed") || window.matchMedia("(prefers-reduced-motion: reduce)").matches) return;
    const mode = chosen("Transition");
    const frame = host.querySelector("iframe");
    if (!frame || mode === "none") return;
    const time = (mode === "slide" ? 600 : 800) * ({ slow: 2, fast: 0.5 }[chosen("TransitionSpeed") ?? ""] ?? 1);
    frame.animate(mode === "slide" ? [{ translate: "100% 0" }, { translate: "0 0" }] : [{ opacity: 0 }, { opacity: 1 }], { duration: time, easing: "ease" });
  });
}

