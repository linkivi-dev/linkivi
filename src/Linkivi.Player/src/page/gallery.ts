// The models by group (applications.md, rule 141): one group at a time, and the model pointed at moves as it will on the screen.
import { blank, modelOf } from "./models.ts";
import { Preview } from "./preview.ts";

/** Passing over a tile does not start its page. */
const restMs = 150;

export function followGallery(root: HTMLElement): void {
  const chips = Array.from(root.querySelectorAll<HTMLElement>("[data-model-group]"));
  chips.forEach((chip) =>
    chip.addEventListener("click", () => {
      const group = chip.dataset.modelGroup;
      chips.forEach((other) => other.setAttribute("aria-pressed", String(other === chip)));
      root.querySelectorAll<HTMLElement>("[data-models-of]").forEach((section) => (section.hidden = !!group && section.dataset.modelsOf !== group));
      root.querySelector(".picker-body")!.scrollTop = 0;
    }),
  );
  if (!window.matchMedia("(hover: hover) and (prefers-reduced-motion: no-preference)").matches) return;
  root.querySelectorAll<HTMLElement>("[data-model]").forEach((tile) => {
    if (tile.dataset.model !== blank) play(tile);
  });
}

function play(tile: HTMLElement): void {
  const preview = new Preview(tile.querySelector<HTMLElement>(".html-thumb")!, () => undefined);
  let timer = 0;
  let here = false;
  tile.addEventListener("mouseenter", () => {
    here = true;
    timer = window.setTimeout(() => {
      // Without network, the picture stays.
      void modelOf(tile.dataset.model!)
        .then((page) => (here ? preview.show(page) : undefined))
        .catch(() => undefined);
    }, restMs);
  });
  tile.addEventListener("mouseleave", () => {
    here = false;
    window.clearTimeout(timer);
    preview.clear();
  });
}
