"use strict";
// « Copier dans la médiathèque » (spec medias.md, rule 26): while a copy shown on the page is under way, how far it is is read every 2 seconds.
// Once it goes to another step, the places that show it are taken from the page read again, so nothing typed or playing is lost. Without
// script, the page shows it when reloaded.
{
  const STEPS = ["Preparing", "Copying", "Converting"];
  const FOLDED = "linkivi.copies.folded";
  let reading = false;

  const under = () => Array.from(document.querySelectorAll("[data-copy-step]")).filter((mark) => STEPS.includes(mark.dataset.copyStep));

  const show = (mark, copy) => {
    const set = (name, value) => {
      const place = mark.querySelector(`[${name}]`);
      if (place && place.textContent !== value) place.textContent = value;
    };
    set("data-copy-label", copy.label);
    set("data-copy-percent", copy.percent === null ? "" : `${copy.percent} %`);
    const bar = mark.querySelector("[data-copy-bar]");
    if (!bar) return;
    bar.style.width = `${copy.percent ?? 0}%`;
    if (copy.percent === null) bar.parentElement.removeAttribute("aria-valuenow");
    else bar.parentElement.setAttribute("aria-valuenow", String(copy.percent));
  };

  const fold = () => {
    const tray = document.querySelector("[data-copy-fold]");
    if (!tray) return;
    tray.open = sessionStorage.getItem(FOLDED) !== "1";
    tray.addEventListener("toggle", () => sessionStorage.setItem(FOLDED, tray.open ? "0" : "1"));
  };

  // The places of the page read again replace those shown; the keyboard stays where it was.
  const refresh = async (moved) => {
    const response = await fetch(window.location.href, { headers: { Accept: "text/html" }, credentials: "same-origin", cache: "no-store" });
    if (!response.ok || new URL(response.url).pathname !== window.location.pathname) return;
    const next = new DOMParser().parseFromString(await response.text(), "text/html");
    document.querySelectorAll("[data-copy-spot]").forEach((spot) => {
      const fresh = next.querySelector(`[data-copy-spot="${CSS.escape(spot.dataset.copySpot)}"]`);
      if (!fresh) {
        spot.remove();
        return;
      }
      const held = spot.contains(document.activeElement);
      const place = document.importNode(fresh, true);
      spot.replaceWith(place);
      if (held) (place.querySelector("a, button, summary") || document.querySelector(".overlay .modal-close"))?.focus({ preventScroll: true });
    });
    fold();
    const said = moved.map((id) => document.querySelector(`[data-copy-said][data-copy="${CSS.escape(id)}"]`)?.dataset.copySaid).filter(Boolean);
    const live = document.querySelector("[data-copy-live]");
    if (live && said.length) live.textContent = said.join(". ");
  };

  const follow = async () => {
    const marks = under();
    if (!marks.length || reading) return;
    reading = true;
    try {
      const response = await fetch("/media/copies", { cache: "no-store" });
      if (!response.ok || response.redirected) return;
      const now = new Map((await response.json()).map((copy) => [copy.id, copy]));
      const moved = marks.filter((mark) => now.get(mark.dataset.copy)?.step !== mark.dataset.copyStep);
      marks.filter((mark) => !moved.includes(mark)).forEach((mark) => show(mark, now.get(mark.dataset.copy)));
      if (!moved.length) return;
      // In the library, the media that arrived takes its place among the others.
      if (moved.some((mark) => mark.closest("[data-copy-card]")) && !document.querySelector(".overlay")) {
        window.location.reload();
        return;
      }
      await refresh(Array.from(new Set(moved.map((mark) => mark.dataset.copy))));
    } catch {
      window.linkiviDown?.();
    } finally {
      reading = false;
    }
  };

  if (!window.linkiviCopies) {
    document.addEventListener("submit", (event) => {
      const form = event.target;
      // The address may have changed without the page being read again (viewer-nav.js).
      if (form.matches("[data-copy-act]")) form.elements.returnUrl.value = window.location.pathname + window.location.search;
      if (!form.matches("[data-copy-start]")) return;
      // « Copie… » at once: the other side may take a few seconds to answer.
      const button = form.querySelector("[data-copy-wait]");
      if (!button) return;
      const spinner = document.createElement("span");
      spinner.className = "spinner";
      button.replaceChildren(spinner, button.dataset.copyWait);
      window.setTimeout(() => { button.disabled = true; }, 0);
    });
    window.addEventListener("pageshow", (event) => { if (event.persisted) refresh([]).catch(() => {}); });
  }
  window.clearInterval(window.linkiviCopies);
  window.linkiviCopies = window.setInterval(follow, 2000);
  fold();
}
