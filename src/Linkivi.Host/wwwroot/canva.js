// Canva and Google Slides in the playlists (applications.md, rules 88 to 93, 99 and 123 to 126): the same rows and the same window of pages.
{
  // Add window: the foot repeats what the design chosen becomes, a video when « Animé » is picked, and, for another shape than the
  // screens, the warning. « Type de contenu » waits for a design; a design Canva gives as a video can only be « Animé » (rule 99).
  const picker = document.querySelector("[data-canva-picker]");
  if (picker) {
    const note = document.querySelector("[data-canva-note]");
    const warn = document.querySelector("[data-canva-warn]");
    const modes = document.querySelector("[data-canva-choice] [data-canva-modes]");
    const wait = document.querySelector("[data-mode-wait]");
    const stillNote = document.querySelector("[data-still-note]");
    const stillHint = stillNote?.textContent ?? "";
    const add = document.querySelector("button[type=submit][form=add-canva]");
    const radio = (value) => document.querySelector(`input[name=Mode][value=${value}]`);
    const show = () => {
      const tile = picker.querySelector("input[name=DesignId]:checked")?.closest(".tile");
      if (modes) modes.disabled = !tile;
      if (wait) wait.hidden = !!tile;
      if (!tile) {
        if (add) add.disabled = true;
        return;
      }
      const video = tile.dataset.video === "true";
      const still = radio("still");
      if (still) {
        still.disabled = video;
        if (video && still.checked) still.checked = false;
      }
      if (video && radio("animated")) radio("animated").checked = true;
      if (stillNote) stillNote.textContent = video ? stillHint : `${stillHint} · ${tile.dataset.note ?? ""}`;
      const animated = radio("animated")?.checked;
      note.textContent = (animated ? picker.dataset.animatedNote : tile.dataset.note) ?? "";
      warn.textContent = tile.dataset.warn ?? "";
      warn.hidden = !tile.dataset.warn;
      if (add) add.disabled = !document.querySelector("input[name=Mode]:checked");
    };
    document.querySelectorAll("input[name=DesignId], input[name=Mode]").forEach((input) => input.addEventListener("change", show));
    show();
  }

  // Window of a content: changing « Type de contenu » says that « Enregistrer » exports the design again.
  const mode = document.querySelector("[data-canva-mode]");
  if (mode) {
    const saved = mode.querySelector("[data-canva-modes]").dataset.saved;
    mode.querySelectorAll("input[name=Mode]").forEach((input) => input.addEventListener("change", () => {
      mode.querySelectorAll("[data-mode-change]").forEach((alert) => { alert.hidden = alert.dataset.modeChange !== input.value || input.value === saved; });
    }));
  }

  // Rows whose pages are being prepared: « Préparation · page 2 sur 6 » follows the export, and the page is shown again once it is done,
  // unless a window is open or a message is still being read.
  const rows = Array.from(document.querySelectorAll("[data-canva-export]"));
  window.clearInterval(window.linkiviCanvaExports);
  if (rows.length) {
    window.linkiviCanvaExports = window.setInterval(async () => {
      for (const row of rows) {
        try {
          const response = await fetch(`${row.dataset.canvaFrom ?? "/canva/exports"}/${row.dataset.canvaExport}`, { cache: "no-store" });
          if (!response.ok) continue;
          const { state, done, total } = await response.json();
          if (state === "done" || state === "failed") {
            if (!document.querySelector(".overlay, .toasts [data-passing]")) {
              window.clearInterval(window.linkiviCanvaExports);
              window.location.reload();
              return;
            }
            const ended = row.querySelector("[data-canva-progress]");
            if (ended && row.dataset.ended) ended.textContent = row.dataset.ended;
            continue;
          }
          const badge = row.querySelector("[data-canva-progress]");
          // Google does not say how many pages a document has before giving them: the row keeps « Préparation ».
          if (badge && total > 0) badge.textContent = badge.dataset.template.replace("{0}", String(Math.min(done + 1, total))).replace("{1}", String(total));
        } catch {
          window.linkiviDown?.();
        }
      }
    }, 3000);
  }
}

