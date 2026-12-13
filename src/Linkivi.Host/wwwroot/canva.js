// Canva in the playlists (applications.md, rules 88 to 93).
{
  // Add window: the foot repeats what the design chosen becomes and, for another shape than the screens, the warning.
  const picker = document.querySelector("[data-canva-picker]");
  if (picker) {
    const note = document.querySelector("[data-canva-note]");
    const warn = document.querySelector("[data-canva-warn]");
    picker.querySelectorAll("input[name=DesignId]").forEach((radio) => {
      radio.addEventListener("change", () => {
        const tile = radio.closest(".tile");
        note.textContent = tile.dataset.note ?? "";
        warn.textContent = tile.dataset.warn ?? "";
        warn.hidden = !tile.dataset.warn;
      });
    });
  }

  // Rows whose pages are being prepared: « Préparation · page 2 sur 6 » follows the export, and the page is shown again once it is done,
  // unless a window is open.
  const rows = Array.from(document.querySelectorAll("[data-canva-export]"));
  window.clearInterval(window.linkiviCanvaExports);
  if (rows.length) {
    window.linkiviCanvaExports = window.setInterval(async () => {
      for (const row of rows) {
        try {
          const response = await fetch(`/canva/exports/${row.dataset.canvaExport}`, { cache: "no-store" });
          if (!response.ok) continue;
          const { state, done, total } = await response.json();
          if (state === "done" || state === "failed") {
            if (!document.querySelector(".overlay")) {
              window.clearInterval(window.linkiviCanvaExports);
              window.location.reload();
              return;
            }
            continue;
          }
          const badge = row.querySelector("[data-canva-progress]");
          if (badge) badge.textContent = badge.dataset.template.replace("{0}", String(Math.min(done + 1, total))).replace("{1}", String(total));
        } catch {
          window.linkiviDown?.();
        }
      }
    }, 3000);
  }
}
