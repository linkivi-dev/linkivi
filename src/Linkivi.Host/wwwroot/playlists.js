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

  // Applications dragged from the column: dropped in the list, the add window opens for that place.
  let draggedApp = null;
  document.querySelectorAll(".app-item[data-add-url]").forEach((item) => {
    item.addEventListener("dragstart", (event) => {
      draggedApp = item;
      item.classList.add("dragging");
      event.dataTransfer.effectAllowed = "copy";
      event.dataTransfer.setData("text/plain", item.dataset.app);
    });
    item.addEventListener("dragend", () => {
      item.classList.remove("dragging");
      draggedApp = null;
      if (list) leave();
    });
  });

  // The rows part where the application will land; they are measured once, when it comes over the list.
  let appLayout = null;
  function leave() {
    appLayout = null;
    settle(list);
    list.classList.remove("over");
  }

  if (list && list.dataset.dropList === "true") {
    const rowsList = list.tagName === "UL";
    // The whole height of the page takes the application, not only the rows (listes.md, rule 3): above them it lands first, below them last.
    const zone = list.closest(".page-full") ?? list;
    const appPlace = (event) => placeAt(appLayout, event.clientY + window.scrollY, -1);
    zone.addEventListener("dragover", (event) => {
      if (!draggedApp) return;
      event.preventDefault();
      event.dataTransfer.dropEffect = "copy";
      if (!rowsList) {
        list.classList.add("over");
        return;
      }
      if (!appLayout) {
        appLayout = measure(list);
        list.classList.add("parting");
        list.style.paddingBottom = `${appLayout.pitch}px`;
      }
      part(appLayout, appPlace(event), -1, appLayout.pitch);
    });
    // Leaving a row that slides away is not leaving the page: only a pointer outside the page's box is.
    zone.addEventListener("dragleave", (event) => {
      const box = zone.getBoundingClientRect();
      const inside = event.clientX > box.left && event.clientX < box.right && event.clientY > box.top && event.clientY < box.bottom;
      if (!inside) leave();
    });
    zone.addEventListener("drop", (event) => {
      if (!draggedApp) return;
      event.preventDefault();
      const url = draggedApp.dataset.addUrl;
      const rows = rowsList ? rowsOf(list).length : 0;
      const index = rowsList && appLayout ? appPlace(event) : rows;
      window.location.href = index < rows ? `${url}${url.includes("?") ? "&" : "?"}at=${index + 1}` : url;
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
    // Several media (slideshows): the order of the clicks is the order posted, and numbers the tiles (applications.md, rule 34).
    const order = [];
    const renderMany = () => {
      picker.querySelectorAll("input[data-order]").forEach((input) => input.remove());
      order.forEach((box, index) => {
        box.closest(".tile").querySelector(".check").dataset.n = String(index + 1);
        const hidden = document.createElement("input");
        hidden.type = "hidden";
        hidden.name = "MediaId";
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
    document.querySelector("[data-picker-import]")?.addEventListener("change", (event) => {
      if (event.target.files.length) event.target.form.submit();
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
