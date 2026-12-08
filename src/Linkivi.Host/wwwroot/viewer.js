"use strict";
// Visionneuse et retouche (spec medias.md, rules 13 and 14). Without script, the arrows and the strip are links, the
// name is saved with a button and the editor crops the largest centred frame of the format chosen.

// Viewer: ← → open the media before and after, Échap closes; the name is saved on leaving the field, and when a
// link of the viewer is followed with a changed name, the name is saved first and the link opened after.
{
  // One viewer at a time: its listeners on the document go with it when another one takes its place.
  let leave = null;
  const setUpViewer = (overlay, go) => {
    leave?.abort();
    leave = null;
    if (!overlay) return;
    leave = new AbortController();
    const { signal } = leave;
    const form = overlay.querySelector("form");
    const name = overlay.querySelector("[data-autosave]");
    const then = overlay.querySelector("[data-viewer-then]");
    let sending = false;
    const dirty = () => !!name && name.value !== name.defaultValue;
    const save = (address) => {
      if (sending || !form) return;
      sending = true;
      if (then && address) then.value = address;
      form.requestSubmit();
    };
    const follow = (address) => {
      if (dirty()) save(address);
      else if (!sending) go(address);
    };

    name?.addEventListener("change", () => { if (dirty()) save(then?.value); });
    overlay.addEventListener("pointerdown", (event) => {
      const link = event.target.closest("a[href]:not([download])");
      if (link && dirty() && then) then.value = link.getAttribute("href");
    }, true);
    overlay.addEventListener("click", (event) => {
      const link = event.target.closest("a[href]:not([download])");
      if (!link) return;
      if (sending) event.preventDefault();
      else if (dirty()) { event.preventDefault(); save(link.getAttribute("href")); }
    });

    // Full screen: the media alone; ← → go through the strip there, and the viewer opens on the last one seen.
    const main = overlay.querySelector("[data-viewer-main]");
    const items = Array.from(overlay.querySelectorAll("[data-strip-id]"));
    let shown = items.findIndex((item) => item.getAttribute("aria-current") === "true");
    const first = shown;
    [shown - 1, shown + 1].forEach((index) => {
      if (shown >= 0 && items[index]?.dataset.stripKind === "image") new Image().src = `/media/${items[index].dataset.stripId}`;
    });
    const full = overlay.querySelector("[data-fullscreen]");
    if (full && main && document.fullscreenEnabled) {
      full.hidden = false;
      full.addEventListener("click", () => main.requestFullscreen().catch(() => {}));
      document.addEventListener("fullscreenchange", () => {
        if (!document.fullscreenElement && shown !== first && items[shown]) follow(items[shown].getAttribute("href"));
      }, { signal });
    }
    const showInFull = (step) => {
      const next = shown + step;
      const stage = main?.querySelector("[data-viewer-stage]");
      if (!stage || next < 0 || next >= items.length) return;
      shown = next;
      const { stripId: id, stripKind: kind } = items[shown].dataset;
      stage.querySelector(".video-controls")?.remove();
      stage.replaceChildren();
      if (kind === "image") {
        const image = document.createElement("img");
        image.src = `/media/${id}`;
        image.alt = items[shown].getAttribute("aria-label") || "";
        stage.append(image);
      } else if (kind === "video") {
        const video = document.createElement("video");
        Object.assign(video, { src: `/media/${id}`, controls: true, muted: true, playsInline: true, autoplay: true });
        stage.append(video);
      }
    };

    document.addEventListener("keydown", (event) => {
      if (event.defaultPrevented || event.altKey || event.ctrlKey || event.metaKey) return;
      const typing = event.target.closest?.("input, textarea, select, [contenteditable]");
      if (event.key === "Escape") {
        if (document.fullscreenElement || document.querySelector("details[open]")) return;
        if (typing && dirty()) { event.target.blur(); return; }
        event.preventDefault();
        follow(overlay.dataset.close);
        return;
      }
      if (typing || (event.key !== "ArrowLeft" && event.key !== "ArrowRight")) return;
      const step = event.key === "ArrowLeft" ? -1 : 1;
      if (document.fullscreenElement) { event.preventDefault(); showInFull(step); return; }
      const arrow = overlay.querySelector(`a[data-viewer="${step < 0 ? "prev" : "next"}"]`);
      if (arrow) { event.preventDefault(); follow(arrow.getAttribute("href")); }
    }, { signal });

    // A link of the viewer followed with an unsaved name is sent by the form; the others open without reloading the page.
    overlay.addEventListener("click", (event) => {
      if (event.defaultPrevented || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
      const link = event.target.closest("a[data-viewer], a[data-strip-id], a.modal-close");
      if (!link) return;
      event.preventDefault();
      follow(link.getAttribute("href"));
    });
  };

  const overlay = document.querySelector("[data-viewer-overlay]");
  if (overlay) setUpViewer(overlay, (address) => window.linkiviOpenViewer ? window.linkiviOpenViewer(address) : (window.location.href = address));
  window.linkiviSetUpViewer = setUpViewer;
}

// Editor: the image drawn turned, mirrored, straightened and coloured as the server will do it (ImageRetouch.cs),
// with a frame to move or resize. The frame is sent in fractions of the turned image; left as it was, it is not sent.
{
  const stage = document.querySelector("[data-editor-stage]");
  const image = stage?.querySelector("[data-editor-image]");
  const form = stage?.closest("form");
  if (stage && image && form) {
    const field = (selector) => form.querySelector(selector);
    const state = { turns: 0, flipH: false, flipV: false, straighten: 0, brightness: 0, contrast: 0, saturation: 0, ratio: null, crop: null };
    const canvas = document.createElement("canvas");
    const box = document.createElement("div");
    box.className = "crop-box";
    box.innerHTML = '<span class="thirds"></span><i class="h tl" data-corner="tl"></i><i class="h tr" data-corner="tr"></i><i class="h bl" data-corner="bl"></i><i class="h br" data-corner="br"></i>';
    const size = () => {
      const sideways = state.turns % 2 === 1;
      return { width: sideways ? image.naturalHeight : image.naturalWidth, height: sideways ? image.naturalWidth : image.naturalHeight };
    };
    const fill = (width, height, degrees) => {
      const angle = (Math.abs(degrees) * Math.PI) / 180;
      const [cos, sin] = [Math.cos(angle), Math.sin(angle)];
      return Math.max((width * cos + height * sin) / width, (width * sin + height * cos) / height);
    };
    // The frame kept: the one moved by the person, or the largest centred one of the format, or the whole image.
    const frame = () => {
      if (state.crop) return state.crop;
      const { width, height } = size();
      if (!state.ratio) return { x: 0, y: 0, w: 1, h: 1 };
      const w = width / height > state.ratio ? (height * state.ratio) / width : 1;
      const h = width / height > state.ratio ? 1 : width / state.ratio / height;
      return { x: (1 - w) / 2, y: (1 - h) / 2, w, h };
    };

    const render = () => {
      const { width, height } = size();
      const scale = Math.min(1, 1600 / Math.max(width, height));
      canvas.width = Math.max(1, Math.round(width * scale));
      canvas.height = Math.max(1, Math.round(height * scale));
      stage.style.setProperty("--ar", `${width} / ${height}`);
      stage.style.setProperty("--ar-n", String(width / height));
      const context = canvas.getContext("2d");
      context.translate(canvas.width / 2, canvas.height / 2);
      context.rotate((state.straighten * Math.PI) / 180);
      const grow = fill(width, height, state.straighten);
      context.scale(grow, grow);
      context.scale(state.flipH ? -1 : 1, state.flipV ? -1 : 1);
      context.rotate((state.turns * Math.PI) / 2);
      const [w, h] = [image.naturalWidth * scale, image.naturalHeight * scale];
      context.drawImage(image, -w / 2, -h / 2, w, h);
      canvas.style.filter = `brightness(${1 + state.brightness / 100}) contrast(${1 + state.contrast / 100}) saturate(${1 + state.saturation / 100})`;
      const kept = frame();
      Object.assign(box.style, { left: `${kept.x * 100}%`, top: `${kept.y * 100}%`, width: `${kept.w * 100}%`, height: `${kept.h * 100}%` });
      const label = field("[data-editor-size]");
      label.textContent = label.dataset.template.replace("{0}", String(Math.max(1, Math.round(kept.w * width)))).replace("{1}", String(Math.max(1, Math.round(kept.h * height))));
      ["x", "y", "w", "h"].forEach((key) => { field(`[data-editor-crop="${key}"]`).value = state.crop ? state.crop[key].toFixed(5) : ""; });
      field("[data-editor-turns]").value = String(state.turns);
      field('[data-editor-flip="h"]').value = String(state.flipH);
      field('[data-editor-flip="v"]').value = String(state.flipV);
    };

    const start = () => {
      image.hidden = true;
      stage.classList.remove("is-portrait");
      stage.classList.add("is-live");
      stage.append(canvas, box);
      form.querySelectorAll("[data-editor-live]").forEach((element) => { element.hidden = false; });
      render();
    };
    if (image.complete && image.naturalWidth) start();
    else image.addEventListener("load", start, { once: true });

    form.querySelectorAll("[data-editor-ratio]").forEach((input) => input.addEventListener("change", () => {
      const [a, b] = input.value.split(":").map(Number);
      state.ratio = b ? a / b : null;
      state.crop = null;
      render();
    }));
    // A quarter turn to the right, seen on the image as it is shown: with one mirror on, the turn before it goes the other way.
    form.querySelectorAll("[data-editor-turn]").forEach((button) => button.addEventListener("click", () => {
      const way = state.flipH !== state.flipV ? -1 : 1;
      state.turns = (((state.turns + way * Number(button.dataset.editorTurn)) % 4) + 4) % 4;
      state.crop = null;
      render();
    }));
    form.querySelectorAll("[data-editor-mirror]").forEach((button) => button.addEventListener("click", () => {
      const key = button.dataset.editorMirror === "h" ? "flipH" : "flipV";
      state[key] = !state[key];
      button.setAttribute("aria-pressed", String(state[key]));
      render();
    }));
    form.querySelectorAll("[data-editor-adjust]").forEach((input) => {
      const output = form.querySelector(`output[for="${input.id}"]`);
      const update = () => {
        const value = Number(input.value);
        state[input.dataset.editorAdjust] = value;
        if (output) output.textContent = `${value > 0 ? "+" : ""}${value}${output.dataset.unit || ""}`;
        render();
      };
      input.addEventListener("input", update);
      input.addEventListener("dblclick", () => { input.value = "0"; update(); });
    });

    // The frame: dragged inside to move it, by a corner to resize it; the format chosen is kept.
    let drag = null;
    box.addEventListener("pointerdown", (event) => {
      event.preventDefault();
      box.setPointerCapture(event.pointerId);
      drag = { corner: event.target.dataset.corner, x: event.clientX, y: event.clientY, from: { ...frame() } };
    });
    box.addEventListener("pointermove", (event) => {
      if (!drag) return;
      const rect = stage.getBoundingClientRect();
      const dx = (event.clientX - drag.x) / rect.width;
      const dy = (event.clientY - drag.y) / rect.height;
      const from = drag.from;
      const min = 0.05;
      let next;
      if (!drag.corner) {
        next = { ...from, x: Math.min(1 - from.w, Math.max(0, from.x + dx)), y: Math.min(1 - from.h, Math.max(0, from.y + dy)) };
      } else {
        const left = drag.corner.endsWith("l");
        const top = drag.corner.startsWith("t");
        const fixedX = left ? from.x + from.w : from.x;
        const fixedY = top ? from.y + from.h : from.y;
        let w = Math.max(min, left ? fixedX - (from.x + dx) : from.w + dx);
        let h = Math.max(min, top ? fixedY - (from.y + dy) : from.h + dy);
        w = Math.min(w, left ? fixedX : 1 - fixedX);
        h = Math.min(h, top ? fixedY : 1 - fixedY);
        if (state.ratio) {
          const { width, height } = size();
          const asked = (w * width) / state.ratio / height;
          if (asked <= h) h = asked;
          else w = (h * height * state.ratio) / width;
        }
        next = { x: left ? fixedX - w : fixedX, y: top ? fixedY - h : fixedY, w, h };
      }
      state.crop = next;
      render();
    });
    const stop = () => { drag = null; };
    box.addEventListener("pointerup", stop);
    box.addEventListener("pointercancel", stop);

    // « Maintenir pour voir l'original »: the image as imported while the button is held.
    const original = form.querySelector("[data-editor-original]");
    const hold = (on) => {
      stage.classList.toggle("showing-original", on);
      image.hidden = !on;
      canvas.hidden = on;
    };
    original?.addEventListener("pointerdown", () => hold(true));
    ["pointerup", "pointerleave", "pointercancel", "blur"].forEach((name) => original?.addEventListener(name, () => hold(false)));
    original?.addEventListener("keydown", (event) => { if (event.key === " " || event.key === "Enter") { event.preventDefault(); hold(true); } });
    original?.addEventListener("keyup", () => hold(false));
  }
}
