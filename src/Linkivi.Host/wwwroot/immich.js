// « Album Immich » contents in a list (applications.md, rules 109 to 112).
{
  // A copy waiting or running: its bar and « Copie · 3 sur 25 » follow it. Once it ends, the page is shown again, unless a window is open
  // whose settings were changed: it then says to close it, so that nothing typed is lost.
  const bars = Array.from(document.querySelectorAll("[data-immich-progress]"));
  const form = document.querySelector("[data-immich-window]");
  let changed = false;
  form?.addEventListener("input", () => { changed = true; });
  form?.addEventListener("change", () => { changed = true; });
  window.clearInterval(window.linkiviImmichCopies);
  if (bars.length) {
    window.linkiviImmichCopies = window.setInterval(async () => {
      for (const bar of bars) {
        try {
          const response = await fetch(`/immich/copies/${bar.dataset.immichProgress}`, { cache: "no-store" });
          if (!response.ok) continue;
          const { state, done, total } = await response.json();
          const status = bar.parentElement.querySelector("[data-immich-status]");
          if (state === "done" || state === "failed") {
            if (!changed) {
              window.clearInterval(window.linkiviImmichCopies);
              window.location.reload();
              return;
            }
            if (status && bar.dataset.ended) status.textContent = bar.dataset.ended;
            bar.hidden = true;
            continue;
          }
          bar.max = Math.max(1, total);
          bar.value = done;
          if (status && state === "running") status.textContent = bar.dataset.template.replace("{0}", String(done)).replace("{1}", String(total));
        } catch {
          window.linkiviDown?.();
        }
      }
    }, 2000);
  }

  // « Tout sélectionner » and « Tout désélectionner » above the strip; without script, each tick is changed by hand.
  const ticks = document.querySelector("[data-immich-ticks]");
  if (ticks && form) {
    ticks.hidden = false;
    ticks.addEventListener("click", (event) => {
      const button = event.target.closest("[data-immich-tick]");
      if (!button) return;
      form.querySelectorAll(".immich-strip input[name=Checked]").forEach((box) => { box.checked = button.dataset.immichTick === "on"; });
      changed = true;
    });
  }
}
