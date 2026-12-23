// Console › État du serveur : la page se relit toutes les 30 secondes, sauf quand une fenêtre est ouverte (administration.md, règle 28).
{
  const page = document.querySelector("[data-health]");
  async function refresh() {
    if (document.hidden || document.querySelector(".overlay") || page.contains(document.activeElement)) return;
    try {
      const response = await fetch("/console/health", { cache: "no-store" });
      if (!response.ok || response.redirected) return;
      const read = new DOMParser().parseFromString(await response.text(), "text/html");
      const fresh = read.querySelector("[data-health]");
      const [menu, now] = [document, read].map((d) => d.querySelector('.nav-item[href="/console/health"]'));
      if (!fresh || !menu || !now) return;
      page.innerHTML = fresh.innerHTML;
      menu.innerHTML = now.innerHTML;
    } catch {
      window.linkiviDown?.();
    }
  }
  if (page) window.setInterval(refresh, 30000);
}
