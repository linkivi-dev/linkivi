"use strict";
// Médiathèque (spec medias.md, rule 13 bis): the viewer opens, closes and goes to the media before or after without
// reloading the page, so the cards behind keep their pictures. The page answered by the server gives the new viewer,
// shown once its picture is ready; the address follows, and Back in the browser comes back. Without script, links reload.
{
  if (window.location.pathname === "/media" && window.linkiviSetUpViewer) {
    let ticket = null;
    let opener = null;

    const wait = (ms) => new Promise((resolve) => { window.setTimeout(resolve, ms); });
    const ready = (source) => {
      const image = new Image();
      image.src = source;
      return Promise.race([image.decode().catch(() => {}), wait(800)]);
    };
    const reload = (address) => { window.location.href = address; };

    const open = async (address, push = true) => {
      const target = new URL(address, window.location.href);
      if (target.origin !== window.location.origin || target.pathname !== window.location.pathname) return reload(address);
      const mine = {};
      ticket = mine;
      let next;
      try {
        const response = await fetch(target, { headers: { Accept: "text/html" }, credentials: "same-origin" });
        if (!response.ok || new URL(response.url).pathname !== target.pathname) return reload(address);
        next = new DOMParser().parseFromString(await response.text(), "text/html");
      } catch {
        return reload(address);
      }
      if (ticket !== mine) return undefined;

      const incoming = next.querySelector("[data-viewer-overlay]");
      const current = document.querySelector("[data-viewer-overlay]");
      if (!incoming && (target.searchParams.has("open") || next.querySelector(".overlay"))) return reload(address);
      if (incoming) {
        const picture = incoming.querySelector("[data-viewer-stage] img");
        if (picture) await ready(picture.getAttribute("src"));
        if (ticket !== mine) return undefined;
        const fresh = document.importNode(incoming, true);
        if (current) current.replaceWith(fresh);
        else (document.querySelector("main") || document.body).append(fresh);
        window.linkiviVideoControls?.(fresh);
        window.linkiviSetUpViewer(fresh, open);
        if (!current) fresh.querySelector(".modal-close")?.focus({ preventScroll: true });
      } else {
        current?.remove();
        window.linkiviSetUpViewer(null, open);
        opener?.focus({ preventScroll: true });
        opener = null;
      }
      if (next.title) document.title = next.title;
      if (push) window.history.pushState(null, "", target);
      return undefined;
    };
    window.linkiviOpenViewer = open;

    // A card of the library opens the viewer in place.
    document.addEventListener("click", (event) => {
      if (event.defaultPrevented || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
      const link = event.target.closest("a[href]");
      if (!link || link.closest(".overlay") || link.hasAttribute("download")) return;
      const target = new URL(link.href, window.location.href);
      if (target.pathname !== "/media" || !target.searchParams.has("open")) return;
      event.preventDefault();
      opener = link;
      open(link.href);
    });
    window.addEventListener("popstate", () => open(window.location.href, false));
  }
}
