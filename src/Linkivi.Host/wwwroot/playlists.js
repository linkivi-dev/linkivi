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
    const appPlace = (event) => placeAt(appLayout, event.clientY + window.scrollY, -1);
    list.addEventListener("dragover", (event) => {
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
    // Leaving a row that slides away is not leaving the list: only a pointer outside the list's box is.
    list.addEventListener("dragleave", (event) => {
      const box = list.getBoundingClientRect();
      const inside = event.clientX > box.left && event.clientX < box.right && event.clientY > box.top && event.clientY < box.bottom;
      if (!inside) leave();
    });
    list.addEventListener("drop", (event) => {
      if (!draggedApp) return;
      event.preventDefault();
      const url = draggedApp.dataset.addUrl;
      const rows = rowsList ? rowsOf(list).length : 0;
      const index = rowsList && appLayout ? appPlace(event) : rows;
      window.location.href = index < rows ? `${url}&at=${index + 1}` : url;
    });
  }

  // Filter of the applications column.
  document.querySelectorAll("[data-app-filter]").forEach((input) => {
    input.addEventListener("input", () => {
      const text = input.value.trim().toLocaleLowerCase();
      document.querySelectorAll(".app-item").forEach((item) => {
        item.hidden = text !== "" && !item.textContent.toLocaleLowerCase().includes(text);
      });
    });
  });

  // Add window: the images are numbered in the order of the clicks; that order is what is added.
  const picker = document.querySelector("[data-picker]");
  if (picker) {
    const orderInput = picker.querySelector("[data-picker-order]");
    const keepInput = document.querySelector("[data-picker-keep]");
    const chosenText = document.querySelector("[data-picker-chosen]");
    const addButton = document.querySelector("[data-picker-add]");
    const clearButton = document.querySelector("[data-picker-clear]");
    const boxes = Array.from(picker.querySelectorAll("input[name=MediaIds]"));
    let order = orderInput.value ? orderInput.value.split(",") : [];

    const plural = (element, count, none) => {
      if (count === 0) return none;
      return count === 1 ? element.dataset.one : element.dataset.many.replace("{0}", String(count));
    };
    const render = () => {
      boxes.forEach((box) => {
        const rank = order.indexOf(box.value) + 1;
        box.closest(".tile").querySelector(".order").textContent = rank > 0 ? String(rank) : "";
      });
      orderInput.value = order.join(",");
      if (keepInput) keepInput.value = order.join(",");
      chosenText.textContent = plural(chosenText, order.length, chosenText.dataset.none);
      addButton.textContent = plural(addButton, order.length, addButton.dataset.label);
      clearButton.hidden = order.length === 0;
    };
    boxes.forEach((box) => {
      box.addEventListener("change", () => {
        order = order.filter((id) => id !== box.value);
        if (box.checked) order.push(box.value);
        render();
      });
    });
    clearButton.addEventListener("click", () => {
      order = [];
      boxes.forEach((box) => { box.checked = false; });
      render();
    });
    document.querySelector("[data-picker-import]")?.addEventListener("change", (event) => {
      if (event.target.files.length) event.target.form.submit();
    });
    render();
  }
}
