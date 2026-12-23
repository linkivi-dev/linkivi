// Folders of Médias, Compositions, Listes and Scènes (interface.md, rules 19 to 29): drag an item on another to make a folder, on a folder
// to put it in, on the title or the band to take it out; a box on each card selects several items, and the bar puts them in a folder.
// A mouse drags at once; a finger holds 0.5 s first. On a phone, holding selects instead: dragging fights with scrolling.
"use strict";
{
  const ui = document.querySelector("template[data-folder-ui]");
  const form = document.querySelector("form[data-folder-form]");

  const rename = document.querySelector("form[data-folder-rename] input[name='Rename.Name']");
  if (rename) {
    const start = rename.value;
    rename.focus();
    rename.select();
    rename.addEventListener("blur", () => {
      if (rename.value.trim() && rename.value !== start) rename.form.requestSubmit();
    });
    rename.addEventListener("keydown", (event) => {
      if (event.key === "Escape") { rename.value = start; rename.blur(); }
    });
  }

  if (ui && form) {
    const words = ui.dataset;
    const inside = words.inside === "true";
    // On Écrans, a screen is dropped on the title of a zone to move it there (rule 15): no folder is made, nothing is selected.
    const zones = words.zones === "true";
    const choices = [...ui.content.querySelectorAll("[data-choice]")].map((b) => ({ id: b.dataset.choice, name: b.textContent }));
    const phone = () => window.matchMedia("(max-width: 720px)").matches;
    const items = () => [...document.querySelectorAll("[data-folder-item]")];
    const selected = new Set();

    const send = (ids, target) => {
      form.querySelector("[data-folder-items]").value = [...ids].join(",");
      let field = form.querySelector("input[name='Drop.Target']");
      if (!field) {
        field = document.createElement("input");
        field.type = "hidden";
        field.name = "Drop.Target";
        form.append(field);
      }
      field.value = target;
      form.requestSubmit();
    };

    // Selection: a box on each card, a bar at the bottom of the page.
    const bar = document.createElement("div");
    bar.className = "folder-bar";
    bar.hidden = true;
    bar.innerHTML = '<span class="folder-bar-count"></span><span class="folder-bar-gap"></span>'
      + '<div class="folder-bar-put"><button type="button" class="btn btn-primary btn-small" aria-haspopup="true"></button><div class="menu up folder-bar-menu" hidden></div></div>'
      + '<button type="button" class="btn btn-ghost btn-small folder-bar-clear"></button>';
    const putButton = bar.querySelector(".folder-bar-put > button");
    const menu = bar.querySelector(".folder-bar-menu");
    putButton.textContent = words.put;
    bar.querySelector(".folder-bar-clear").textContent = words.clear;
    const option = (label, target, icon) => {
      const button = document.createElement("button");
      button.type = "button";
      if (icon) button.classList.add("folder-choice");
      button.textContent = label;
      button.addEventListener("click", () => send(selected, target));
      return button;
    };
    choices.forEach((c) => menu.append(option(c.name, c.id, true)));
    menu.append(option(words.new, "new", false));
    menu.append(option(words.none, "out", false));
    putButton.addEventListener("click", () => { menu.hidden = !menu.hidden; });
    document.addEventListener("click", (event) => { if (!bar.contains(event.target)) menu.hidden = true; });
    bar.querySelector(".folder-bar-clear").addEventListener("click", () => { selected.clear(); refresh(); });
    if (!zones) document.body.append(bar);

    const refresh = () => {
      items().forEach((item) => {
        const on = selected.has(item.dataset.folderItem);
        item.classList.toggle("is-selected", on);
        item.querySelector(".folder-check")?.setAttribute("aria-pressed", on ? "true" : "false");
      });
      bar.hidden = selected.size === 0;
      document.body.classList.toggle("has-folder-bar", selected.size > 0);
      bar.querySelector(".folder-bar-count").textContent = selected.size === 1 ? words.one : words.many.replace("{0}", selected.size);
      if (selected.size === 0) menu.hidden = true;
    };
    const toggle = (id) => { if (selected.has(id)) selected.delete(id); else selected.add(id); refresh(); };

    items().forEach((item) => {
      item.querySelectorAll("a, img").forEach((el) => el.setAttribute("draggable", "false"));
      if (zones) return;
      const box = document.createElement("button");
      box.type = "button";
      box.className = "folder-check";
      box.setAttribute("aria-pressed", "false");
      box.setAttribute("aria-label", words.select.replace("{0}", item.dataset.folderLabel || ""));
      box.addEventListener("click", (event) => { event.preventDefault(); event.stopPropagation(); toggle(item.dataset.folderItem); });
      item.append(box);
    });

    // Dragging.
    let drag = null;
    let swallowClick = false;
    const band = document.createElement("div");
    band.className = "folder-out-band";
    band.textContent = words.out;
    band.setAttribute("data-folder-out", "");

    const pill = document.createElement("span");
    pill.className = "folder-drop-pill";

    const clearTarget = () => {
      if (drag?.target) drag.target.classList.remove("is-drop-target");
      pill.remove();
      if (drag) { drag.target = null; drag.kind = null; window.clearTimeout(drag.dwell); }
    };

    const targetAt = (x, y) => {
      const under = document.elementFromPoint(x, y);
      if (!under) return null;
      const out = under.closest("[data-folder-out]");
      if (out && inside) return { el: out, kind: "out" };
      const folder = under.closest("[data-folder-drop]");
      if (folder) return { el: folder, kind: "into", id: folder.dataset.folderDrop, name: folder.dataset.folderName };
      const item = under.closest("[data-folder-item]");
      if (item && !inside && !zones && !drag.ids.has(item.dataset.folderItem)) return { el: item, kind: "create", id: item.dataset.folderItem };
      return null;
    };

    const show = (found) => {
      if (found?.el === drag.target) return;
      clearTarget();
      if (!found) return;
      drag.target = found.el;
      drag.kind = found.kind;
      drag.id = found.id;
      const light = () => {
        found.el.classList.add("is-drop-target");
        if (found.kind !== "out") {
          pill.textContent = found.kind === "into" ? words.into.replace("{0}", found.name) : words.create;
          found.el.append(pill);
        }
        drag.ready = true;
      };
      drag.ready = false;
      // On another item, a short wait (0.5 s) tells a folder apart from passing over.
      if (found.kind === "create") drag.dwell = window.setTimeout(light, 500); else light();
    };

    const begin = (item, event) => {
      const id = item.dataset.folderItem;
      const ids = selected.has(id) ? new Set(selected) : new Set([id]);
      const rect = item.getBoundingClientRect();
      const ghost = item.cloneNode(true);
      ghost.classList.add("folder-ghost");
      ghost.style.width = `${Math.min(rect.width, 220)}px`;
      document.body.append(ghost);
      if (ids.size > 1) {
        const count = document.createElement("span");
        count.className = "folder-ghost-count";
        count.textContent = ids.size;
        ghost.append(count);
      }
      drag = { item, ids, ghost, target: null, kind: null, ready: false, dx: 24, dy: 24 };
      ids.forEach((i) => document.querySelector(`[data-folder-item="${i}"]`)?.classList.add("is-lifted"));
      document.body.classList.add("folder-dragging");
      if (inside) document.querySelector(".page-full")?.querySelector(".toolbar, .page-head")?.after(band);
      move(event);
    };

    const move = (event) => {
      if (!drag) return;
      drag.ghost.style.transform = `translate(${event.clientX - drag.dx}px, ${event.clientY - drag.dy}px) rotate(-4deg)`;
      show(targetAt(event.clientX, event.clientY));
    };

    const end = (drop) => {
      if (!drag) return;
      const { ids, kind, id, ready } = drag;
      clearTarget();
      drag.ghost.remove();
      band.remove();
      document.querySelectorAll(".is-lifted").forEach((el) => el.classList.remove("is-lifted"));
      document.body.classList.remove("folder-dragging");
      drag = null;
      swallowClick = true;
      window.setTimeout(() => { swallowClick = false; }, 0);
      if (!drop || !ready || !kind) return;
      send(ids, kind === "out" ? "out" : id);
    };

    let press = null;
    document.addEventListener("pointerdown", (event) => {
      const item = event.target.closest("[data-folder-item]");
      if (!item || event.button !== 0 || event.target.closest(".folder-check, form, input, select, textarea, .usage")) return;
      press = { item, x: event.clientX, y: event.clientY, touch: event.pointerType !== "mouse", timer: 0 };
      if (press.touch) {
        press.timer = window.setTimeout(() => {
          if (!press) return;
          if (phone() && zones) { press = null; return; }
          if (phone()) { toggle(item.dataset.folderItem); swallowClick = true; press = null; return; }
          navigator.vibrate?.(15);
          begin(item, { clientX: press.x, clientY: press.y });
        }, 500);
      }
    });
    document.addEventListener("pointermove", (event) => {
      if (drag) { event.preventDefault(); move(event); return; }
      if (!press) return;
      const far = Math.hypot(event.clientX - press.x, event.clientY - press.y) > 8;
      if (!far) return;
      if (press.touch) { window.clearTimeout(press.timer); press = null; return; }
      const item = press.item;
      press = null;
      begin(item, event);
    });
    document.addEventListener("touchmove", (event) => { if (drag) event.preventDefault(); }, { passive: false });
    document.addEventListener("pointerup", () => {
      if (press) { window.clearTimeout(press.timer); press = null; }
      end(true);
    });
    document.addEventListener("pointercancel", () => { if (press) window.clearTimeout(press.timer); press = null; end(false); });
    document.addEventListener("keydown", (event) => { if (event.key === "Escape") end(false); });
    document.addEventListener("click", (event) => {
      if (swallowClick && event.target.closest("[data-folder-item], [data-folder-drop]")) { event.preventDefault(); event.stopPropagation(); }
      swallowClick = false;
    }, true);
    document.addEventListener("contextmenu", (event) => { if (press?.touch || drag) event.preventDefault(); });
  }
}

