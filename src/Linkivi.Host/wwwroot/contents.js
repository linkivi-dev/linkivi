// Window of an Image or Video content (applications.md, rules 4 to 7): the preview follows the fields, the point to
// keep is chosen on the image, the clip is set with two handles and gives the length. Without script, the fields work alone.
{
  const form = document.querySelector(".content-window");
  if (form) {
    const stage = form.querySelector("[data-look-stage]");
    const field = (name) => form.querySelector(`[name="${name}"]`);
    const checked = (name) => form.querySelector(`[name="${name}"]:checked`)?.value;
    const clock = (seconds) => `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, "0")}`;
    const seconds = (text) => {
      const parts = String(text || "").trim().split(":");
      if (parts.length > 2 || parts.some((p) => !/^\d{1,5}$/.test(p))) return null;
      const [a, b] = parts.map(Number);
      if (parts.length === 2 && b > 59) return null;
      return parts.length === 1 ? a : a * 60 + b;
    };

    // The point to keep, and the frame a screen of the preview's format keeps around it.
    const pick = form.querySelector("[data-focus-pick]");
    const focus = () => ({ x: Number(field("FocusX")?.value ?? 50), y: Number(field("FocusY")?.value ?? 50) });
    const drawFocus = () => {
      if (!pick || !stage) return;
      const { x, y } = focus();
      const ring = pick.querySelector(".ring");
      ring.style.left = `${x}%`;
      ring.style.top = `${y}%`;
      const keep = pick.querySelector(".keep");
      const image = Number(stage.dataset.width) / Number(stage.dataset.height);
      const screen = form.querySelector('[name="preview-format"][value="portrait"]:checked') || stage.classList.contains("is-portrait") ? 9 / 16 : 16 / 9;
      if (!image) return;
      const w = image > screen ? (screen / image) * 100 : 100;
      const h = image > screen ? 100 : (image / screen) * 100;
      keep.hidden = w > 99.5 && h > 99.5;
      keep.style.width = `${w}%`;
      keep.style.height = `${h}%`;
      keep.style.left = `${Math.min(Math.max(x - w / 2, 0), 100 - w)}%`;
      keep.style.top = `${Math.min(Math.max(y - h / 2, 0), 100 - h)}%`;
    };
    const setFocus = (x, y) => {
      field("FocusX").value = String(Math.round(Math.min(Math.max(x, 0), 100)));
      field("FocusY").value = String(Math.round(Math.min(Math.max(y, 0), 100)));
      render();
    };
    if (pick) {
      const at = (event) => {
        const box = pick.getBoundingClientRect();
        setFocus(((event.clientX - box.left) / box.width) * 100, ((event.clientY - box.top) / box.height) * 100);
      };
      let dragging = false;
      pick.addEventListener("pointerdown", (event) => { dragging = true; pick.setPointerCapture(event.pointerId); at(event); });
      pick.addEventListener("pointermove", (event) => { if (dragging) at(event); });
      pick.addEventListener("pointerup", () => { dragging = false; });
      pick.addEventListener("keydown", (event) => {
        const step = { ArrowLeft: [-5, 0], ArrowRight: [5, 0], ArrowUp: [0, -5], ArrowDown: [0, 5] }[event.key];
        if (!step) return;
        event.preventDefault();
        const { x, y } = focus();
        setFocus(x + step[0], y + step[1]);
      });
    }

    // Colours: a swatch fills the code; the code marks its swatch.
    form.querySelectorAll("[data-color]").forEach((swatch) => {
      swatch.addEventListener("click", () => {
        field("Color").value = swatch.dataset.color;
        render();
      });
    });

    // The clip: two handles on the bar, the two times, the length that comes from them.
    const extract = form.querySelector("[data-extract]");
    const length = Number(extract?.dataset.length || 0);
    const clip = () => {
      const start = seconds(field("Start")?.value);
      const end = seconds(field("End")?.value);
      return { start: start ?? 0, end: end ?? length, valid: start !== null && end !== null && end - start >= 1 && end <= length };
    };
    const drawClip = () => {
      if (!extract || !length) return;
      const { start, end } = clip();
      const left = (Math.min(start, length) / length) * 100;
      const right = (Math.min(end, length) / length) * 100;
      extract.querySelector(".trim-before").style.width = `${left}%`;
      extract.querySelector(".trim-after").style.width = `${100 - right}%`;
      Object.assign(extract.querySelector(".trim-sel").style, { left: `${left}%`, right: `${100 - right}%` });
      extract.querySelector('[data-handle="start"]').style.left = `${left}%`;
      extract.querySelector('[data-handle="end"]').style.left = `${right}%`;
      const plays = Number(field("Plays")?.value);
      const total = form.querySelector("[data-total]");
      if (total && clip().valid && plays >= 1) total.textContent = clock((end - start) * plays);
    };
    if (extract && length) {
      const track = extract.querySelector("[data-trim]");
      extract.querySelectorAll("[data-handle]").forEach((handle) => {
        handle.addEventListener("pointerdown", (event) => {
          handle.setPointerCapture(event.pointerId);
          const move = (e) => {
            const box = track.getBoundingClientRect();
            const at = Math.round(Math.min(Math.max((e.clientX - box.left) / box.width, 0), 1) * length);
            const { start, end } = clip();
            if (handle.dataset.handle === "start") field("Start").value = clock(Math.min(at, end - 1));
            else field("End").value = clock(Math.max(at, start + 1));
            render();
          };
          const stop = () => { handle.removeEventListener("pointermove", move); handle.removeEventListener("pointerup", stop); };
          handle.addEventListener("pointermove", move);
          handle.addEventListener("pointerup", stop);
        });
      });
      extract.querySelector("[data-extract-whole]")?.addEventListener("click", () => {
        field("Start").value = clock(0);
        field("End").value = clock(length);
        render();
      });
    }

    // The preview, as the player will show it.
    const video = stage?.querySelector("video");
    if (video) {
      video.addEventListener("timeupdate", () => {
        const { start, end, valid } = clip();
        if (valid && (video.currentTime >= end || video.currentTime < start - 0.5)) video.currentTime = start;
      });
      video.addEventListener("loadedmetadata", () => { video.currentTime = clip().start; });
    }
    const render = () => {
      if (stage) {
        stage.dataset.fit = checked("Fit") || "whole";
        stage.dataset.background = checked("Background") || stage.dataset.background;
        if (!video) stage.dataset.motion = checked("Motion") || "none";
        const color = field("Color")?.value || "";
        if (/^#?[0-9a-f]{6}$/i.test(color)) stage.style.setProperty("--look-color", color.startsWith("#") ? color : `#${color}`);
        const { x, y } = focus();
        stage.style.setProperty("--look-x", `${x}%`);
        stage.style.setProperty("--look-y", `${y}%`);
        const duration = seconds(field("Duration")?.value);
        if (duration) stage.style.setProperty("--look-seconds", `${duration}s`);
      }
      const code = (field("Color")?.value || "").toUpperCase().replace(/^([0-9A-F])/, "#$1");
      form.querySelectorAll("[data-color]").forEach((s) => s.classList.toggle("on", s.dataset.color === code));
      const out = form.querySelector("[data-volume-out]");
      if (out) out.textContent = out.dataset.format.replace("{0}", field("Volume").value);
      drawFocus();
      drawClip();
    };
    form.addEventListener("input", render);
    form.addEventListener("change", render);
    form.addEventListener("click", (event) => { if (event.target.closest(".stepper button")) window.setTimeout(render); });
    render();
  }
}
