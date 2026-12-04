// Window of a slideshow (applications.md, rules 33 to 43): the slides are ordered by dragging or with the arrows, removed, and the
// preview follows the settings; with « fill », a click on the preview sets the point to keep of the slide shown. Without script, the form
// still posts the slides in the order of the page.
{
  const form = document.querySelector("[data-slideshow]");
  if (form) {
    const video = form.dataset.video === "true";
    const list = form.querySelector("[data-slides]");
    const stage = form.querySelector("[data-look-stage]");
    const media = stage.querySelector(".look-media");
    const backdrop = stage.querySelector(".look-backdrop");
    const field = (name) => form.querySelector(`[name="${name}"]`);
    const checked = (name) => form.querySelector(`[name="${name}"]:checked`)?.value;
    const clock = (seconds) => `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, "0")}`;
    const parse = (text) => {
      const parts = String(text || "").trim().split(":");
      if (parts.length > 2 || parts.some((p) => !/^\d{1,5}$/.test(p))) return null;
      const [a, b] = parts.map(Number);
      return parts.length === 1 ? a : a * 60 + b;
    };
    const slides = () => Array.from(list.querySelectorAll(".slide"));
    let current = 0;

    const total = () => {
      if (!video) return slides().length * (parse(field("Seconds")?.value) || 0);
      return slides().reduce((sum, slide) => {
        const start = parse(slide.querySelector('[name^="Start."]')?.value);
        const end = parse(slide.querySelector('[name^="End."]')?.value);
        return sum + (start !== null && end !== null && end > start ? end - start : 0);
      }, 0);
    };

    const show = () => {
      const all = slides();
      current = Math.min(Math.max(current, 0), Math.max(all.length - 1, 0));
      all.forEach((slide, index) => slide.classList.toggle("on", index === current));
      const slide = all[current];
      if (slide) {
        media.src = slide.dataset.src;
        backdrop.src = slide.dataset.src;
        const id = slide.dataset.id;
        stage.style.setProperty("--look-x", `${slide.querySelector(`[name="FocusX.${id}"]`).value}%`);
        stage.style.setProperty("--look-y", `${slide.querySelector(`[name="FocusY.${id}"]`).value}%`);
      }
      form.querySelector("[data-slide-position]").textContent = all.length ? `${current + 1} / ${all.length}` : "";
    };

    const render = () => {
      stage.dataset.fit = checked("Fit") || "whole";
      stage.dataset.background = checked("Background") || stage.dataset.background;
      if (!video) stage.dataset.motion = checked("Motion") === "alternate" ? "zoom-in" : checked("Motion") || "none";
      const color = field("Color")?.value || "";
      if (/^#?[0-9a-f]{6}$/i.test(color)) stage.style.setProperty("--look-color", color.startsWith("#") ? color : `#${color}`);
      const code = color.toUpperCase().replace(/^([0-9A-F])/, "#$1");
      form.querySelectorAll("[data-color]").forEach((s) => s.classList.toggle("on", s.dataset.color === code));
      form.querySelector("[data-total]").textContent = clock(total());
      form.querySelector("[data-count]").textContent = String(slides().length);
      show();
    };

    form.addEventListener("input", render);
    form.addEventListener("change", render);
    form.addEventListener("click", (event) => {
      if (event.target.closest(".stepper button")) window.setTimeout(render);
      const swatch = event.target.closest("[data-color]");
      if (swatch) {
        field("Color").value = swatch.dataset.color;
        render();
        return;
      }
      const slide = event.target.closest(".slide");
      const step = event.target.closest("[data-slide-step]");
      if (step) {
        current += Number(step.dataset.slideStep);
        const count = slides().length;
        current = (current + count) % Math.max(count, 1);
        show();
      } else if (event.target.closest("[data-slide-remove]")) {
        slide.remove();
        render();
      } else if (event.target.closest("[data-slide-move]")) {
        const by = Number(event.target.closest("[data-slide-move]").dataset.slideMove);
        const sibling = by < 0 ? slide.previousElementSibling : slide.nextElementSibling;
        if (sibling) by < 0 ? list.insertBefore(slide, sibling) : list.insertBefore(sibling, slide);
        current = slides().indexOf(slide);
        render();
        slide.querySelector(`[data-slide-move="${by}"]`)?.focus();
      } else if (slide && !event.target.closest("input")) {
        current = slides().indexOf(slide);
        show();
      }
    });

    // The point to keep of the slide shown.
    stage.addEventListener("click", (event) => {
      const slide = slides()[current];
      if (!slide || checked("Fit") !== "fill") return;
      const box = stage.getBoundingClientRect();
      const id = slide.dataset.id;
      const x = Math.round(Math.min(Math.max((event.clientX - box.left) / box.width, 0), 1) * 100);
      const y = Math.round(Math.min(Math.max((event.clientY - box.top) / box.height, 0), 1) * 100);
      slide.querySelector(`[name="FocusX.${id}"]`).value = x;
      slide.querySelector(`[name="FocusY.${id}"]`).value = y;
      show();
    });

    // Dragging a slide by its handle.
    let dragged = null;
    list.addEventListener("dragstart", (event) => {
      dragged = event.target.closest(".slide");
      if (dragged) event.dataTransfer.effectAllowed = "move";
    });
    list.addEventListener("dragover", (event) => {
      const over = event.target.closest(".slide");
      if (!dragged || !over || over === dragged) return;
      event.preventDefault();
      const box = over.getBoundingClientRect();
      list.insertBefore(dragged, event.clientY < box.top + box.height / 2 ? over : over.nextElementSibling);
    });
    list.addEventListener("dragend", () => {
      if (dragged) current = slides().indexOf(dragged);
      dragged = null;
      render();
    });
    render();
  }
}
