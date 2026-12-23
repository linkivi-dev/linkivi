// Widgets (applications.md, rules 23 to 29; ecrans.md, rule 49): the clocks keep the company's time, the scrolling texts run at a
// steady speed, and the window of a screen redraws its preview as the settings of its widgets change.
{
  const lang = document.documentElement.lang || undefined;
  const rates = { slow: 8, normal: 13, fast: 20 };
  const kebab = (text) => text.replace(/[A-Z]/g, (c, i) => (i ? "-" : "") + c.toLowerCase());
  const escape = (text) => text.replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" })[c]);

  function parts(clock, now) {
    const zone = clock.closest("[data-tz]")?.dataset.tz || undefined;
    const time = new Intl.DateTimeFormat(lang, clock.dataset.hour24 === "false"
      ? { hour: "numeric", minute: "2-digit", hour12: true, timeZone: zone }
      : { hour: "2-digit", minute: "2-digit", hourCycle: "h23", timeZone: zone }).format(now);
    const date = clock.dataset.date === "none" ? "" : new Intl.DateTimeFormat(lang, clock.dataset.date === "long"
      ? { weekday: "long", day: "numeric", month: "long", timeZone: zone }
      : { weekday: "short", day: "numeric", month: "short", timeZone: zone }).format(now);
    const [hour, minute] = new Intl.DateTimeFormat("en-GB", { hour: "2-digit", minute: "2-digit", hourCycle: "h23", timeZone: zone })
      .format(now).split(":").map(Number);
    return { time, date, hour, minute };
  }

  function tick(root = document) {
    const now = new Date();
    root.querySelectorAll(".wd-clock").forEach((clock) => {
      const { time, date, hour, minute } = parts(clock, now);
      clock.querySelector(".wd-time").textContent = time;
      clock.querySelector(".wd-date").textContent = date;
      clock.querySelector(".h")?.setAttribute("transform", `rotate(${(hour % 12) * 30 + minute / 2} 50 50)`);
      clock.querySelector(".m")?.setAttribute("transform", `rotate(${minute * 6} 50 50)`);
    });
  }

  // The same distance every second whatever the length of the text: its time is its width over the speed.
  function pace(root = document) {
    root.querySelectorAll(".wd-band[data-speed] .wd-run > span").forEach((run) => {
      const stage = run.closest(".wd-stage") || document.documentElement;
      const unit = Math.min(stage.clientWidth, stage.clientHeight) / 100;
      const rate = (rates[run.closest(".wd-band").dataset.speed] || rates.normal) * unit;
      if (rate > 0) run.style.setProperty("--wd-time", `${Math.max(4, run.scrollWidth / rate)}s`);
    });
  }

  if (document.querySelector(".wd-clock")) {
    tick();
    window.setInterval(tick, 5000);
  }
  pace();
  window.addEventListener("resize", () => pace());

  // QR codes (applications.md, rule 80): black on white; a link that cannot be opened shows a crossed-out code.
  function qrs(root = document) {
    const look = window.LinkiviQr;
    if (!look) return;
    root.querySelectorAll(".wd-qr[data-link]").forEach((square) => {
      if (square.dataset.drawn === square.dataset.link) return;
      square.dataset.drawn = square.dataset.link;
      const ok = look.isQrLink(square.dataset.link);
      square.innerHTML = look.qrSvg(ok ? square.dataset.link : "https://linkivi.app", "#000");
      square.classList.toggle("is-broken", !ok);
    });
  }

  // Countdowns (rules 81 and 82), at the company's time; past the date, the preview shows it pale at zero rather than hiding it.
  function counts(root = document) {
    const look = window.LinkiviCountdown;
    if (!look) return;
    const now = new Date();
    root.querySelectorAll(".wd-countdown[data-at]").forEach((box) => {
      const data = box.dataset;
      const units = look.unitsOf(data.units);
      const zone = box.closest("[data-tz]")?.dataset.tz || undefined;
      const view = look.countdownView({ at: data.at, display: data.display, after: data.after, done: data.done }, now, zone, units)
        ?? { kind: "count", parts: [["00", units.h], ["00", units.min]] };
      const past = !data.at || look.countdownView({ at: data.at, display: "dhm" }, now, zone, units) === null;
      const value = view.kind === "count" ? view.parts.map(([n, u]) => `${escape(n)}<i>${escape(u)}</i>`).join(" ") : escape(view.text);
      const kind = view.kind === "days" ? " is-days" : view.kind === "after" ? " is-after" : "";
      const html = (data.title ? `<small class="wd-cd-title">${escape(data.title)}</small>` : "") + `<b class="wd-cd-value${kind}">${value}</b>`;
      if (box.innerHTML !== html) box.innerHTML = html;
      box.closest(".wd-corner")?.classList.toggle("is-past", past && view.kind !== "after");
    });
    root.querySelectorAll("[data-past-hint]").forEach((hint) => {
      const at = hint.previousElementSibling?.value;
      const zone = hint.closest("[data-tz]")?.dataset.tz || undefined;
      const past = !!at && look.countdownView({ at, display: "dhm" }, now, zone, look.unitsOf("")) === null;
      const text = past ? hint.dataset.pastHint : hint.dataset.hint;
      if (hint.textContent !== text) hint.textContent = text;
      hint.classList.toggle("is-warn", past);
    });
  }

  qrs();
  counts();
  window.setInterval(() => counts(), 1000);

  // The Widgets tab of the window of a screen (ecrans.md, rule 49): the preview follows every setting, a widget is picked in the list or
  // on the preview, and dragged onto a free place; a place another widget takes refuses it. Without this script the tab is a plain form.
  const form = document.querySelector("form[data-screen-widgets]");
  if (form) {
    const field = (kind, name) => `Input.W.${kind}.${name}`;
    const value = (name) => form.querySelector(`[name="${name}"]:checked`)?.value ?? form.querySelector(`[name="${name}"]:not([type=radio])`)?.value ?? "";
    const kinds = [...form.querySelectorAll(".wg-item[data-kind]")].map((item) => item.dataset.kind);
    const isOn = (kind) => form.querySelector(`#won-${kind}`)?.checked === true;
    const placeOf = (kind) => value(field(kind, "Place"));

    // The weather of the preview: the forecast of the chosen place, asked once, drawn as the screen draws it (weather/weather.js).
    const forecasts = new Map();
    const zone = () => form.querySelector("[data-tz]")?.dataset.tz || undefined;
    function weather(kind) {
      const lat = value(field(kind, "Latitude"));
      const lon = value(field(kind, "Longitude"));
      const look = window.LinkiviWeather;
      if (!lat || !lon || !look) return `<span class="wd-weather"></span>`;
      const key = `${lat},${lon}`;
      if (!forecasts.has(key)) {
        forecasts.set(key, null);
        const query = new URLSearchParams({ lat, lon, tz: zone() || "UTC" });
        fetch(`/weather/forecast?${query}`, { credentials: "same-origin" })
          .then((response) => (response.ok ? response.json() : null))
          .catch(() => null)
          .then((forecast) => { forecasts.set(key, forecast); if (forecast) draw(); });
      }
      const settings = { show: value(field(kind, "Show")), minMax: value(field(kind, "MinMax")) !== "false", wind: value(field(kind, "Wind")) === "true", unit: value(field(kind, "Unit")) };
      const view = look.weatherView(settings, forecasts.get(key), new Date(), zone(), lang);
      if (!view) return `<span class="wd-weather"></span>`;
      const label = value(field(kind, "Label")).trim();
      const icon = (sky, night) => `<span class="wd-icon">${look.skyIcon(sky, night)}</span>`;
      const side = (view.min !== null && view.max !== null ? `<span class="wd-minmax"><span>↓ ${escape(view.min)}</span><span>↑ ${escape(view.max)}</span></span>` : "")
        + (view.wind ? `<span class="wd-wind">${escape(view.wind)}</span>` : "");
      return `<span class="wd-weather"><span class="wd-now">${icon(view.sky, view.night)}<span class="wd-col"><b class="wd-temp">${escape(view.temperature)}</b>`
        + (label ? `<small class="wd-where">${escape(label)}</small>` : "") + "</span>"
        + (side ? `<span class="wd-side">${side}</span>` : "") + "</span>"
        + (view.days.length ? `<span class="wd-days">${view.days.map((d) => `<span class="wd-day"><small>${escape(d.name)}</small>${icon(d.sky, false)}<b>${escape(d.max)}</b></span>`).join("")}</span>` : "")
        + "</span>";
    }

    function inner(kind) {
      if (kind === "Weather") return weather(kind);
      const item = form.querySelector(`.wg-item[data-kind="${kind}"]`);
      if (kind === "QrCode") {
        const link = value(field(kind, "Address")).trim();
        const text = value(field(kind, "Text")).trim();
        const under = window.LinkiviQr && !window.LinkiviQr.isQrLink(link) ? `<small class="wd-qr-fix">${escape(item?.dataset.fix ?? "")}</small>`
          : text ? `<small class="wd-qr-text">${escape(text)}</small>` : "";
        return `<span class="wd-qr" data-link="${escape(link)}"></span>${under}`;
      }
      if (kind === "Countdown") {
        const data = { at: value(field(kind, "At")), display: value(field(kind, "Display")), after: value(field(kind, "After")), done: value(field(kind, "Done")).trim(), title: value(field(kind, "Text")).trim(), units: item?.dataset.units ?? "" };
        return `<span class="wd-countdown" ${Object.entries(data).map(([k, v]) => `data-${k}="${escape(v)}"`).join(" ")}></span>`;
      }
      if (kind !== "Clock") return `<span class="wd-text">${escape(value(field(kind, "Text")))}</span>`;
      return `<span class="wd-clock" data-face="${escape(value(field(kind, "Face")))}" data-date="${escape(value(field(kind, "Date")))}" data-hour24="${escape(value(field(kind, "Hour24")))}">`
        + `<svg class="wd-dial" viewBox="0 0 100 100" aria-hidden="true"><circle cx="50" cy="50" r="46" /><line class="h" x1="50" y1="50" x2="50" y2="26" /><line class="m" x1="50" y1="50" x2="50" y2="14" /></svg>`
        + `<span class="wd-col"><b class="wd-time"></b><small class="wd-date"></small></span></span>`;
    }

    function mark(kind) {
      const place = placeOf(kind);
      const look = value(field(kind, "Look")).toLowerCase();
      const hidden = isOn(kind) ? "" : " hidden";
      if (place.startsWith("Band") && kind === "Rss") {
        const item = form.querySelector('.wg-item[data-kind="Rss"]');
        const titles = JSON.parse(item?.dataset.titles || "[]");
        const separator = { dot: "•", dash: "—", bar: "|" }[value(field(kind, "Separator"))] ?? "•";
        const count = Math.max(1, Math.min(20, Number(value(field(kind, "Count"))) || 10));
        const label = value(field(kind, "Label")).trim();
        const head = label ? `<b class="wd-label">${escape(label)}</b>` : `<b class="wd-label wd-rss-badge" aria-hidden="true">RSS</b>`;
        const run = titles.slice(0, count).map((t) => escape(t)).join(`   ${separator}   `);
        return `<span class="wd-band wd-${kebab(place)} wd-${look}" data-wd="rss" data-speed="${escape(value(field(kind, "Speed")))}" draggable="true"${hidden}>${head}<span class="wd-run"><span>${run}</span></span></span>`;
      }
      if (place.startsWith("Band")) {
        const body = kind === "Ticker"
          ? `<b class="wd-label"${value(field(kind, "Label")).trim() ? "" : " hidden"}>${escape(value(field(kind, "Label")).trim())}</b>`
            + `<span class="wd-run"><span>${escape(value(field(kind, "Text")).split("\n").map((l) => l.trim()).filter(Boolean).join("   •   "))}</span></span>`
          : inner(kind);
        const align = kind === "Ticker" ? "" : ` wd-align-${escape(value(field(kind, "Align")) || "left")}`;
        return `<span class="wd-band wd-${kebab(place)} wd-${look}${align}" data-wd="${kind.toLowerCase()}" data-speed="${escape(value(field(kind, "Speed")))}" draggable="true"${hidden}>${body}</span>`;
      }
      const stack = kind === "QrCode" ? " wd-stack" : "";
      return `<span class="wd-corner wd-${kebab(place)} wd-${value(field(kind, "Size")).toLowerCase()} wd-${look}${stack}" data-wd="${kind.toLowerCase()}" draggable="true"${hidden}>${inner(kind)}</span>`;
    }

    // A place another widget of the screen takes is red and cannot be chosen.
    function hatch() {
      kinds.forEach((kind) => {
        const taken = kinds.filter((other) => other !== kind && isOn(other)).map(placeOf);
        form.querySelectorAll(`[data-slots="${kind}"] .wd-slot:not(.is-unfit)`).forEach((slot) => {
          const radio = slot.querySelector("input");
          const isTaken = taken.includes(slot.dataset.place) && !radio.checked;
          slot.classList.toggle("is-taken", isTaken);
          radio.disabled = isTaken;
        });
      });
    }

    function draw() {
      form.querySelectorAll(".wd-layer").forEach((layer) => {
        layer.innerHTML = kinds.map(mark).join("");
      });
      kinds.forEach((kind) => {
        const label = form.querySelector(`[data-slots="${kind}"] .wd-slot[data-place="${placeOf(kind)}"]`)?.title;
        const summary = form.querySelector(`.wg-item[data-kind="${kind}"] [data-wg-place]`);
        if (summary && label) summary.textContent = isOn(kind) ? label : summary.dataset.off;
      });
      form.querySelector("#screen-tab-widgets + label .count")?.replaceChildren(String(kinds.filter(isOn).length));
      form.querySelectorAll(".wg-item[data-kind=Countdown] [data-done]").forEach((done) => { done.hidden = value(field("Countdown", "After")) !== "text"; });
      hatch();
      tick(form);
      pace(form);
      qrs(form);
      counts(form);
    }

    function pick(kind) {
      const radio = form.querySelector(`#wsel-${kind}`);
      if (radio && !radio.checked) radio.checked = true;
    }

    // Switched on, a widget is picked and moves to a free place if its own is taken (applications.md, rule 28).
    function switchedOn(kind) {
      pick(kind);
      const taken = kinds.filter((other) => other !== kind && isOn(other)).map(placeOf);
      if (!taken.includes(placeOf(kind))) return;
      const free = [...form.querySelectorAll(`[data-slots="${kind}"] .wd-slot:not(.is-unfit)`)].find((slot) => !taken.includes(slot.dataset.place));
      if (free) free.querySelector("input").checked = true;
    }

    form.addEventListener("input", (event) => {
      const name = event.target.name ?? "";
      const kind = name.startsWith("Input.W.") ? name.split(".")[2] : null;
      if (kind && name.endsWith(".On") && event.target.checked) switchedOn(kind);
      if (kind || name === "widget-selected") draw();
    });

    // A widget on the preview: a click picks it, a drag carries it to a free place.
    let dragged = null;
    form.addEventListener("click", (event) => {
      const widget = event.target.closest(".wd-layer > [data-wd]");
      const kind = widget && kinds.find((k) => k.toLowerCase() === widget.dataset.wd);
      if (kind && form.querySelector("#screen-tab-widgets")?.checked) { pick(kind); draw(); }
    });
    form.addEventListener("dragstart", (event) => {
      const widget = event.target.closest?.(".wd-layer > [data-wd]");
      dragged = widget && kinds.find((k) => k.toLowerCase() === widget.dataset.wd);
      if (!dragged || !form.querySelector("#screen-tab-widgets")?.checked) { dragged = null; return; }
      pick(dragged);
      event.dataTransfer.setData("text/plain", dragged);
      event.dataTransfer.effectAllowed = "move";
      form.querySelector(`[data-slots="${dragged}"]`)?.classList.add("is-dragging");
    });
    form.addEventListener("dragover", (event) => {
      const slot = event.target.closest?.(".wd-slot");
      form.querySelectorAll(".wd-slot.is-over").forEach((over) => over.classList.remove("is-over"));
      if (!dragged || !slot || slot.classList.contains("is-unfit") || slot.closest("[data-slots]").dataset.slots !== dragged) return;
      if (slot.classList.contains("is-taken")) { event.dataTransfer.dropEffect = "none"; return; }
      event.preventDefault();
      event.dataTransfer.dropEffect = "move";
      slot.classList.add("is-over");
    });
    form.addEventListener("drop", (event) => {
      const slot = event.target.closest?.(".wd-slot");
      if (!dragged || !slot || slot.classList.contains("is-taken") || slot.classList.contains("is-unfit")) return;
      event.preventDefault();
      const radio = slot.querySelector("input");
      if (!radio.disabled) {
        radio.checked = true;
        radio.dispatchEvent(new Event("input", { bubbles: true }));
      }
    });
    form.addEventListener("dragend", () => {
      dragged = null;
      form.querySelectorAll(".wd-slots.is-dragging").forEach((slots) => slots.classList.remove("is-dragging"));
      form.querySelectorAll(".wd-slot.is-over").forEach((over) => over.classList.remove("is-over"));
    });
    if (kinds.length > 0) draw();
  }
}