// Folders in a picker window (interface.md, rule 28): the folders first, a click opens one, « ‹ Médiathèque » comes back. Choices made in a
// folder stay chosen when it closes.
for (const grid of document.querySelectorAll(".picker-grid[data-picker-root]")) {
  const folders = [...grid.querySelectorAll("[data-picker-folder]")];
  if (!folders.length) continue;
  const crumb = document.createElement("li");
  crumb.className = "picker-crumb";
  const back = document.createElement("button");
  back.type = "button";
  back.className = "btn btn-ghost btn-small";
  back.textContent = `‹ ${grid.dataset.pickerRoot}`;
  const name = document.createElement("b");
  crumb.append(back, name);
  grid.prepend(crumb);
  const show = (folder) => {
    crumb.hidden = !folder;
    folders.forEach((li) => { li.hidden = !!folder; });
    grid.querySelectorAll(":scope > li:not(.picker-crumb):not([data-picker-folder])").forEach((li) => {
      li.hidden = folder ? li.dataset.pickerIn !== folder : !!li.dataset.pickerIn;
    });
    name.textContent = folder ? grid.querySelector(`[data-picker-folder="${folder}"] .tile-name`).textContent : "";
  };
  folders.forEach((li) => li.querySelector("button").addEventListener("click", () => show(li.dataset.pickerFolder)));
  back.addEventListener("click", () => show(null));
  show(null);
}

// Zones of Écrans folded by the person stay folded on this browser (interface.md, rule 29).
for (const fold of document.querySelectorAll("details[data-zone-fold]")) {
  const key = `linkivi-zone-${fold.dataset.zoneFold}`;
  // The page comes with every zone open: one already closed was folded by the person before this script ran.
  if (!fold.open) localStorage.setItem(key, "closed");
  else if (localStorage.getItem(key) === "closed") fold.open = false;
  fold.addEventListener("toggle", () => { if (fold.open) localStorage.removeItem(key); else localStorage.setItem(key, "closed"); });
}

// On a phone, « Voir les 7 dossiers » shows the folders past the fifth (interface.md, rule 31).
for (const more of document.querySelectorAll("[data-folder-row-more]")) {
  more.addEventListener("click", () => more.closest(".folder-section")?.classList.add("is-open"));
}
