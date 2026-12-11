// Window of an Image or Video content (applications.md, rules 4 to 7): the preview follows the fields, the point to
// keep is chosen on the image, the clip is set with two handles on the images of the video and gives the length (rule 4 bis).
// The same fields of a media in a slideshow end with « .{id} » (rule 40 bis): slideshow.js calls window.linkiviContent for each.
// Without script, the fields work alone.
{
  /**
   * Follows the fields of `root` whose names end with `suffix`. The preview `stage` shows them only while `shown()` says so;
   * `size` gives the media's width and height, for the frame a screen keeps around the point.
   */
  const linkiviContent = (root, { suffix = "", stage = null, shown = () => true, size = null } = {}) => {
    const form = root.closest("form") || root;
    const field = (name) => root.querySelector(`[name="${name}${suffix}"]`);
    const checked = (name) => root.querySelector(`[name="${name}${suffix}"]:checked`)?.value;
    const clock = (seconds) => `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, "0")}`;
    const seconds = (text) => {
      const parts = String(text || "").trim().split(":");
      if (parts.length > 2 || parts.some((p) => !/^\d{1,5}$/.test(p))) return null;
      const [a, b] = parts.map(Number);
      if (parts.length === 2 && b > 59) return null;
      return parts.length === 1 ? a : a * 60 + b;
    };

    // The point to keep, and the frame a screen of the preview's format keeps around it.
    const pick = root.querySelector("[data-focus-pick]");
    const focus = () => ({ x: Number(field("FocusX")?.value ?? 50), y: Number(field("FocusY")?.value ?? 50) });
    const drawFocus = () => {
      if (!pick || !stage) return;
      const { x, y } = focus();
      const ring = pick.querySelector(".ring");
      ring.style.left = `${x}%`;
      ring.style.top = `${y}%`;
      const keep = pick.querySelector(".keep");
      const media = size ? size() : { width: Number(stage.dataset.width), height: Number(stage.dataset.height) };
      const image = media.width / media.height;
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
    root.querySelectorAll("[data-color]").forEach((swatch) => {
      swatch.addEventListener("click", () => {
        field("Color").value = swatch.dataset.color;
        render();
      });
    });

    // The clip: two handles on the bar, the two times, the length that comes from them.
    const extract = root.querySelector("[data-extract]");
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
      const total = root.querySelector("[data-total]");
      if (total && clip().valid && plays >= 1) total.textContent = clock((end - start) * plays);
    };
    if (extract && length) {
      const track = extract.querySelector("[data-trim]");
      const tip = extract.querySelector(".trim-tip");
      const rawAt = (e) => {
        const box = track.getBoundingClientRect();
        return Math.min(Math.max((e.clientX - box.left) / box.width, 0), 1) * length;
      };
      const timeAt = (e) => Math.round(rawAt(e));
      extract.querySelectorAll("[data-handle]").forEach((handle) => {
        handle.addEventListener("pointerdown", (event) => {
          event.stopPropagation();
          handle.setPointerCapture(event.pointerId);
          handle.classList.add("is-active");
          const first = handle.dataset.handle === "start";
          // Where the pointer took the handle: a press without a move keeps the time.
          const grab = rawAt(event) - (first ? clip().start : clip().end);
          const move = (e) => {
            const at = Math.round(Math.min(Math.max(rawAt(e) - grab, 0), length));
            const { start, end } = clip();
            const time = first ? Math.min(at, end - 1) : Math.max(at, start + 1);
            field(first ? "Start" : "End").value = clock(time);
            tip.textContent = clock(time);
            tip.style.left = `${(time / length) * 100}%`;
            tip.hidden = false;
            showMoment(time, first ? extract.dataset.startAt : extract.dataset.endAt);
            render();
          };
          const stop = () => {
            handle.classList.remove("is-active");
            tip.hidden = true;
            handle.removeEventListener("pointermove", move);
            handle.removeEventListener("pointerup", stop);
          };
          handle.addEventListener("pointermove", move);
          handle.addEventListener("pointerup", stop);
          move(event);
        });
      });
      // A click in the bar shows that moment in the preview, the clip unchanged (rule 4 bis).
      track.addEventListener("pointerdown", (event) => { if (video) seek(timeAt(event)); });

      // The images of the video, when the server has made them; the gradient otherwise (ADR 0018).
      const film = extract.querySelector("[data-film]");
      if (film) {
        film.hidden = false;
        film.classList.add("is-loading");
        track.classList.add("has-film");
        const picture = new Image();
        picture.onload = () => {
          film.style.setProperty("--film", `url("${film.dataset.film}")`);
          film.classList.remove("is-loading");
        };
        picture.onerror = () => {
          film.hidden = true;
          track.classList.remove("has-film");
        };
        picture.src = film.dataset.film;
      }
      extract.querySelector("[data-extract-whole]")?.addEventListener("click", () => {
        field("Start").value = clock(0);
        field("End").value = clock(length);
        render();
      });
    }

    // The preview, as the player will show it.
    const video = root === form ? stage?.querySelector("video") : null;
    const playhead = extract?.querySelector(".trim-playhead");
    const moment = video ? Object.assign(document.createElement("span"), { className: "look-moment", hidden: true }) : null;
    if (moment) stage.append(moment);
    const follow = () => {
      if (!playhead || !length) return;
      playhead.style.left = `${(Math.min(video.currentTime, length) / length) * 100}%`;
      if (!video.paused) requestAnimationFrame(follow);
    };
    // The preview stops on the moment of a handle or of a click in the bar.
    let sought = false;
    function seek(time) {
      sought = true;
      moment.hidden = true;
      video.pause();
      video.currentTime = time;
      if (playhead) playhead.hidden = false;
      follow();
    }
    function showMoment(time, text) {
      if (!video) return;
      seek(time);
      if (playhead) playhead.hidden = true;
      moment.textContent = (text || "{0}").replace("{0}", clock(time));
      moment.hidden = false;
    }
    if (video) {
      video.addEventListener("timeupdate", () => {
        const { start, end, valid } = clip();
        if (!video.paused && valid && (video.currentTime >= end || video.currentTime < start - 0.5)) video.currentTime = start;
      });
      video.addEventListener("play", () => {
        moment.hidden = true;
        if (playhead) playhead.hidden = false;
        follow();
      });
      video.addEventListener("loadedmetadata", () => { if (!sought) video.currentTime = clip().start; });
    }
    const render = () => {
      if (stage && shown()) {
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
      root.querySelectorAll("[data-color]").forEach((s) => s.classList.toggle("on", s.dataset.color === code));
      const out = root.querySelector("[data-volume-out]");
      if (out) out.textContent = out.dataset.format.replace("{0}", field("Volume").value);
      drawFocus();
      drawClip();
    };
    root.addEventListener("input", render);
    root.addEventListener("change", render);
    root.addEventListener("click", (event) => { if (event.target.closest(".stepper button")) window.setTimeout(render); });
    render();
    return { render, clip, seconds };
  };
  window.linkiviContent = linkiviContent;

  const form = document.querySelector(".content-window");
  if (form) linkiviContent(form, { stage: form.querySelector("[data-look-stage]") });
}
