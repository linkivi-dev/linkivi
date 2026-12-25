"use strict";
// Applications carried from the column into a playlist (listes.md, rule 3; maquettes/listes-glisser-fluide.html), with pointer events.
// The application follows the pointer, a little behind it; over the first 200 pixels after the column its tile fades out and the
// whole new row, drawn as the rows of the list, grows from the tile's size and slides to line up with the list. Once the row is half
// formed the rows slide to open its place. Dropped, it glides into the place and the add window opens there; dropped too early or
// outside the page, it fades away; Escape gives up. The + button flies the same row to the end of the list. Back from the add
// window, the new row keeps that look for a moment, then melts into the list.
{
  const rows = window.linkiviRows;
  const list = rows?.list;
  const template = document.querySelector("template[data-new-row]");
  const GROW = 200;
  const KEY = "linkivi.added";
  const clamp = (v, a, b) => Math.min(b, Math.max(a, v));
  const lerp = (a, b, t) => a + (b - a) * t;
  const smooth = (a, b, v) => { const t = clamp((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); };
  const clock = (s) => s < 3600 ? `${Math.floor(s / 60)}:${String(s % 60).padStart(2, "0")}`
    : `${Math.floor(s / 3600)}:${String(Math.floor(s / 60) % 60).padStart(2, "0")}:${String(s % 60).padStart(2, "0")}`;

  // Back from adding: the rows that were not there before arrive with the look of the carried row. The add window's page may be
  // written into this one by a script, so the address is not trusted: the rows remembered before the drop are.
  if (list && list.tagName === "UL") {
    let before = null;
    try {
      before = JSON.parse(sessionStorage.getItem(KEY) || "null");
    } catch {
      before = null;
    }
    const fresh = before && before.path === window.location.pathname && Date.now() - before.at < 30 * 60 * 1000
      ? rows.rowsOf(list).filter((row) => !before.ids.includes(row.dataset.id))
      : [];
    if (fresh.length || (before && Date.now() - before.at >= 30 * 60 * 1000)) {
      sessionStorage.removeItem(KEY);
    }
    fresh.forEach((row) => row.classList.add("arrived"));
    fresh[0]?.scrollIntoView({ block: "nearest" });
    setTimeout(() => fresh.forEach((row) => row.classList.add("settling")), 400);
  }

  if (list && list.dataset.dropList === "true" && template) {
    const rowsList = list.tagName === "UL";
    const zone = list.closest(".page-full") ?? list;
    let drag = null;

    // Remembers the rows before the add window, so that the new one is known when the page comes back.
    function remember() {
      try {
        const ids = rowsList ? rows.rowsOf(list).map((row) => row.dataset.id) : [];
        sessionStorage.setItem(KEY, JSON.stringify({ path: window.location.pathname, ids, at: Date.now() }));
      } catch {
        // Without storage the new row simply comes without its arrival.
      }
    }

    // The carried application: its tile, which fades out, over the new row, which grows and appears.
    function carried(item, width) {
      const box = document.createElement("div");
      box.className = "carried";
      const rowLayer = document.createElement("div");
      rowLayer.className = "carried-layer carried-row";
      rowLayer.style.width = `${width}px`;
      const filled = template.content.cloneNode(true);
      const dot = item.querySelector(".app-dot");
      filled.querySelector(".new-row-thumb").appendChild(dot.cloneNode(true));
      const small = dot.cloneNode(true);
      small.classList.add("sm");
      filled.querySelector(".content-type").append(small, item.querySelector("b").textContent);
      filled.querySelector(".content-open b").textContent = item.dataset.newName;
      rowLayer.appendChild(filled);
      const tileLayer = document.createElement("div");
      tileLayer.className = "carried-layer carried-tile";
      tileLayer.append(dot.cloneNode(true), item.querySelector(":scope > span:not(.app-dot)").cloneNode(true));
      box.append(rowLayer, tileLayer);
      document.body.appendChild(box);
      return box;
    }

    function measures(item) {
      const panel = item.closest(".app-panel")?.getBoundingClientRect();
      const box = list.getBoundingClientRect();
      const tile = item.getBoundingClientRect();
      const layout = rowsList ? rows.measure(list) : null;
      return {
        panel, layout, left: box.left, width: box.width, tileWidth: tile.width,
        rowHeight: layout?.boxes[0]?.height ?? 84,
        // The column is at the right of the list on a computer, under it in a narrow window.
        beside: panel ? panel.left >= box.right - 1 : true,
      };
    }

    // How far the application has come out of the column: 0 still the tile, 1 the whole row.
    function progress(m, x, y) {
      if (!m.panel) return 1;
      return clamp((m.beside ? m.panel.left - x : m.panel.top - y) / GROW, 0, 1);
    }

    function paint(box, m, p, x, y) {
      const e = smooth(0, 1, p);
      const [rowLayer, tileLayer] = box.children;
      rowLayer.style.transform = `scale(${lerp(m.tileWidth / m.width, 1, e)})`;
      rowLayer.style.opacity = String(smooth(0.3, 0.6, p));
      tileLayer.style.width = `${m.tileWidth}px`;
      tileLayer.style.opacity = String(1 - smooth(0.3, 0.6, p));
      box.style.transform = `translate(${x}px, ${y}px)`;
    }

    // Its number and the moment it starts: those of the row it pushes down, or the end of the loop.
    function label(box, at) {
      box.querySelector(".content-pos").textContent = String(at + 1);
      const all = rowsList ? rows.rowsOf(list) : [];
      const starts = at < all.length ? Number(all[at].dataset.starts) : Number(list.dataset.loop || 0);
      box.querySelector("[data-starts]").textContent = starts > 0 ? template.dataset.startsLabel.replace("{0}", clock(starts)) : "";
    }

    function open(m, place, numbers) {
      if (!rowsList) {
        list.classList.toggle("over", place !== null);
        return;
      }
      list.classList.add("parting");
      rows.part(m.layout, place ?? m.layout.boxes.length, -1, m.layout.pitch);
      list.style.paddingBottom = place === null ? "" : `${m.layout.pitch}px`;
      numbers.forEach((n, i) => { n.textContent = String(i + 1 + (place !== null && i >= place ? 1 : 0)); });
    }

    // Where the place `at` is on screen.
    function slot(m, at) {
      if (!m.layout || !m.layout.boxes.length) return list.getBoundingClientRect().top;
      return m.layout.boxes[0].top - window.scrollY + at * m.layout.pitch;
    }

    // Moves the application from where it is to its place, the row whole, then calls done.
    function glide(box, m, from, to, ms, done) {
      const start = performance.now();
      const run = (now) => {
        const k = ms ? clamp((now - start) / ms, 0, 1) : 1;
        const e = 1 - Math.pow(1 - k, 3);
        paint(box, m, lerp(from.p, 1, e), lerp(from.x, to.x, e), lerp(from.y, to.y, e));
        if (k < 1) requestAnimationFrame(run);
        else done();
      };
      requestAnimationFrame(run);
    }

    function addUrl(item, place) {
      const url = item.dataset.addUrl;
      const count = rowsList ? rows.rowsOf(list).length : 0;
      return place < count ? `${url}${url.includes("?") ? "&" : "?"}at=${place + 1}` : url;
    }

    function begin() {
      drag.started = true;
      document.body.classList.add("dragging-app");
      drag.item.classList.add("dragging");
      drag.m = measures(drag.item);
      drag.numbers = rowsList ? rows.rowsOf(list).map((row) => row.querySelector(".content-pos")) : [];
      drag.box = carried(drag.item, drag.m.width);
      const tile = drag.item.getBoundingClientRect();
      drag.cur = { x: tile.left, y: tile.top };
      drag.frame = requestAnimationFrame(tick);
    }

    // Each frame: the application catches up with the pointer, the place under it opens.
    function tick() {
      if (!drag?.started) return;
      const before = window.scrollY;
      rows.autoScroll(drag.y);
      if (window.scrollY !== before && drag.m.panel) {
        drag.m.panel = drag.item.closest(".app-panel").getBoundingClientRect();
      }
      const m = drag.m;
      drag.p = progress(m, drag.x, drag.y);
      const e = smooth(0, 1, drag.p);
      const tx = lerp(drag.x - drag.dx, m.left, e);
      const ty = lerp(drag.y - drag.dy, drag.y - m.rowHeight / 2, e);
      const k = rows.reduced() ? 1 : 0.35;
      drag.cur.x += (tx - drag.cur.x) * k;
      drag.cur.y += (ty - drag.cur.y) * k;
      paint(drag.box, m, drag.p, drag.cur.x, drag.cur.y);
      const z = zone.getBoundingClientRect();
      const inside = drag.x > z.left && drag.x < z.right && drag.y > z.top && drag.y < z.bottom && drag.p >= 0.5;
      const place = !inside ? null : rowsList ? rows.placeAt(m.layout, drag.y + window.scrollY, -1) : 0;
      if (place !== drag.place) {
        drag.place = place;
        open(m, place, drag.numbers);
        label(drag.box, place ?? 0);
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
      rows.settle(list);
    }

    function onMove(event) {
      drag.x = event.clientX;
      drag.y = event.clientY;
      if (!drag.started) {
        if (Math.hypot(drag.x - drag.x0, drag.y - drag.y0) < 5) return;
        begin();
      }
      event.preventDefault();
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
      if (d.place === null || d.place === undefined) {
        d.box.classList.add("fade");
        setTimeout(() => cleanup(d), 220);
        return;
      }
      const go = addUrl(d.item, d.place);
      glide(d.box, d.m, { p: d.p, x: d.cur.x, y: d.cur.y }, { x: d.m.left, y: slot(d.m, d.place) }, rows.reduced() ? 0 : 250, () => {
        remember();
        window.location.href = go;
      });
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

    // The + button: the same row leaves the tile and lands at the end of the list, then the add window opens.
    function flyToEnd(item, link) {
      const m = measures(item);
      const count = rowsList ? m.layout.boxes.length : 0;
      const box = carried(item, m.width);
      label(box, count);
      open(m, rowsList ? count : 0, []);
      const tile = item.getBoundingClientRect();
      glide(box, m, { p: 0, x: tile.left, y: tile.top }, { x: m.left, y: slot(m, count) }, rows.reduced() ? 0 : 450, () => {
        remember();
        window.location.href = link.href;
      });
    }

    document.querySelectorAll(".app-item[data-add-url]").forEach((item) => {
      item.addEventListener("dragstart", (event) => event.preventDefault());
      item.querySelector("a.icon-btn")?.addEventListener("click", (event) => {
        if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || drag) return;
        event.preventDefault();
        flyToEnd(item, event.currentTarget);
      });
      item.addEventListener("pointerdown", (event) => {
        if (drag || event.button !== 0 || event.target.closest("a, button")) return;
        // On a phone the column is under the list: a finger scrolls it, + adds (listes.md, phone deviation).
        if (event.pointerType !== "mouse" && window.matchMedia("(max-width: 960px)").matches) return;
        event.preventDefault();
        const box = item.getBoundingClientRect();
        drag = {
          item, started: false, place: undefined, frame: 0, numbers: [], p: 0,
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
}
