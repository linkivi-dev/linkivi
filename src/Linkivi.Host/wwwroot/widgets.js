// Widgets (applications.md, rules 22 to 28; ecrans.md, rule 49): the clocks keep the company's time, the scrolling texts run at a
// steady speed, and the window of a widget redraws its preview as its settings change. Without this script the window is a plain form.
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

  const form = document.querySelector("[data-widget-form]");
  if (form) {
    const value = (name) => form.querySelector(`[name="${name}"]:checked`)?.value ?? form.querySelector(`[name="${name}"]`)?.value ?? "";
    const takers = JSON.parse(form.dataset.takers || "[]");

    function inner(kind) {
      if (kind !== "Clock") return `<span class="wd-text">${escape(value("Input.Text"))}</span>`;
      return `<span class="wd-clock" data-face="${escape(value("Input.Face"))}" data-date="${escape(value("Input.Date"))}" data-hour24="${escape(value("Input.Hour24"))}">`
        + `<svg class="wd-dial" viewBox="0 0 100 100" aria-hidden="true"><circle cx="50" cy="50" r="46" /><line class="h" x1="50" y1="50" x2="50" y2="26" /><line class="m" x1="50" y1="50" x2="50" y2="14" /></svg>`
        + `<span class="wd-col"><b class="wd-time"></b><small class="wd-date"></small></span></span>`;
    }

    function draw() {
      const kind = value("Input.Kind");
      const place = value("Input.Place");
      const look = value("Input.Look").toLowerCase();
      const band = place.startsWith("Band");
      let html;
      if (band) {
        const body = kind === "Ticker"
          ? `<b class="wd-label"${value("Input.Label").trim() ? "" : " hidden"}>${escape(value("Input.Label").trim())}</b>`
            + `<span class="wd-run"><span>${escape(value("Input.Text").split("\n").map((l) => l.trim()).filter(Boolean).join("   •   "))}</span></span>`
          : inner(kind);
        html = `<span class="wd-band wd-${kebab(place)} wd-${look}" data-wd="${kind.toLowerCase()}" data-speed="${escape(value("Input.Speed"))}" data-edited="true">${body}</span>`;
      } else {
        html = `<span class="wd-corner wd-${kebab(place)} wd-${value("Input.Size").toLowerCase()} wd-${look}" data-wd="${kind.toLowerCase()}" data-edited="true">${inner(kind)}</span>`;
      }
      form.querySelectorAll(".wd-layer [data-edited]").forEach((old) => {
        // The other widget of the screen at the same place is hidden behind the one being set.
        old.parentElement.querySelectorAll(":scope > .is-faint").forEach((other) => {
          other.hidden = other.classList.contains(`wd-${kebab(place)}`);
        });
        old.outerHTML = html;
      });
      form.querySelectorAll("[data-place-name]").forEach((name) => { name.hidden = name.dataset.placeName !== place; });
      tick(form);
      pace(form);
    }

    // The places other widgets take on the screens aimed at now (rule 22): hatched, and not to be chosen.
    function hatch() {
      const all = value("Input.AllScreens") !== "false";
      const zones = [...form.querySelectorAll('[name="Input.Zones"]:checked')].map((z) => z.value);
      form.querySelectorAll('[name="Input.Place"]').forEach((radio) => {
        const taker = takers.find((t) => t.place === radio.dataset.place && (all || t.all || t.zones.some((z) => zones.includes(z))));
        const label = radio.closest("label");
        label.classList.toggle("is-taken", !!taker);
        label.title = taker ? form.dataset.taken.replace("{0}", taker.name) : label.textContent.trim();
        radio.disabled = radio.dataset.fits === "false" || (!!taker && !radio.checked);
      });
    }

    // The screen and the format of the preview (rule 28).
    const picker = form.querySelector("[data-preview-screen]");
    function show() {
      const id = picker.value;
      form.querySelectorAll("[data-stage-of]").forEach((stage) => { stage.hidden = stage.dataset.stageOf !== id; });
      form.querySelectorAll("[data-caption-of]").forEach((caption) => { caption.hidden = caption.dataset.captionOf !== id; });
      const portrait = picker.selectedOptions[0]?.dataset.portrait === "true";
      const format = form.querySelector(`[name="preview-format"][value="${portrait ? "portrait" : "landscape"}"]`);
      if (format) format.checked = true;
      pace(form);
    }

    form.querySelectorAll('[name="Input.Place"]').forEach((radio) => {
      radio.dataset.fits = radio.disabled && !radio.closest("label").classList.contains("is-taken") ? "false" : "true";
    });
    form.addEventListener("input", (event) => {
      if (event.target.name === "preview-format") { pace(form); return; }
      if (event.target === picker) { show(); return; }
      if (["Input.AllScreens", "Input.Zones"].includes(event.target.name)) hatch();
      if (event.target.name?.startsWith("Input.")) draw();
    });
    form.addEventListener("change", (event) => {
      if (event.target.name === "preview-format") window.requestAnimationFrame(() => pace(form));
    });
    hatch();
    draw();
  }
}
