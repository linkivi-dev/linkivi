// Centred windows of the composer: a name to give, a choice to confirm, the preview on black (compositions.md, rules 21 and 22).
import { drawPage, fitInto } from "../composition/render.ts";
import type { Page } from "../composition/page.ts";
import { h, icon, t } from "./dom.ts";

/** A window over the composer; Échap or the cross closes it. */
export function windowOf(title: string, body: Node[], foot: Node[], close: () => void, wide = false): HTMLElement {
  const veil = h("div", { class: "ce-veil" },
    h("div", { class: `modal ce-modal${wide ? " wide" : ""}`, role: "dialog", "aria-modal": "true", "aria-label": title },
      h("div", { class: "modal-head" }, h("h2", {}, title), h("button", { type: "button", class: "modal-close", "aria-label": t("Close"), onclick: close }, icon("x"))),
      ...body,
      foot.length > 0 ? h("div", { class: "modal-foot" }, ...foot) : null));
  veil.addEventListener("keydown", (event) => {
    event.stopPropagation();
    if (event.key === "Escape") close();
  });
  veil.addEventListener("pointerdown", (event) => {
    if (event.target === veil) close();
  });
  return veil;
}

/** Asks a name, from 1 to `max` characters; null when the window is closed. */
export function askName(title: string, label: string, value: string, submit: string, max: number): Promise<string | null> {
  return new Promise((resolve) => {
    const input = h("input", { type: "text", value, maxlength: max, required: true, id: "ce-ask" });
    const error = h("p", { class: "field-error", hidden: true }, t("NameMissing"));
    const done = (answer: string | null) => {
      veil.remove();
      resolve(answer);
    };
    const ok = () => {
      const name = input.value.trim();
      if (name.length === 0) {
        error.hidden = false;
        input.focus();
        return;
      }
      done(name.slice(0, max));
    };
    input.addEventListener("keydown", (event) => {
      if (event.key === "Enter") ok();
    });
    const veil = windowOf(title, [h("div", { class: "modal-body" }, h("div", { class: "field" }, h("label", { for: "ce-ask" }, label), input, error))],
      [h("button", { type: "button", class: "btn btn-secondary", onclick: () => done(null) }, t("Cancel")), h("button", { type: "button", class: "btn btn-primary", onclick: ok }, submit)],
      () => done(null));
    document.querySelector(".ce")?.append(veil);
    input.focus();
    input.select();
  });
}

/** Asks to confirm; the button is red. */
export function confirmDanger(title: string, text: string, submit: string): Promise<boolean> {
  return new Promise((resolve) => {
    const done = (answer: boolean) => {
      veil.remove();
      resolve(answer);
    };
    const yes = h("button", { type: "button", class: "btn btn-danger", onclick: () => done(true) }, submit);
    const veil = windowOf(title, [h("div", { class: "modal-body" }, h("p", {}, text))],
      [h("button", { type: "button", class: "btn btn-secondary", onclick: () => done(false) }, t("Cancel")), yes], () => done(false));
    document.querySelector(".ce")?.append(veil);
    yes.focus();
  });
}

/** The page full screen on black, as the screen will show it, videos playing; Échap closes. */
export function preview(page: Page, source: (media: string | null | undefined, src: string | undefined) => string | null): void {
  const stage = h("div", { class: "ce-pv-stage" });
  const close = () => {
    veil.remove();
    window.removeEventListener("resize", fit);
    document.removeEventListener("keydown", keys, true);
  };
  const keys = (event: KeyboardEvent) => {
    if (event.key !== "Escape") return;
    event.stopPropagation();
    close();
  };
  const veil = h("div", { class: "ce-pv", role: "dialog", "aria-modal": "true", "aria-label": t("Preview") },
    h("button", { type: "button", class: "close-pv", onclick: close }, icon("x", true), t("ClosePreview")), stage);
  const drawn = drawPage(page, { source });
  stage.append(drawn);
  const fit = () => fitInto(drawn, page, stage.clientWidth, stage.clientHeight);
  document.body.append(veil);
  fit();
  window.addEventListener("resize", fit);
  document.addEventListener("keydown", keys, true);
}
