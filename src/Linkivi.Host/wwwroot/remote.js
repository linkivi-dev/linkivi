// The « À distance » tab of a screen (ecrans.md, rules 52 to 61): one image per click. While an action or the update of a player (rules 62 to 68)
// is on its way, the parts that show it are read again.
{
  const shot = document.querySelector("[data-shot]");
  if (shot) {
    const part = (name) => shot.querySelector(`[data-shot-${name}]`);
    const image = part("image");
    const buttons = shot.querySelectorAll("[data-shot-ask]");
    const again = shot.querySelector(".preview-head [data-shot-ask]");
    let busy = false;

    const ask = async () => {
      if (busy) return;
      busy = true;
      buttons.forEach((button) => { button.disabled = true; });
      part("start").hidden = true;
      image.hidden = true;
      part("wait").hidden = false;
      let refusal = null;
      try {
        const token = document.querySelector("input[name='__RequestVerificationToken']")?.value ?? "";
        const response = await fetch(shot.dataset.shot, { method: "POST", cache: "no-store", headers: { RequestVerificationToken: token } });
        if (response.ok) {
          const old = image.src;
          image.src = URL.createObjectURL(await response.blob());
          if (old) URL.revokeObjectURL(old);
          part("time").textContent = shot.dataset.taken.replace("{0}", response.headers.get("X-Taken-At") ?? "");
          image.hidden = false;
          again.hidden = false;
        } else {
          refusal = (await response.json().catch(() => null))?.message ?? shot.dataset.error;
        }
      } catch {
        refusal = shot.dataset.error;
      }
      part("wait").hidden = true;
      if (refusal) {
        part("text").textContent = refusal;
        part("start").hidden = false;
        again.hidden = true;
      }
      buttons.forEach((button) => { button.disabled = false; });
      busy = false;
    };
    buttons.forEach((button) => button.addEventListener("click", ask));

    // « Voir l'aperçu » of a card is the click: the address loses it, so that reloading the page asks for nothing.
    if (shot.dataset.see) {
      const url = new URL(window.location.href);
      url.searchParams.delete("see");
      window.history.replaceState(window.history.state, "", url);
      ask();
    }
  }

  const PARTS = "[data-remote-live], .screen-modal .screen-status";
  const FOCUS = "a, button, input, summary";
  // What changed only; a folded part stays folded, and the keyboard stays where it is.
  const swap = (old, fresh) => {
    if (old.outerHTML === fresh.outerHTML) return;
    const folds = old.querySelectorAll("details");
    fresh.querySelectorAll("details").forEach((part, i) => { if (folds[i]) part.open = folds[i].open; });
    const focused = Array.from(old.querySelectorAll(FOCUS)).indexOf(document.activeElement);
    old.replaceWith(fresh);
    if (focused >= 0) fresh.querySelectorAll(FOCUS)[focused]?.focus({ preventScroll: true });
  };
  const moving = () => document.querySelector("[data-remote-live][data-moving]");
  const look = async () => {
    if (!moving()) return;
    if (!document.hidden) {
      try {
        const response = await fetch(window.location.href, { cache: "no-store" });
        const page = response.ok ? new DOMParser().parseFromString(await response.text(), "text/html") : null;
        const fresh = page ? Array.from(page.querySelectorAll(PARTS)) : [];
        const shown = Array.from(document.querySelectorAll(PARTS));
        if (fresh.length === shown.length) shown.forEach((element, i) => swap(element, fresh[i]));
      } catch {
        window.linkiviDown?.();
      }
    }
    window.setTimeout(look, 2000);
  };
  if (moving()) window.setTimeout(look, 2000);
}
