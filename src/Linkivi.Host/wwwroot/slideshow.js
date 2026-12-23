// Window of a slideshow (applications.md, rules 33 to 43 and 40 bis). The strip under the preview opens the settings of the whole
// slideshow or of one media, orders the media by dragging and removes one. A media follows the slideshow's duration, sound, framing and
// motion until one of them is changed on it (« Modifié · Rétablir »). contents.js (window.linkiviContent) follows the fields of each media.
// Without script, the form posts the slideshow's settings and the media in the order of the page.
{
  const form = document.querySelector("[data-slideshow]");
  if (form && window.linkiviContent) {
    const video = form.dataset.video === "true";
    const stage = form.querySelector("[data-look-stage]");
    const media = stage.querySelector(".look-media");
    const backdrop = stage.querySelector(".look-backdrop");
    const wait = stage.querySelector("[data-stage-wait]");
    const strip = form.querySelector("[data-slides]");
    const common = form.querySelector('[data-panel="all"]');
    const groups = { seconds: ["Seconds"], sound: ["Sound", "Volume"], fit: ["Fit", "Background", "Color"], motion: ["Motion"] };
    const clock = (seconds) => `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, "0")}`;
    const chips = () => Array.from(strip.querySelectorAll(".slide-chip[data-id]"));
    const panelOf = (id) => form.querySelector(`.slide-panel[data-panel="${id}"]`);
    const views = new Map();
    let open = "all";
    let shown = chips()[0]?.dataset.id;

    const own = (id, group) => !panelOf(id).querySelector(`[name="Own.${id}"][value="${group}"]`).disabled;
    const groupOf = (name) => Object.keys(groups).find((g) => groups[g].includes(name));

    // A setting the media follows takes the slideshow's value; « alternate » gives zoom in, then zoom out.
    const mirror = (id) => {
      const panel = panelOf(id);
      const position = chips().findIndex((chip) => chip.dataset.id === id);
      Object.entries(groups).forEach(([group, names]) => {
        if (!panel.querySelector(`[name="Own.${id}"][value="${group}"]`) || own(id, group)) return;
        names.forEach((name) => {
          const source = common.querySelectorAll(`[name="${name}"]`);
          const target = panel.querySelectorAll(`[name="${name}.${id}"]`);
          if (!source.length || !target.length) return;
          if (source[0].type === "radio") {
            let value = Array.from(source).find((input) => input.checked)?.value;
            if (value === "alternate") value = position % 2 === 0 ? "zoom-in" : "zoom-out";
            target.forEach((input) => { input.checked = input.value === value; });
          } else if (source[0].type === "checkbox") {
            target[0].checked = source[0].checked;
          } else {
            target[0].value = source[0].value;
          }
        });
      });
      views.get(id)?.render();
    };

    const setOwn = (id, group, on) => {
      const mark = panelOf(id).querySelector(`[data-own="${group}"]`);
      if (!mark) return;
      mark.querySelector("input").disabled = !on;
      mark.querySelector(".own-same").hidden = on;
      mark.querySelector(".own-mark").hidden = !on;
      if (!on) mirror(id);
      const chip = strip.querySelector(`[data-id="${id}"]`);
      chip.classList.toggle("has-own", Object.keys(groups).some((g) => panelOf(id).querySelector(`[name="Own.${id}"][value="${g}"]`) && own(id, g)));
    };

    // How long each media stays, and the whole slideshow.
    const secondsOf = (id) => {
      const view = views.get(id);
      const field = (name) => panelOf(id).querySelector(`[name="${name}.${id}"]`)?.value;
      if (!video) return view.seconds(field("Seconds")) ?? 0;
      const clip = view.clip();
      return clip.valid ? (clip.end - clip.start) * (Number(field("Plays")) || 1) : 0;
    };
    const totals = () => {
      let sum = 0;
      chips().forEach((chip, index) => {
        const seconds = secondsOf(chip.dataset.id);
        sum += seconds;
        chip.querySelector("[data-chip-time]").textContent = panelOf(chip.dataset.id).querySelector("[data-extract-later]") ? "…" : clock(seconds);
        chip.querySelector(".slide-chip-rank").textContent = String(index + 1);
        const rank = panelOf(chip.dataset.id).querySelector("[data-slide-rank]");
        rank.textContent = rank.dataset.format.replace("{0}", index + 1).replace("{1}", chips().length);
      });
      form.querySelectorAll("[data-total]").forEach((out) => { if (!out.closest(".slide-panel:not([data-panel='all'])")) out.textContent = clock(sum); });
      const position = chips().findIndex((chip) => chip.dataset.id === shown);
      form.querySelector("[data-slide-position]").textContent = position >= 0 ? `· ${position + 1} / ${chips().length}` : "";
    };

    const show = () => {
      const panel = shown && panelOf(shown);
      if (!panel) return;
      // A file still copied from its source may have nothing to show yet (rule 135).
      for (const image of [media, backdrop]) {
        image.hidden = !panel.dataset.src;
        if (panel.dataset.src) image.src = panel.dataset.src;
      }
      wait.hidden = !panel.dataset.wait;
      wait.querySelector("b").textContent = panel.dataset.wait ?? "";
      views.get(shown).render();
      totals();
    };

    const select = (id) => {
      open = id && panelOf(id) ? id : "all";
      if (open !== "all") shown = open;
      form.querySelectorAll(".slide-panel").forEach((panel) => { panel.hidden = panel.dataset.panel !== open; });
      form.querySelector(".slide-all").classList.toggle("on", open === "all");
      chips().forEach((chip) => chip.classList.toggle("on", chip.dataset.id === open));
      form.querySelector(".modal-body.settings").scrollTop = 0;
      show();
    };

    chips().forEach((chip) => {
      const id = chip.dataset.id;
      const panel = panelOf(id);
      views.set(id, window.linkiviContent(panel, {
        suffix: `.${id}`,
        stage,
        shown: () => shown === id,
        size: () => ({ width: Number(panel.dataset.width), height: Number(panel.dataset.height) }),
      }));
    });

    window.linkiviContent(common, {});

    form.addEventListener("input", onChange);
    form.addEventListener("change", onChange);
    function onChange(event) {
      const name = event.target.name || "";
      if (common.contains(event.target)) {
        chips().forEach((chip) => mirror(chip.dataset.id));
      } else {
        const [base, id] = name.split(".");
        const group = groupOf(base);
        if (id && group) setOwn(id, group, true);
      }
      show();
    }

    form.addEventListener("click", (event) => {
      const go = event.target.closest("[data-panel-go]");
      const reset = event.target.closest("[data-own-reset]");
      const remove = event.target.closest("[data-slide-remove]");
      const swatch = event.target.closest("[data-color]");
      const panel = event.target.closest(".slide-panel");
      if (go) {
        select(go.dataset.panelGo);
      } else if (reset) {
        event.preventDefault();
        setOwn(panel.dataset.panel, reset.dataset.ownReset, false);
        totals();
      } else if (remove) {
        const id = panel.dataset.panel;
        strip.querySelector(`[data-id="${id}"]`).remove();
        panel.remove();
        views.delete(id);
        if (shown === id) shown = chips()[0]?.dataset.id;
        chips().forEach((chip) => mirror(chip.dataset.id));
        select("all");
      } else if (swatch && panel && panel !== common) {
        setOwn(panel.dataset.panel, "fit", true);
      } else if (swatch) {
        window.setTimeout(() => chips().forEach((chip) => mirror(chip.dataset.id)));
      }
    });

    // The point to keep of the media shown, by a click on the preview.
    stage.addEventListener("click", (event) => {
      const panel = shown && panelOf(shown);
      if (!panel || panel.querySelector(`[name="Fit.${shown}"]:checked`)?.value !== "fill") return;
      const box = stage.getBoundingClientRect();
      panel.querySelector(`[name="FocusX.${shown}"]`).value = Math.round(Math.min(Math.max((event.clientX - box.left) / box.width, 0), 1) * 100);
      panel.querySelector(`[name="FocusY.${shown}"]`).value = Math.round(Math.min(Math.max((event.clientY - box.top) / box.height, 0), 1) * 100);
      views.get(shown).render();
    });

    // Dragging a thumbnail of the strip.
    let dragged = null;
    strip.addEventListener("dragstart", (event) => {
      dragged = event.target.closest(".slide-chip");
      if (!dragged) return;
      event.dataTransfer.effectAllowed = "move";
      dragged.classList.add("is-dragged");
    });
    strip.addEventListener("dragover", (event) => {
      const over = event.target.closest(".slide-chip[data-id]");
      if (!dragged || !over || over === dragged) return;
      event.preventDefault();
      const box = over.getBoundingClientRect();
      strip.insertBefore(dragged, event.clientX < box.left + box.width / 2 ? over : over.nextElementSibling);
    });
    strip.addEventListener("dragend", () => {
      dragged?.classList.remove("is-dragged");
      dragged = null;
      chips().forEach((chip) => mirror(chip.dataset.id));
      totals();
    });

    // « Revoir la transition »: the next one that passes comes in (transitions.js).
    form.addEventListener("linkivi:next", (event) => {
      const all = chips();
      if (open !== "all" || !all.length) return;
      shown = all[(all.findIndex((chip) => chip.dataset.id === shown) + 1) % all.length].dataset.id;
      show();
      event.detail.seconds = secondsOf(shown);
    });

    select(form.dataset.open);
  }
}