// Window of a Canva or Google Slides content (rules 90, 91 and 126): a click on a page shows it; its tick says whether it passes, and the count, the total and
// « Toutes les pages » / « Pages choisies » follow. Without script, the form posts the choice and the ticks as they are.
{
  const form = document.querySelector("[data-canva-window]");
  const strip = form?.querySelector("[data-canva-pages]");
  if (form && strip) {
    const chips = Array.from(strip.querySelectorAll(".slide-chip"));
    const ticks = chips.map((chip) => chip.querySelector("input[name=Page]"));
    const stage = form.querySelector("[data-canva-stage]");
    const clock = (seconds) => `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, "0")}`;
    const fill = (template, ...values) => values.reduce((text, value, i) => text.replace(`{${i}}`, String(value)), template);
    const secondsOf = () => {
      const [minutes, seconds] = (form.querySelector("[name=Seconds]")?.value ?? "0:10").split(":").map(Number);
      return seconds === undefined ? minutes : minutes * 60 + seconds;
    };

    // A slide Google Slides skips: « Toutes » leaves it out, a tick puts it back.
    const skipped = (chip) => chip.dataset.skipped === "true";

    const update = () => {
      const kept = ticks.filter((tick) => tick.checked).length;
      chips.forEach((chip, i) => chip.classList.toggle("is-out", !ticks[i].checked));
      form.querySelector("[data-pages-count]").textContent = fill(form.dataset.pagesTemplate, kept, chips.length);
      const everything = ticks.every((tick, i) => tick.checked !== skipped(chips[i]));
      const all = form.querySelector(`[name=Pages][value="${everything ? "all" : "some"}"]`);
      if (all) all.checked = true;
      const seconds = secondsOf();
      form.querySelector("[data-total-label]").textContent = fill(form.dataset.totalTemplate, kept, form.querySelector("[name=Seconds]")?.value ?? "");
      form.querySelector("[data-total]").textContent = clock(kept * seconds);
    };

    const show = (chip) => {
      stage.querySelectorAll(":scope > img").forEach((img) => { img.src = chip.querySelector("[data-go]").dataset.go; });
      chips.forEach((other) => other.classList.toggle("on", other === chip));
      const label = form.querySelector("[data-stage-label]");
      if (label) label.textContent = fill(form.dataset.stageTemplate, chip.dataset.n, chips.length);
    };

    strip.addEventListener("click", (event) => {
      const chip = event.target.closest("[data-go]")?.closest(".slide-chip");
      if (chip) show(chip);
    });
    // « Revoir la transition »: the next one that passes comes in (transitions.js).
    form.addEventListener("linkivi:next", (event) => {
      const on = chips.findIndex((chip) => chip.classList.contains("on"));
      const next = [...chips.slice(on + 1), ...chips.slice(0, on + 1)].find((chip) => !chip.classList.contains("is-out"));
      if (next) show(next);
      event.detail.seconds = secondsOf();
    });
    form.addEventListener("change", (event) => {
      if (event.target.name === "Pages" && event.target.value === "all") ticks.forEach((tick, i) => { tick.checked = !skipped(chips[i]); });
      if (["Page", "Pages", "Seconds"].includes(event.target.name)) update();
    });
    form.addEventListener("input", (event) => { if (event.target.name === "Seconds") update(); });
  }
  // Window « Préparation » (rule 102): the steps and the bar follow the export; the page is shown again once it is done, with the preview.
  const prepare = document.querySelector("[data-canva-prepare]");
  window.clearInterval(window.linkiviCanvaPrepare);
  if (prepare?.dataset.canvaPrepare) {
    const video = prepare.dataset.video === "true";
    const steps = [...prepare.querySelectorAll("[data-step]")];
    const bar = prepare.querySelector(".canva-prep-bar i");
    const text = prepare.querySelector("[data-step-text]");
    const follow = async () => {
      try {
        const response = await fetch(`/canva/exports/${prepare.dataset.canvaPrepare}`, { cache: "no-store" });
        if (!response.ok) return;
        const { state, done, total, downloaded, converted } = await response.json();
        if (state === "done" || state === "failed") {
          window.clearInterval(window.linkiviCanvaPrepare);
          window.location.reload();
          return;
        }
        const step = total === 0 ? 1 : 2;
        steps.forEach((li) => {
          const n = Number(li.dataset.step);
          li.className = n < step ? "done" : n === step ? "now" : "";
        });
        if (step === 2 && text) {
          if (!video) {
            text.textContent = prepare.dataset.pageTemplate.replace("{0}", String(Math.min(done + 1, total))).replace("{1}", String(total));
          } else if (typeof converted === "number") {
            text.textContent = prepare.dataset.convertTemplate.replace("{0}", String(converted));
          } else if (typeof downloaded === "number") {
            text.textContent = prepare.dataset.downloadTemplate.replace("{0}", String(downloaded));
          } else {
            text.textContent = prepare.dataset.downloadText;
          }
        }
        // A video: downloaded from Canva up to 55 %, then converted for the screens up to 95 %.
        const videoShare = typeof converted === "number" ? 55 + Math.floor((40 * converted) / 100) : 15 + Math.floor((40 * (downloaded ?? 0)) / 100);
        const share = step === 1 ? 15 : video ? videoShare : 15 + Math.floor((80 * done) / Math.max(1, total));
        if (bar) bar.style.width = `${share}%`;
      } catch {
        window.linkiviDown?.();
      }
    };
    void follow();
    window.linkiviCanvaPrepare = window.setInterval(follow, 2000);
  }
}
