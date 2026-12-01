"use strict";
// Page of a playlist (spec listes.md, rules 3 and 4): drag the handle to reorder, drag an application
// into the list, and the add window that numbers the images in the order of the clicks.
// In a block: the import of media.js may write the answered page into this one, which runs the scripts again.
{
  const list = document.querySelector("[data-drop-list]");

  // A line that shows where a row or an application will land, with an optional label.
  const dropLine = document.createElement("li");
  dropLine.className = "drop-line";
  dropLine.setAttribute("aria-hidden", "true");

  function rowsOf(container) {
    return Array.from(container.querySelectorAll(":scope > .content-row"));
  }

  // The index, among the rows other than `moving`, before which a point at `y` falls.
  function indexAt(container, y, moving) {
    const rows = rowsOf(container).filter((row) => row !== moving);
    const index = rows.findIndex((row) => {
      const box = row.getBoundingClientRect();
      return y < box.top + box.height / 2;
    });
    return index < 0 ? rows.length : index;
  }

  function showLine(container, index, moving, label) {
    const rows = rowsOf(container).filter((row) => row !== moving);
    dropLine.innerHTML = label ? `<span class="drop-label">${label}</span>` : "";
    container.insertBefore(dropLine, rows[index] || null);
  }

  function hideLine() {
    dropLine.remove();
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
      const top = event.clientY;
      row.classList.add("lifted");
      const move = (e) => {
        row.style.transform = `translateY(${e.clientY - top}px)`;
        showLine(list, indexAt(list, e.clientY, row), row);
      };
      const end = (e) => {
        grip.removeEventListener("pointermove", move);
        grip.removeEventListener("pointerup", end);
        grip.removeEventListener("pointercancel", end);
        row.classList.remove("lifted");
        row.style.transform = "";
        hideLine();
        const target = indexAt(list, e.clientY, row);
        if (e.type === "pointerup" && target !== start) submitMove(row, target);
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
      hideLine();
      list?.classList.remove("over");
    });
  });

  if (list && list.dataset.dropList === "true") {
    const rowsList = list.tagName === "UL";
    list.addEventListener("dragover", (event) => {
      if (!draggedApp) return;
      event.preventDefault();
      event.dataTransfer.dropEffect = "copy";
      if (rowsList) {
        const index = indexAt(list, event.clientY, null);
        showLine(list, index, null, list.dataset.insertLabel.replace("{0}", String(index + 1)));
      } else {
        list.classList.add("over");
      }
    });
    list.addEventListener("dragleave", (event) => {
      if (!list.contains(event.relatedTarget)) {
        hideLine();
        list.classList.remove("over");
      }
    });
    list.addEventListener("drop", (event) => {
      if (!draggedApp) return;
      event.preventDefault();
      const url = draggedApp.dataset.addUrl;
      const rows = rowsList ? rowsOf(list).length : 0;
      const index = rowsList ? indexAt(list, event.clientY, null) : rows;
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
