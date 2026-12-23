// Comportements de l'interface (charte « Corporate 2 »). Les pages marchent sans script ; il ajoute le confort.

// Character counters: an input with data-counter="id" updates the element with that id ("7 / 60").
// Text typed before this script ran is counted at start.
// In a block: the import of media.js may write the answered page into this one, which runs the scripts again.
{
  function updateCounter(input) {
    const counter = input.dataset && input.dataset.counter && document.getElementById(input.dataset.counter);
    if (counter) {
      counter.textContent = `${input.value.length} / ${input.maxLength}`;
    }
  }
  document.addEventListener("input", (event) => updateCounter(event.target));
  document.querySelectorAll("[data-counter]").forEach(updateCounter);

  // Menus (details): one open at a time, closed by a click outside or Escape.
  document.addEventListener("click", (event) => {
    document.querySelectorAll("details.dropdown[open], details.row-menu[open]").forEach((menu) => {
      if (!menu.contains(event.target)) menu.open = false;
    });
  });
  // Submenus (Apparence, Langue): opening one closes the others of the same menu.
  document.addEventListener("toggle", (event) => {
    const submenu = event.target;
    if (!submenu.matches?.("details.submenu") || !submenu.open) return;
    submenu.parentElement.querySelectorAll(":scope > details.submenu[open]").forEach((other) => {
      if (other !== submenu) other.open = false;
    });
  }, true);
  document.addEventListener("keydown", (event) => {
    if (event.key !== "Escape") return;
    document.querySelectorAll("details.dropdown[open], details.row-menu[open]").forEach((menu) => {
      menu.open = false;
      menu.querySelector("summary")?.focus();
    });
  });

  // Numeric field − value + (Linkivi.Ui/Stepper.razor). « duration » shows m:ss and accepts « 1:30 » or « 90 ».
  const durationOf = (text) => {
    const parts = String(text).trim().split(":");
    if (parts.length > 2 || parts.some((p) => !/^\d{1,5}$/.test(p))) return null;
    const numbers = parts.map(Number);
    if (numbers.length === 2 && numbers[1] > 59) return null;
    return numbers.length === 1 ? numbers[0] : numbers[0] * 60 + numbers[1];
  };
  const clock = (seconds) => `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, "0")}`;

  function setUpStepper(stepper) {
    const input = stepper.querySelector("input");
    const [minus, plus] = stepper.querySelectorAll("button");
    const duration = stepper.dataset.kind === "duration";
    const min = Number(stepper.dataset.min), max = Number(stepper.dataset.max), step = Number(stepper.dataset.step) || 1;
    const read = () => (duration ? durationOf(input.value) : /^\d+$/.test(input.value.trim()) ? Number(input.value) : null);
    const refresh = () => {
      const value = read();
      minus.disabled = input.disabled || (value !== null && value <= min);
      plus.disabled = input.disabled || (value !== null && value >= max);
    };
    const bump = (direction) => {
      const value = read() ?? min;
      const next = direction > 0 ? Math.floor(value / step) * step + step : Math.ceil(value / step) * step - step;
      const clamped = Math.min(max, Math.max(min, next));
      input.value = duration ? clock(clamped) : String(clamped);
      input.dispatchEvent(new Event("input", { bubbles: true }));
      refresh();
    };
    [minus, plus].forEach((button) => {
      button.hidden = false;
      let wait, repeat;
      const stop = () => { clearTimeout(wait); clearInterval(repeat); };
      button.addEventListener("pointerdown", (event) => {
        if (button.disabled || event.button !== 0) return;
        event.preventDefault();
        input.focus();
        bump(Number(button.dataset.dir));
        wait = setTimeout(() => { repeat = setInterval(() => bump(Number(button.dataset.dir)), 80); }, 400);
      });
      ["pointerup", "pointerleave", "pointercancel"].forEach((name) => button.addEventListener(name, stop));
      button.addEventListener("click", (event) => { if (event.detail === 0) bump(Number(button.dataset.dir)); });
    });
    input.addEventListener("keydown", (event) => {
      if (event.key === "ArrowUp" || event.key === "ArrowDown") {
        event.preventDefault();
        bump(event.key === "ArrowUp" ? 1 : -1);
      }
    });
    input.addEventListener("wheel", (event) => {
      if (document.activeElement !== input) return;
      event.preventDefault();
      bump(event.deltaY < 0 ? 1 : -1);
    }, { passive: false });
    input.addEventListener("input", refresh);
    input.addEventListener("change", () => {
      const value = read();
      if (duration && value !== null) input.value = clock(value);
      refresh();
    });
    refresh();
  }

  // The picture of a choice (interface.md, rule 13): a thumbnail (data-thumb), a composition drawn by the composer (data-thumb-page),
  // or a scene drawn small with the picture of each part (data-thumb-weights, data-thumb-parts); an empty frame otherwise, dashed for « nothing chosen ».
  const thumbOf = (option) => {
    const thumb = document.createElement("span");
    thumb.className = "select-thumb" + (option.value === "" ? " is-none" : "");
    const picture = (src) => {
      const image = document.createElement("img");
      image.src = src;
      image.alt = "";
      image.loading = "lazy";
      return image;
    };
    if (option.dataset.thumb) {
      thumb.appendChild(picture(option.dataset.thumb));
    } else if (option.dataset.thumbPage) {
      const page = document.createElement("span");
      page.className = "select-thumb-page";
      page.dataset.composition = option.dataset.thumbPage;
      page.dataset.still = "true";
      thumb.appendChild(page);
    } else if (option.dataset.thumbWeights) {
      const parts = (option.dataset.thumbParts || "").split(" ");
      const scene = document.createElement("span");
      scene.className = "select-thumb-scene" + (option.dataset.thumbPortrait ? " is-portrait" : "");
      option.dataset.thumbWeights.split(",").forEach((weight, index) => {
        const part = document.createElement("i");
        part.style.flex = weight;
        if (parts[index] && parts[index] !== "-") part.appendChild(picture(parts[index]));
        scene.appendChild(part);
      });
      thumb.appendChild(scene);
    }
    return thumb;
  };
  const drawPages = () => document.dispatchEvent(new Event("linkivi:drawings"));

  // Drop-down list drawn by Linkivi: the browser's own list stays in the page, hidden, and keeps the value posted.
  // A long list (more than 10 choices) gets a filter field on top.
  let selectCount = 0;
  function setUpSelect(select) {
    const id = `select-${++selectCount}`;
    const wrapper = document.createElement("div");
    wrapper.className = "select";
    select.parentNode.insertBefore(wrapper, select);
    wrapper.appendChild(select);
    select.classList.add("select-native");
    select.tabIndex = -1;
    select.setAttribute("aria-hidden", "true");

    const button = document.createElement("button");
    button.type = "button";
    const rich = select.classList.contains("select-rich");
    button.className = "select-button" + (select.classList.contains("compact") ? " compact" : "") + (rich ? " rich" : "");
    button.setAttribute("role", "combobox");
    button.setAttribute("aria-haspopup", "listbox");
    button.setAttribute("aria-expanded", "false");
    button.setAttribute("aria-controls", `${id}-list`);
    const fieldLabel = select.id ? document.querySelector(`label[for="${select.id}"]`) : null;
    const name = (select.getAttribute("aria-label") || fieldLabel?.textContent || "").trim();
    if (fieldLabel) {
      fieldLabel.id ||= `${id}-label`;
      button.setAttribute("aria-labelledby", fieldLabel.id);
      fieldLabel.addEventListener("click", (event) => { event.preventDefault(); button.focus(); });
    } else if (name) {
      button.setAttribute("aria-label", name);
    }
    if (select.getAttribute("aria-describedby")) button.setAttribute("aria-describedby", select.getAttribute("aria-describedby"));
    const shown = document.createElement("span");
    button.appendChild(shown);
    wrapper.insertBefore(button, select);

    const pop = document.createElement("div");
    pop.className = "select-list" + (rich ? " is-rich" : "");
    pop.hidden = true;
    const filter = select.options.length >= 8 ? document.createElement("input") : null;
    if (filter) {
      filter.type = "search";
      filter.className = "select-filter";
      filter.autocomplete = "off";
      filter.setAttribute("aria-label", name);
      filter.setAttribute("aria-controls", `${id}-list`);
      pop.appendChild(filter);
    }
    // A chooser with tabs (select-tabs): one tab per optgroup, such as Listes and Scènes (scenes.md, rule 10).
    const groups = select.classList.contains("select-tabs") ? Array.from(select.querySelectorAll("optgroup")) : [];
    let tab = 0;
    const tabBar = groups.length > 1 ? document.createElement("div") : null;
    if (tabBar) {
      tabBar.className = "select-tabs-bar";
      tabBar.setAttribute("role", "tablist");
      groups.forEach((group, index) => {
        const button = document.createElement("button");
        button.type = "button";
        button.setAttribute("role", "tab");
        button.textContent = group.label;
        button.addEventListener("pointerdown", (event) => event.preventDefault());
        button.addEventListener("click", () => { tab = index; render(); highlight(0); });
        tabBar.appendChild(button);
      });
      pop.appendChild(tabBar);
    }
    const inTab = (option) => !tabBar || option.parentElement === groups[tab];
    const list = document.createElement("ul");
    list.id = `${id}-list`;
    list.setAttribute("role", "listbox");
    if (name) list.setAttribute("aria-label", name);
    pop.appendChild(list);
    wrapper.appendChild(pop);

    // A rich list (select-rich) shows each choice with its picture (data-thumb) and a second line (data-hint).
    const label = (option, inList) => {
      if (!rich && inList && tabBar && option.dataset.hint) {
        const text = document.createElement("span");
        text.className = "select-item-text";
        const title = document.createElement("span");
        title.textContent = option.textContent;
        const hint = document.createElement("small");
        hint.textContent = option.dataset.hint;
        text.append(title, hint);
        return [text];
      }
      if (!rich) {
        const text = document.createElement("span");
        text.textContent = option.textContent;
        return [text];
      }
      const thumb = thumbOf(option);
      const text = document.createElement("span");
      text.className = "select-text";
      const title = document.createElement("b");
      title.textContent = option.textContent;
      text.appendChild(title);
      if (option.dataset.hint) {
        const hint = document.createElement("small");
        hint.textContent = option.dataset.hint;
        text.appendChild(hint);
      }
      return [thumb, text];
    };
    let active = -1;
    const keyTarget = () => filter ?? button;
    const visible = () => Array.from(list.children).filter((item) => !item.hidden && item.dataset.index);
    // Choices in folders (data-folder, interface.md, rule 28): a grey title before each folder, hidden when none of its choices is shown.
    const folderTitles = () => {
      let title = null, any = false;
      const end = () => { if (title) title.hidden = !any; };
      Array.from(list.children).forEach((item) => {
        if (!item.dataset.index) { end(); title = item; any = false; } else if (!item.hidden) any = true;
      });
      end();
    };
    const sync = () => {
      const chosen = select.options[select.selectedIndex];
      shown.replaceChildren(...(chosen ? label(chosen) : []));
      button.title = chosen?.textContent.trim() ?? "";
      if (rich) drawPages();
      button.disabled = select.disabled;
    };
    const render = () => {
      let folder = "";
      list.replaceChildren(...Array.from(select.options).flatMap((option, index) => {
        const head = [];
        if ((option.dataset.folder ?? "") !== folder) {
          folder = option.dataset.folder ?? "";
          const title = document.createElement("li");
          title.className = "select-folder";
          title.setAttribute("role", "presentation");
          title.textContent = folder;
          head.push(title);
        }
        const item = document.createElement("li");
        item.id = `${id}-${index}`;
        item.dataset.index = String(index);
        item.setAttribute("role", "option");
        item.setAttribute("aria-selected", String(option.selected));
        if (option.lang) item.lang = option.lang;
        item.replaceChildren(...label(option, true));
        item.title = option.textContent.trim();
        if (rich) item.setAttribute("aria-label", option.textContent);
        item.hidden = !inTab(option);
        if (option.disabled) { item.classList.add("is-disabled"); item.setAttribute("aria-disabled", "true"); }
        item.addEventListener("pointerdown", (event) => event.preventDefault());
        item.addEventListener("click", () => { if (!option.disabled) choose(index); });
        return [...head, item];
      }));
      folderTitles();
      tabBar?.querySelectorAll("button").forEach((button, index) => button.setAttribute("aria-selected", String(index === tab)));
      if (rich) drawPages();
    };
    const highlight = (position) => {
      const items = visible();
      list.querySelectorAll(".active").forEach((item) => item.classList.remove("active"));
      if (!items.length) { active = -1; keyTarget().removeAttribute("aria-activedescendant"); return; }
      active = Math.max(0, Math.min(items.length - 1, position));
      items[active].classList.add("active");
      keyTarget().setAttribute("aria-activedescendant", items[active].id);
      items[active].scrollIntoView({ block: "nearest" });
    };
    // Inside a box that clips, such as a preview, the list opens upwards when there is more room there, and never goes past its edges.
    const fit = () => {
      pop.classList.remove("is-up");
      pop.style.maxHeight = "";
      let clip = wrapper.parentElement;
      while (clip && clip !== document.body && getComputedStyle(clip).overflow === "visible") clip = clip.parentElement;
      const box = (clip && clip !== document.body ? clip : document.documentElement).getBoundingClientRect();
      const at = button.getBoundingClientRect();
      const below = Math.min(box.bottom, window.innerHeight) - at.bottom - 12;
      const above = at.top - Math.max(box.top, 0) - 12;
      const up = below < Math.min(pop.scrollHeight, 280) && above > below;
      pop.classList.toggle("is-up", up);
      pop.style.maxHeight = `${Math.max(120, Math.min(280, up ? above : below))}px`;
      // Never past the sides either: a wide list (select-rich) moves back inside.
      pop.style.translate = "";
      pop.style.maxWidth = `${Math.max(200, Math.min(box.right, window.innerWidth) - Math.max(box.left, 0) - 16)}px`;
      const sides = pop.getBoundingClientRect();
      const right = Math.min(box.right, window.innerWidth) - 8, left = Math.max(box.left, 0) + 8;
      const shift = sides.right > right ? right - sides.right : sides.left < left ? left - sides.left : 0;
      if (shift) pop.style.translate = `${Math.round(Math.max(shift, left - sides.left))}px 0`;
    };
    const open = () => {
      if (select.disabled) return;
      if (tabBar) tab = Math.max(0, groups.indexOf(select.options[select.selectedIndex]?.parentElement));
      render();
      pop.hidden = false;
      fit();
      button.setAttribute("aria-expanded", "true");
      if (filter) { filter.value = ""; filter.focus(); }
      highlight(visible().findIndex((item) => item.dataset.index === String(select.selectedIndex)));
    };
    const close = (focusButton) => {
      pop.hidden = true;
      button.setAttribute("aria-expanded", "false");
      keyTarget().removeAttribute("aria-activedescendant");
      if (focusButton) button.focus();
    };
    const choose = (index) => {
      if (index >= 0 && index !== select.selectedIndex) {
        select.selectedIndex = index;
        select.dispatchEvent(new Event("input", { bubbles: true }));
        select.dispatchEvent(new Event("change", { bubbles: true }));
      }
      sync();
      close(true);
    };
    const chooseActive = () => { const item = visible()[active]; if (item && !select.options[Number(item.dataset.index)].disabled) choose(Number(item.dataset.index)); };

    let typed = "", typedAt = 0;
    const onKey = (event) => {
      const isOpen = !pop.hidden;
      if (event.key === "ArrowDown" || event.key === "ArrowUp") {
        event.preventDefault();
        if (!isOpen) open(); else highlight(active + (event.key === "ArrowDown" ? 1 : -1));
      } else if ((event.key === "Home" || event.key === "End") && isOpen && !filter) {
        event.preventDefault();
        highlight(event.key === "Home" ? 0 : visible().length - 1);
      } else if (event.key === "Enter" || (event.key === " " && !filter)) {
        if (isOpen) { event.preventDefault(); chooseActive(); }
      } else if (event.key === "Escape") {
        if (isOpen) { event.preventDefault(); event.stopPropagation(); close(true); }
      } else if (event.key === "Tab") {
        if (isOpen) close(false);
      } else if (!filter && event.key.length === 1) {
        const now = Date.now();
        typed = now - typedAt > 700 ? event.key.toLowerCase() : typed + event.key.toLowerCase();
        typedAt = now;
        if (!isOpen) open();
        const found = visible().findIndex((item) => item.textContent.trim().toLowerCase().startsWith(typed));
        if (found >= 0) highlight(found);
      }
    };
    button.addEventListener("click", () => (pop.hidden ? open() : close(true)));
    button.addEventListener("keydown", onKey);
    if (filter) {
      filter.addEventListener("keydown", onKey);
      filter.addEventListener("input", () => {
        const words = filter.value.trim().toLowerCase();
        Array.from(list.children).forEach((item) => {
          if (!item.dataset.index) return;
          item.hidden = !inTab(select.options[Number(item.dataset.index)]) || (words !== "" && !item.textContent.toLowerCase().includes(words));
        });
        folderTitles();
        highlight(0);
      });
    }
    document.addEventListener("click", (event) => { if (!wrapper.contains(event.target)) close(false); });
    select.addEventListener("change", sync);
    sync();
  }

  // File picker: a Linkivi button, the names of the chosen files, and dropping files on the zone.
  function setUpFileDrop(zone) {
    const input = zone.querySelector("input[type=file]");
    const names = zone.querySelector(".file-names");
    const show = () => {
      if (names) names.textContent = Array.from(input.files).map((f) => f.name).join(", ");
    };
    input.addEventListener("change", show);
    ["dragenter", "dragover"].forEach((name) => zone.addEventListener(name, (event) => { event.preventDefault(); zone.classList.add("over"); }));
    ["dragleave", "drop"].forEach((name) => zone.addEventListener(name, () => zone.classList.remove("over")));
    zone.addEventListener("drop", (event) => {
      event.preventDefault();
      if (event.dataTransfer?.files.length) {
        input.files = event.dataTransfer.files;
        input.dispatchEvent(new Event("change", { bubbles: true }));
      }
    });
  }

  document.querySelectorAll(".stepper").forEach(setUpStepper);
  document.querySelectorAll("select").forEach(setUpSelect);
  document.querySelectorAll(".file-drop").forEach(setUpFileDrop);

  // The « Filtres » panel (interface.md, rule 7): it closes on a click outside or Escape, and stays open after a choice,
  // which loads the page again with the choice applied.
  const filterMenu = document.querySelector("[data-filter-menu]");
  if (filterMenu) {
    const key = "linkivi-filters-open";
    try {
      if (sessionStorage.getItem(key) === location.pathname) filterMenu.open = true;
      sessionStorage.removeItem(key);
    } catch {}
    filterMenu.querySelector(".filter-pop").addEventListener("click", (event) => {
      if (!event.target.closest("a.chip")) return;
      try { sessionStorage.setItem(key, location.pathname); } catch {}
    });
    document.addEventListener("click", (event) => {
      if (filterMenu.open && !filterMenu.contains(event.target)) filterMenu.open = false;
    });
    document.addEventListener("keydown", (event) => {
      if (event.key === "Escape" && filterMenu.open) {
        filterMenu.open = false;
        filterMenu.querySelector("summary").focus();
      }
    });
  }

  // Messages of a page (« L'écran a été enregistré. ») pop up at the top and leave by themselves: 5 s, 8 s for an
  // error, paused while hovered or focused. A message with a button stays until it is closed. Without script they stay in the page.
  const toasts = document.querySelector(".toasts[data-close-label]");
  function popUp(alert) {
    if (!alert.firstElementChild || alert.childNodes.length > 1) {
      const text = document.createElement("span");
      text.append(...alert.childNodes);
      alert.append(text);
    }
    const close = document.createElement("button");
    close.type = "button";
    close.className = "toast-close";
    close.setAttribute("aria-label", toasts.dataset.closeLabel);
    alert.append(close);
    toasts.append(alert);
    const leave = () => {
      alert.classList.add("leaving");
      window.setTimeout(() => alert.remove(), 300);
    };
    close.addEventListener("click", leave);
    if (alert.querySelector("a, button:not(.toast-close)")) return;
    alert.dataset.passing = "";
    let left = alert.classList.contains("alert-error") ? 8000 : 5000;
    let timer = 0;
    let started = 0;
    const run = () => { started = Date.now(); timer = window.setTimeout(leave, left); };
    const pause = () => { window.clearTimeout(timer); left -= Date.now() - started; };
    alert.addEventListener("mouseenter", pause);
    alert.addEventListener("mouseleave", run);
    alert.addEventListener("focusin", pause);
    alert.addEventListener("focusout", run);
    run();
  }
  if (toasts) {
    const shown = document.querySelectorAll(".page-full > .alert, .page > .alert");
    shown.forEach(popUp);
    // A message is said once: the page reloaded later (a video converted…) does not show it again.
    const address = new URL(window.location.href);
    const said = ["done", "saved"].filter((name) => address.searchParams.has(name));
    if (shown.length && said.length) {
      said.forEach((name) => address.searchParams.delete(name));
      history.replaceState(history.state, "", address);
    }
  }
}
