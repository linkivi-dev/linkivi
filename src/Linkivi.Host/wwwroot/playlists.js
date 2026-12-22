"use strict";
// Page of a playlist (spec listes.md, rules 3 and 4): drag the handle to reorder (the other rows slide out
// of the way), drag an application into the list, and the add window that numbers the images in the order of the clicks.
// In a block: the import of media.js may write the answered page into this one, which runs the scripts again.
{
  const list = document.querySelector("[data-drop-list]");

  function rowsOf(container) {
    return Array.from(container.querySelectorAll(":scope > .content-row"));
  }

  // The rows with their places before anything moves, in page coordinates, so that a row which slides
  // away does not change where the pointer seems to be.
  function measure(container) {
    const rows = rowsOf(container);
    const boxes = rows.map((row) => {
      const box = row.getBoundingClientRect();
      return { row, top: box.top + window.scrollY, height: box.height };
    });
    const pitch = boxes.length > 1 ? boxes[1].top - boxes[0].top : (boxes[0]?.height || 56);
    return { boxes, pitch };
  }

  // How many rows (other than the one at `skip`) have their middle above `y`: the place where something dropped at `y` lands.
  function placeAt(layout, y, skip) {
    return layout.boxes.filter((b, i) => i !== skip && b.top + b.height / 2 < y).length;
  }

  // Slides the rows from `place` on (other than `skip`) down by `pitch`, and every other one back home.
  function part(layout, place, skip, pitch) {
    let seen = 0;
    layout.boxes.forEach((b, i) => {
      if (i === skip) return;
      b.row.style.transform = seen >= place ? `translateY(${pitch}px)` : "";
      seen++;
    });
  }

  function settle(container) {
    container.classList.remove("parting");
    container.style.paddingBottom = "";
    rowsOf(container).forEach((row) => { row.style.transform = ""; });
  }

  function reduced() {
    return window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  }

  // Scrolls the page while the pointer is near the top or the bottom of the window.
  function autoScroll(clientY) {
    const edge = 60;
    if (clientY < edge) window.scrollBy(0, -Math.ceil((edge - clientY) / 4));
    else if (clientY > window.innerHeight - edge) window.scrollBy(0, Math.ceil((clientY - window.innerHeight + edge) / 4));
  }

  // Sends the new place of a row to the server with the row's own form (act=move, position from 0).
  function submitMove(row, position) {
    const form = row.querySelector("form.row-actions");
    const field = (name, value) => {
      const input = document.createElement("input");
      input.type = "hidden";
      input.name = name;
      input.value = value;
      form.appendChild(input);
    };
    field("act", "move");
    field("position", String(position));
    form.submit();
  }

  function setUpRow(row) {
    const grip = row.querySelector(".grip");
    if (!grip) return;
    grip.hidden = false;
    const start = rowsOf(list).indexOf(row);

    grip.addEventListener("pointerdown", (event) => {
      event.preventDefault();
      grip.setPointerCapture(event.pointerId);
      const layout = measure(list);
      const self = layout.boxes[start];
      const grabbedAt = event.clientY + window.scrollY;
      let pointerY = event.clientY;
      let place = start;
      let frame = 0;
      list.classList.add("parting");
      row.classList.add("lifted");

      // The lifted row follows the pointer; the others slide so that its place stays open under it.
      const follow = () => {
        autoScroll(pointerY);
        const shift = pointerY + window.scrollY - grabbedAt;
        row.style.transform = `translateY(${shift}px)`;
        place = placeAt(layout, self.top + self.height / 2 + shift, start);
        let seen = 0;
        layout.boxes.forEach((b, i) => {
          if (i === start) return;
          const offset = i > start && seen < place ? -layout.pitch : i < start && seen >= place ? layout.pitch : 0;
          b.row.style.transform = offset ? `translateY(${offset}px)` : "";
          seen++;
        });
        frame = pointerY < 60 || pointerY > window.innerHeight - 60 ? requestAnimationFrame(follow) : 0;
      };
      const move = (e) => {
        pointerY = e.clientY;
        if (!frame) frame = requestAnimationFrame(follow);
      };
      const end = (e) => {
        grip.removeEventListener("pointermove", move);
        grip.removeEventListener("pointerup", end);
        grip.removeEventListener("pointercancel", end);
        cancelAnimationFrame(frame);
        frame = 0;
        if (e.type === "pointerup") {
          pointerY = e.clientY;
          follow();
          cancelAnimationFrame(frame);
        }
        if (e.type === "pointerup" && place !== start) {
          // Lands in its new place, then the page comes back from the server in the new order.
          row.classList.add("landing");
          row.style.transform = `translateY(${(place - start) * layout.pitch}px)`;
          submitMove(row, place);
          return;
        }
        row.classList.remove("lifted");
        settle(list);
      };
      grip.addEventListener("pointermove", move);
      grip.addEventListener("pointerup", end);
      grip.addEventListener("pointercancel", end);
    });

    // Keyboard: Space takes the row, the arrows move it, Space puts it down, Escape gives up.
    grip.addEventListener("keydown", (event) => {
      const taken = row.classList.contains("taken");
      if (event.key === " " || event.key === "Enter") {
        event.preventDefault();
        if (!taken) {
          row.classList.add("taken");
          return;
        }
        row.classList.remove("taken");
        const target = rowsOf(list).indexOf(row);
        if (target !== start) submitMove(row, target);
      } else if (taken && (event.key === "ArrowUp" || event.key === "ArrowDown")) {
        event.preventDefault();
        const rows = rowsOf(list);
        const index = rows.indexOf(row);
        const next = event.key === "ArrowUp" ? index - 1 : index + 1;
        if (next < 0 || next >= rows.length) return;
        list.insertBefore(row, event.key === "ArrowUp" ? rows[next] : rows[next].nextSibling);
        grip.focus();
        const status = document.querySelector("[data-move-status]");
        const name = row.querySelector(".content-open b")?.textContent || "";
        if (status) status.textContent = list.dataset.movedLabel.replace("{0}", name).replace("{1}", String(next + 1));
      } else if (taken && event.key === "Escape") {
        window.location.reload();
      }
    });
  }

  if (list && list.dataset.dropList === "true") {
    rowsOf(list).forEach(setUpRow);
  }

  // Applications dragged from the column (listes.md, rule 3; maquettes/listes-glisser-nouvelle-ligne.html): pointer events, as the POC.
  // Outside the list the application's tile follows the pointer; over the page it becomes the whole new row, drawn as the rows of
  // the list, slightly tilted, and the rows slide to open its place. Dropped, it glides into that place and the add window opens
  // for it; dropped outside, it fades away. Escape gives up.
  const template = document.querySelector("template[data-new-row]");
  if (list && list.dataset.dropList === "true" && template) {
    const rowsList = list.tagName === "UL";
    const zone = list.closest(".page-full") ?? list;
    const clock = (s) => s < 3600 ? `${Math.floor(s / 60)}:${String(s % 60).padStart(2, "0")}`
      : `${Math.floor(s / 3600)}:${String(Math.floor(s / 60) % 60).padStart(2, "0")}:${String(s % 60).padStart(2, "0")}`;
    let drag = null;

    // The new row: the template filled with the application's mark, its provisional name and its type.
    function newRow(item) {
      const box = document.createElement("div");
      box.className = "carried";
      const rows = template.content.cloneNode(true);
      const dot = item.querySelector(".app-dot");
      rows.querySelector(".new-row-thumb").appendChild(dot.cloneNode(true));
      const small = dot.cloneNode(true);
      small.classList.add("sm");
      rows.querySelector(".content-type").append(small, item.querySelector("b").textContent);
      rows.querySelector(".content-open b").textContent = item.dataset.newName;
      box.appendChild(rows);
      const tile = document.createElement("div");
      tile.className = "carried-tile";
      tile.append(dot.cloneNode(true), item.querySelector(":scope > span:not(.app-dot)").cloneNode(true));
      box.appendChild(tile);
      return box;
    }

    function begin() {
      drag.started = true;
      document.body.classList.add("dragging-app");
      drag.item.classList.add("dragging");
      drag.layout = rowsList ? measure(list) : null;
      drag.numbers = rowsList ? rowsOf(list).map((row) => row.querySelector(".content-pos")) : [];
      const box = list.getBoundingClientRect();
      drag.left = box.left;
      drag.width = box.width;
      drag.tileWidth = drag.item.getBoundingClientRect().width;
      drag.box = newRow(drag.item);
      document.body.appendChild(drag.box);
      if (rowsList) {
        list.classList.add("parting");
      }
      drag.frame = requestAnimationFrame(tick);
    }

    // The place under the pointer, or null outside the page: the whole height of the page takes the application (rule 3).
    function update() {
      const z = zone.getBoundingClientRect();
      const inside = drag.x > z.left && drag.x < z.right && drag.y > z.top && drag.y < z.bottom;
      const place = !inside ? null : rowsList ? placeAt(drag.layout, drag.y + window.scrollY, -1) : 0;
      if (place === drag.place) {
        return;
      }
      drag.place = place;
      if (rowsList) {
        part(drag.layout, place ?? drag.layout.boxes.length, -1, drag.layout.pitch);
        list.style.paddingBottom = place === null ? "" : `${drag.layout.pitch}px`;
        drag.numbers.forEach((n, i) => { n.textContent = String(i + 1 + (place !== null && i >= place ? 1 : 0)); });
      } else {
        list.classList.toggle("over", place !== null);
      }
      // Its number and the moment it starts: those of the row it pushes down, or the end of the loop.
      const at = place ?? 0;
      drag.box.querySelector(".content-pos").textContent = String(at + 1);
      const rows = rowsList ? rowsOf(list) : [];
      const starts = at < rows.length ? Number(rows[at].dataset.starts) : Number(list.dataset.loop || 0);
      const label = drag.box.querySelector("[data-starts]");
      label.textContent = starts > 0 ? template.dataset.startsLabel.replace("{0}", clock(starts)) : "";
    }

    function place() {
      const over = drag.place !== null;
      drag.box.classList.toggle("is-row", over);
      drag.box.style.width = `${over ? drag.width : drag.tileWidth}px`;
      const x = over ? drag.left : drag.x - drag.dx;
      const y = over ? drag.y - (drag.layout?.pitch ?? 84) / 2 : drag.y - drag.dy;
      drag.box.style.transform = `translate(${x}px, ${y}px) rotate(1.5deg)`;
    }

    function tick() {
      if (!drag?.started) return;
      const before = window.scrollY;
      autoScroll(drag.y);
      if (window.scrollY !== before) {
        update();
        place();
      }
      drag.frame = requestAnimationFrame(tick);
    }

    function stop() {
      window.removeEventListener("pointermove", onMove);
      window.removeEventListener("pointerup", onUp);
      window.removeEventListener("pointercancel", onCancel);
      window.removeEventListener("keydown", onKey);
      cancelAnimationFrame(drag.frame);
      document.body.classList.remove("dragging-app");
    }

    function cleanup(d) {
      d.box?.remove();
      d.item.classList.remove("dragging");
      d.numbers.forEach((n, i) => { n.textContent = String(i + 1); });
      list.classList.remove("over");
      settle(list);
    }

    function onMove(event) {
      drag.x = event.clientX;
      drag.y = event.clientY;
      if (!drag.started) {
        if (Math.hypot(drag.x - drag.x0, drag.y - drag.y0) < 5) return;
        begin();
      }
      event.preventDefault();
      update();
      place();
    }

    function onUp() {
      const d = drag;
      stop();
      drag = null;
      if (!d.started) return;
      // A click after a drag must not add the application at the end as well.
      const swallow = (e) => { e.preventDefault(); e.stopPropagation(); };
      window.addEventListener("click", swallow, { capture: true, once: true });
      setTimeout(() => window.removeEventListener("click", swallow, { capture: true }), 0);
      if (d.place === null) {
        d.box.classList.add("fade");
        setTimeout(() => cleanup(d), 220);
        return;
      }
      // Glides into its place, then the add window opens for that place.
      const top = d.layout && d.layout.boxes.length
        ? d.layout.boxes[0].top - window.scrollY + d.place * d.layout.pitch
        : list.getBoundingClientRect().top;
      d.box.classList.add("land");
      d.box.style.transform = `translate(${d.left}px, ${top}px)`;
      const url = d.item.dataset.addUrl;
      const rows = rowsList ? d.layout.boxes.length : 0;
      const go = d.place < rows ? `${url}${url.includes("?") ? "&" : "?"}at=${d.place + 1}` : url;
      setTimeout(() => { window.location.href = go; }, reduced() ? 0 : 260);
    }

    function onCancel() {
      const d = drag;
      stop();
      drag = null;
      if (d.started) cleanup(d);
    }

    function onKey(event) {
      if (event.key === "Escape") onCancel();
    }

    document.querySelectorAll(".app-item[data-add-url]").forEach((item) => {
      item.addEventListener("dragstart", (event) => event.preventDefault());
      item.addEventListener("pointerdown", (event) => {
        if (drag || event.button !== 0 || event.target.closest("a, button")) return;
        // On a phone the column is under the list: a finger scrolls it, + adds (listes.md, phone deviation).
        if (event.pointerType !== "mouse" && window.matchMedia("(max-width: 960px)").matches) return;
        event.preventDefault();
        const box = item.getBoundingClientRect();
        drag = {
          item, started: false, place: undefined, frame: 0, numbers: [],
          x0: event.clientX, y0: event.clientY, x: event.clientX, y: event.clientY,
          dx: Math.min(60, event.clientX - box.left), dy: Math.min(30, event.clientY - box.top),
        };
        window.addEventListener("pointermove", onMove);
        window.addEventListener("pointerup", onUp);
        window.addEventListener("pointercancel", onCancel);
        window.addEventListener("keydown", onKey);
      });
    });
  }

  // Filter of the applications column.
  document.querySelectorAll("[data-app-filter]").forEach((input) => {
    input.addEventListener("input", () => {
      const text = input.value.trim().toLocaleLowerCase();
      document.querySelectorAll(".app-item, .cat-tile").forEach((item) => {
        item.hidden = text !== "" && !item.textContent.toLocaleLowerCase().includes(text);
      });
      document.querySelectorAll(".cat-group").forEach((group) => {
        group.hidden = !group.querySelector(".cat-tile:not([hidden])");
      });
      // The Store: the featured application steps aside while searching, and a search without result offers the widgets.
      document.querySelectorAll(".store-feature").forEach((feature) => { feature.hidden = text !== ""; });
      document.querySelectorAll("[data-store-empty]").forEach((empty) => {
        empty.hidden = !!document.querySelector(".cat-tile:not([hidden])");
      });
    });
  });

  // Add window: one choice; the foot names it, a double click adds it at once (applications.md, rule 2).
  const picker = document.querySelector("[data-picker]");
  if (picker) {
    const chosenText = document.querySelector("[data-picker-chosen]");
    const radios = Array.from(picker.querySelectorAll(".tile input[type=radio]"));
    const boxes = Array.from(picker.querySelectorAll("input[type=checkbox]"));
    const clock = (seconds) => `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, "0")}`;
    const posted = boxes[0]?.name;
    // Several media (slideshows) or files of Google Drive: the order of the clicks is the order posted, and numbers the tiles (applications.md, rule 34).
    const order = [];
    const renderMany = () => {
      picker.querySelectorAll("input[data-order]").forEach((input) => input.remove());
      order.forEach((box, index) => {
        box.closest(".tile").querySelector(".check").dataset.n = String(index + 1);
        const hidden = document.createElement("input");
        hidden.type = "hidden";
        hidden.name = posted;
        hidden.value = box.value;
        hidden.dataset.order = "";
        picker.append(hidden);
      });
      boxes.forEach((box) => {
        box.removeAttribute("name");
        if (!box.checked) delete box.closest(".tile").querySelector(".check").dataset.n;
      });
      if (!order.length) {
        chosenText.textContent = chosenText.dataset.none;
        return;
      }
      const seconds = order.reduce((sum, box) => sum + Number(box.closest(".tile").dataset.seconds), 0);
      const each = Number(chosenText.dataset.each);
      const total = seconds > 0 ? seconds : order.length * each;
      chosenText.textContent = chosenText.dataset.format.replace("{0}", order.length).replace("{1}", seconds > 0 ? clock(total) : each).replace("{2}", clock(total));
    };
    boxes.forEach((box) => {
      if (box.checked) order.push(box);
      box.addEventListener("change", () => {
        const at = order.indexOf(box);
        if (box.checked && at < 0) order.push(box);
        if (!box.checked && at >= 0) order.splice(at, 1);
        renderMany();
      });
    });
    const render = () => {
      const chosen = radios.find((radio) => radio.checked);
      chosenText.textContent = chosen ? chosen.closest(".tile").dataset.name : chosenText.dataset.none;
    };
    radios.forEach((radio) => {
      radio.addEventListener("change", render);
      radio.closest(".tile").addEventListener("dblclick", () => {
        radio.checked = true;
        // A Canva design waits for its « Type de contenu » (applications.md, rule 99).
        if (picker.matches("[data-canva-picker]") && !document.querySelector("input[name=Mode]:checked")) return;
        picker.requestSubmit();
      });
    });
    // A video over the offer is not sent (medias.md, rule 10 bis): the window says why and what the person may do.
    document.querySelector("[data-picker-import]")?.addEventListener("change", async ({ target }) => {
      if (!target.files.length) return;
      const refused = (await window.linkiviImport.check(target.files)).find((c) => c.refusal !== null);
      const note = refused ? await window.linkiviImport.note(refused) : null;
      if (!note) {
        target.form.submit();
        return;
      }
      const box = document.querySelector("[data-picker-refused]");
      box.querySelector("span").textContent = `${note.text} `;
      const link = box.querySelector("a");
      link.hidden = !note.link;
      link.textContent = note.linkText ?? "";
      if (note.link) link.href = note.link;
      box.hidden = false;
      target.value = "";
    });
    if (boxes.length) renderMany();
    else render();
  }
}

// The duration of an image changed in its row is saved once the clicks stop, or when the field is left (listes.md, rule 2).
{
  document.querySelectorAll(".content-time .stepper").forEach((stepper) => {
    const input = stepper.querySelector("input");
    const form = input.form;
    const save = form?.querySelector("[data-save-duration]");
    if (!save) return;
    const saved = input.value;
    let wait = 0;
    const send = () => {
      window.clearTimeout(wait);
      if (input.value.trim() !== saved) form.requestSubmit(save);
    };
    input.addEventListener("input", () => {
      window.clearTimeout(wait);
      wait = window.setTimeout(send, 900);
    });
    input.addEventListener("blur", send);
  });
}
