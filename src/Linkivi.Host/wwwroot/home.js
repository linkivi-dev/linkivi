// Accueil : chiffres, à faire, écrans et activité relus toutes les 10 secondes ; « mis à jour il y a … » compte depuis la dernière lecture (accueil.md, règle 3).
{
  const home = document.querySelector("[data-home]");
  let readAt = Date.now();
  function tell() {
    const updated = home.querySelector("[data-updated]");
    if (!updated) return;
    const seconds = Math.floor((Date.now() - readAt) / 1000);
    const text = seconds < 60 ? updated.dataset.seconds.replace("{0}", seconds) : updated.dataset.minutes.replace("{0}", Math.floor(seconds / 60));
    updated.textContent = " · " + text;
  }
  async function refresh() {
    if (document.hidden) return;
    try {
      const response = await fetch(window.location.pathname, { cache: "no-store", headers: { Accept: "text/html" } });
      if (response.status >= 502 && response.status <= 504) window.linkiviDown?.();
      if (!response.ok || response.redirected) return;
      const fresh = new DOMParser().parseFromString(await response.text(), "text/html").querySelector("[data-home]");
      if (!fresh) return;
      home.replaceChildren(...fresh.childNodes);
      readAt = Date.now();
      tell();
    } catch {
      window.linkiviDown?.();
    }
  }
  // « Copier » (adresse du player sur l'accueil, accueil.md, règle 14 ; commande du Raspberry Pi, players.md, règle 40) :
  // le bouton dit « copiée » deux secondes.
  async function copy(event) {
    const button = event.target.closest("[data-copy]");
    if (!button) return;
    try {
      await navigator.clipboard.writeText(button.dataset.copy);
    } catch {
      return;
    }
    const label = button.getAttribute("aria-label");
    const text = button.textContent;
    button.setAttribute("aria-label", button.dataset.copied);
    button.title = button.dataset.copied;
    if (button.dataset.copiedText) button.textContent = button.dataset.copiedText;
    button.classList.add("is-copied");
    window.setTimeout(() => {
      button.setAttribute("aria-label", label);
      button.title = label;
      if (button.dataset.copiedText) button.textContent = text;
      button.classList.remove("is-copied");
    }, 2000);
  }
  document.addEventListener("click", copy);
  if (home) {
    window.setInterval(refresh, 10000);
    window.setInterval(tell, 1000);
    document.addEventListener("visibilitychange", refresh);
  }
}
