// Page Écrans : l'état et le dernier contact des cartes se mettent à jour pendant que la page est ouverte (ecrans.md, règle 8).
{
  const grid = document.querySelector(".screen-grid");
  const summary = document.querySelector("[data-live-summary]");
  const searching = new URLSearchParams(window.location.search).get("q");
  async function refresh() {
    if (document.hidden) return;
    try {
      const response = await fetch("/screens/live", { cache: "no-store", headers: { Accept: "application/json" } });
      if (response.status >= 502 && response.status <= 504) window.linkiviDown?.();
      if (!response.ok) return;
      const live = await response.json();
      live.screens.forEach((screen) => {
        const card = document.querySelector(`[data-screen="${screen.id}"]`);
        if (!card) return;
        const state = card.querySelector("[data-live-state]");
        state.className = screen.class;
        state.textContent = screen.state;
        card.querySelector("[data-live-contact]").textContent = screen.contact;
        card.querySelector(".screen-card").classList.toggle("is-off", screen.offline);
      });
      if (summary && !searching) summary.textContent = live.summary;
    } catch {
      window.linkiviDown?.();
    }
  }
  if (grid && !document.querySelector("[data-home]")) {
    window.setInterval(refresh, 10000);
    document.addEventListener("visibilitychange", refresh);
  }
}

document.querySelectorAll("select[data-submit-on-change]").forEach((select) => {
  select.addEventListener("change", () => select.form?.requestSubmit());
});
