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
  if (home) {
    window.setInterval(refresh, 10000);
    window.setInterval(tell, 1000);
    document.addEventListener("visibilitychange", refresh);
  }
}
