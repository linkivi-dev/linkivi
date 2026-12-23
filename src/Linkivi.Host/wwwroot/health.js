// Console › Accueil et État du serveur : la page se relit toutes les 30 secondes, sauf quand une fenêtre ou une liste est ouverte (administration.md, règles 28 et 39).
{
  const health = document.querySelector("[data-health]");
  const page = health ?? document.querySelector("[data-console-home]");
  // La page est écrite par le serveur, à l'heure de ce navigateur : il lui donne son fuseau sur toutes les pages de la console.
  if (document.querySelector('.nav-item[href="/console/health"]')) {
    const zone = `linkivi-zone=${encodeURIComponent(Intl.DateTimeFormat().resolvedOptions().timeZone)}`;
    if (!document.cookie.split("; ").includes(zone)) {
      document.cookie = `${zone}; path=/console; max-age=31536000; samesite=lax`;
      if (health && document.cookie.split("; ").includes(zone)) location.reload();
    }
  }
  async function refresh() {
    if (document.hidden || document.querySelector(".overlay, .action-show, [data-console-home] details[open]") || page.contains(document.activeElement)) return;
    try {
      const response = await fetch(location.pathname, { cache: "no-store" });
      if (!response.ok || response.redirected) return;
      const read = new DOMParser().parseFromString(await response.text(), "text/html");
      const fresh = read.querySelector(health ? "[data-health]" : "[data-console-home]");
      const [menu, now] = [document, read].map((d) => d.querySelector('.nav-item[href="/console/health"]'));
      if (!fresh || !menu || !now) return;
      page.innerHTML = fresh.innerHTML;
      menu.innerHTML = now.innerHTML;
    } catch {
      window.linkiviDown?.();
    }
  }
  if (page) window.setInterval(refresh, 30000);

  // L'avancement d'un déploiement (règle 38) : Linkivi s'arrête un instant au milieu, on redemande jusqu'à ce qu'il réponde.
  async function follow() {
    const shown = document.querySelector('[data-progress="Running"]');
    if (!shown) return;
    try {
      const response = await fetch(location.href, { cache: "no-store" });
      const read = response.ok && !response.redirected && new DOMParser().parseFromString(await response.text(), "text/html").querySelector("[data-progress]");
      if (read) shown.replaceWith(read);
    } catch {
      // Linkivi redémarre.
    }
    window.setTimeout(follow, 3000);
  }
  window.setTimeout(follow, 3000);
}
