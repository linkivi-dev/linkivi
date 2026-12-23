// Images and videos of Immich, Google Drive and Canva in the base applications (applications.md, rules 131 to 137).

// The add window: each tab is a page of its own, so what is ticked is kept in this browser tab from one to the next, drawn in the foot, and posted
// in the order of the clicks. Without script, the tiles of the tab open are posted.
{
  const picker = document.querySelector("[data-picker][data-sources]");
  if (picker) {
    const key = `linkivi-picker:${picker.dataset.sources}`;
    const several = picker.dataset.multiple === "true";
    const video = picker.dataset.video === "true";
    const inputs = [...picker.querySelectorAll(".tile input[name=MediaId]")];
    const chosenText = document.querySelector("[data-picker-chosen]");
    const note = document.querySelector("[data-picker-note]");
    const libraryNote = note?.textContent ?? "";
    const tray = document.querySelector("[data-picker-tray]");
    const pager = document.querySelector("[data-picker-page]");
    const thumb = document.querySelector("[data-picker-thumb]");
    const clock = (seconds) => `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, "0")}`;
    const tabOf = (source) => document.querySelector(`[data-picker-tab="${source || "library"}"]`);

    const read = () => {
      try {
        return JSON.parse(sessionStorage.getItem(key)) ?? [];
      } catch {
        return [];
      }
    };
    const itemOf = (input) => {
      const tile = input.closest(".tile");
      return {
        value: input.value,
        source: tile.dataset.source ?? "",
        name: tile.dataset.name,
        thumb: tile.dataset.thumb ?? tile.querySelector("img")?.getAttribute("src") ?? "",
        seconds: Number(tile.dataset.seconds ?? 0),
        pages: Number(tile.dataset.pages ?? 1),
        page: Number(tile.dataset.page ?? 1),
      };
    };

    let items = picker.dataset.fresh ? [] : read();
    const add = (input) => {
      if (!several) items = [itemOf(input)];
      else if (!items.some((item) => item.value === input.value)) items.push(itemOf(input));
    };
    if (picker.dataset.take) inputs.filter((input) => input.checked).forEach(add);

    const hidden = (name, value) => {
      const field = Object.assign(document.createElement("input"), { type: "hidden", name, value });
      field.dataset.order = "";
      picker.append(field);
    };

    const drawTray = () => {
      if (!tray) return;
      tray.hidden = !items.length;
      tray.replaceChildren(...items.map((item, index) => {
        const li = document.createElement("li");
        li.title = item.name;
        if (item.thumb) li.append(Object.assign(new Image(), { src: item.thumb, alt: item.name, referrerPolicy: "no-referrer" }));
        li.append(Object.assign(document.createElement("span"), { className: "n", textContent: String(index + 1) }));
        const logo = item.source && document.querySelector(`[data-picker-logos] [data-logo="${item.source}"] .source-logo`);
        if (logo) li.append(logo.cloneNode(true));
        if (item.pages > 1) li.append(Object.assign(document.createElement("span"), { className: "p", textContent: tray.dataset.pages.replace("{0}", item.pages) }));
        const remove = Object.assign(document.createElement("button"), { type: "button", textContent: "×" });
        remove.setAttribute("aria-label", tray.dataset.remove.replace("{0}", item.name));
        remove.addEventListener("click", () => {
          items = items.filter((other) => other !== item);
          render();
        });
        li.append(remove);
        return li;
      }));
    };

    const drawMany = () => {
      if (!items.length) {
        chosenText.textContent = chosenText.dataset.none;
        return;
      }
      // Each page of a Canva design counts as an image (rule 133).
      const count = items.reduce((sum, item) => sum + item.pages, 0);
      const seconds = items.reduce((sum, item) => sum + item.seconds, 0);
      const each = Number(chosenText.dataset.each);
      chosenText.textContent = chosenText.dataset.format.replace("{0}", count).replace("{1}", video ? clock(seconds) : each).replace("{2}", clock(video ? seconds : count * each))
        + (video && items.some((item) => !item.seconds) ? chosenText.dataset.unknown : "");
    };

    const drawOne = () => {
      const [item] = items;
      chosenText.textContent = item?.name ?? chosenText.dataset.none;
      thumb.hidden = !item?.thumb;
      if (item?.thumb) thumb.src = item.thumb;
      const from = item?.source ? note.dataset.copied.replace("{0}", tabOf(item.source)?.dataset.name ?? "") : "";
      note.textContent = !item?.source ? libraryNote : video ? (item.seconds ? `${clock(item.seconds)} · ${from}` : `${from} ${note.dataset.unknown}`) : from;
      if (pager) {
        pager.hidden = !(item?.pages > 1);
        if (item?.pages > 1) pager.querySelector("[aria-live]").textContent = pager.dataset.label.replace("{0}", item.page).replace("{1}", item.pages);
      }
    };

    const render = () => {
      picker.querySelectorAll("input[data-order]").forEach((field) => field.remove());
      items.forEach((item) => hidden("MediaId", item.value));
      if (!several && items[0]?.pages > 1) hidden("Page", items[0].page);
      inputs.forEach((input) => {
        const at = items.findIndex((item) => item.value === input.value);
        input.checked = at >= 0;
        const check = input.closest(".tile").querySelector(".check");
        if (several && at >= 0) check.dataset.n = String(at + 1);
        else delete check.dataset.n;
      });
      document.querySelectorAll("[data-picker-tab]").forEach((tab) => {
        const count = items.filter((item) => (item.source || "library") === tab.dataset.pickerTab).length;
        const pill = tab.querySelector(".count-pill");
        pill.hidden = !several || !count;
        pill.textContent = String(count);
      });
      if (several) drawMany();
      else drawOne();
      drawTray();
      sessionStorage.setItem(key, JSON.stringify(items));
    };

    inputs.forEach((input) => {
      // The fields posted are the hidden ones, which hold the choices of the other tabs too.
      if (several) input.removeAttribute("name");
      else input.name = "tile";
      input.addEventListener("change", () => {
        if (input.checked) add(input);
        else items = items.filter((item) => item.value !== input.value);
        render();
      });
      if (!several) {
        input.closest(".tile").addEventListener("dblclick", () => {
          add(input);
          render();
          picker.requestSubmit();
        });
      }
    });
    pager?.querySelectorAll("[data-page-step]").forEach((button) => button.addEventListener("click", () => {
      const [item] = items;
      item.page = Math.min(Math.max(item.page + Number(button.dataset.pageStep), 1), item.pages);
      render();
    }));
    render();
  }
}

// The rows whose files are copied or converted follow them, and the page is shown again once they can play, unless a window is open
// or a message is still being read (rule 135).
{
  const rows = [...document.querySelectorAll("[data-picked]")];
  window.clearInterval(window.linkiviPicked);
  if (rows.length) {
    const read = async () => {
      for (const row of rows) {
        try {
          const response = await fetch(`/playlists/picked/${row.dataset.picked}`, { cache: "no-store" });
          if (!response.ok) continue;
          const { done, converting, percent } = await response.json();
          if (done) {
            if (document.querySelector(".overlay, .toasts [data-passing]")) continue;
            window.clearInterval(window.linkiviPicked);
            window.location.reload();
            return;
          }
          row.querySelector("[data-picked-progress]").value = percent;
          const text = row.querySelector("[data-picked-text]");
          if (!text.dataset.many) text.textContent = converting ? text.dataset.converting : text.dataset.copying;
        } catch {
          window.linkiviDown?.();
        }
      }
    };
    window.linkiviPicked = window.setInterval(read, 3000);
    read();
  }
}
