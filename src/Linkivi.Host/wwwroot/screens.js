// Page Écrans : l'état et le dernier contact des cartes se mettent à jour pendant que la page est ouverte (ecrans.md, règle 8).
{
  const grid = document.querySelector(".screen-grid");
  const summary = document.querySelector("[data-live-summary]");
  const searching = new URLSearchParams(window.location.search).get("q");
  async function refresh() {
    if (document.hidden) return;
    try {
      const response = await fetch("/screens/live", { cache: "no-store", headers: { Accept: "application/json" } });
      if (response.status >= 502 && response.status <= 504) window.linkiviDown?.();
      if (!response.ok) return;
      const live = await response.json();
      live.screens.forEach((screen) => {
        document.querySelectorAll(`[data-screen="${screen.id}"]`).forEach((card) => {
          const state = card.querySelector("[data-live-state]");
          state.className = screen.class;
          state.textContent = screen.state;
          card.querySelector("[data-live-contact]").textContent = screen.contact;
          card.querySelector(".screen-card")?.classList.toggle("is-off", screen.offline);
        });
      });
      if (summary && !searching) summary.textContent = live.summary;
    } catch {
      window.linkiviDown?.();
    }
  }
  if (grid && !document.querySelector("[data-home]")) {
    window.setInterval(refresh, document.querySelector(".connected-modal") ? 3000 : 10000);
    document.addEventListener("visibilitychange", refresh);
  }
}

document.querySelectorAll("select[data-submit-on-change]").forEach((select) => {
  select.addEventListener("change", () => select.form?.requestSubmit());
});

// « Connecter un écran » (ecrans.md, rules 2 to 3 bis): the code in 6 boxes, checked at its 6th digit without being used;
// the format the device gave, the name proposed by zone, and on the right the code screen, then what the screen will show.
{
  const form = document.querySelector("[data-connect]");
  if (form) {
    const input = form.querySelector("[data-code-input]");
    const field = input.closest(".code-field");
    const boxes = Array.from(form.querySelectorAll(".code-box"));
    const result = form.querySelector("[data-code-result]");
    const hint = form.querySelector("[data-code-hint]");
    const submit = form.querySelector("[data-connect-submit]");
    const echo = Array.from(form.querySelectorAll("[data-code-echo] > span"));
    const caption = form.querySelector("[data-preview-caption]");
    const stageCode = form.querySelector("[data-stage-code]");
    const stageContent = form.querySelector("[data-stage-content]");
    const image = form.querySelector("[data-stage-image]");
    const neutral = form.querySelector("[data-stage-neutral]");
    const name = form.querySelector("#screen-name");
    const zone = form.querySelector("#screen-zone");
    const playlist = form.querySelector("#screen-playlist");
    const radios = Array.from(form.querySelectorAll("input[name='Input.Orientation']"));
    let found = false;
    let asked = "";
    let formatChosen = false;

    const digits = () => input.value.replace(/\D/g, "").slice(0, 6);
    const draw = () => {
      const typed = digits();
      const focused = document.activeElement === input;
      boxes.forEach((box, index) => {
        box.textContent = typed[index] ?? "";
        box.classList.toggle("focus", focused && index === Math.min(typed.length, 5));
      });
      echo.forEach((group, index) => {
        group.textContent = Array.from({ length: 3 }, (_, i) => typed[index * 3 + i] ?? "–").join(" ");
      });
    };
    const show = (state, answer) => {
      field.classList.toggle("is-ok", state === "ok");
      field.classList.toggle("is-bad", state === "bad");
      field.classList.toggle("invalid", state === "bad");
      result.hidden = !state;
      hint.hidden = !!state;
      result.classList.toggle("is-bad", state === "bad");
      form.querySelector("[data-code-title]").textContent = answer?.title ?? "";
      form.querySelector("[data-code-detail]").textContent = answer?.detail ?? "";
    };
    const preview = () => {
      stageCode.hidden = found;
      stageContent.hidden = !found;
      caption.textContent = found ? form.dataset.shows.replace("{0}", name.value.trim()) : form.dataset.showsCode;
      const thumb = playlist.options[playlist.selectedIndex]?.dataset.thumb;
      image.hidden = !thumb;
      if (thumb) image.src = thumb;
      neutral.hidden = !!thumb;
      form.querySelector("[data-stage-name]").textContent = name.value;
      submit.disabled = !found;
    };
    const detected = (radio) => {
      form.querySelectorAll(".auto-tag").forEach((tag) => tag.remove());
      if (!radio) return;
      const tag = document.createElement("span");
      tag.className = "auto-tag";
      tag.textContent = form.dataset.detected;
      radio.closest("label").querySelector("b").appendChild(tag);
    };
    const check = async () => {
      const typed = digits();
      if (typed.length < 6) {
        asked = "";
        found = false;
        show(null);
        preview();
        return;
      }
      if (typed === asked) return;
      asked = typed;
      try {
        const response = await fetch(`${form.dataset.codeCheck}?value=${typed}`, { cache: "no-store", headers: { Accept: "application/json" } });
        if (!response.ok || digits() !== typed) return;
        const answer = await response.json();
        found = answer.found;
        show(found ? "ok" : "bad", answer);
        if (found && typeof answer.portrait === "boolean" && !formatChosen) {
          const radio = radios.find((r) => r.dataset.orientation === (answer.portrait ? "portrait" : "landscape"));
          if (radio) {
            radio.checked = true;
            radio.dispatchEvent(new Event("change", { bubbles: true }));
            detected(radio);
          }
        }
        preview();
      } catch {
        asked = "";
      }
    };

    field.classList.add("is-boxed");
    input.addEventListener("input", () => { draw(); check(); });
    input.addEventListener("focus", draw);
    input.addEventListener("blur", draw);
    radios.forEach((radio) => radio.addEventListener("change", (event) => {
      if (!event.isTrusted) return;
      formatChosen = true;
      detected(null);
    }));
    name.addEventListener("input", (event) => {
      if (event.isTrusted) delete name.dataset.proposed;
      preview();
    });
    zone.addEventListener("change", () => {
      const proposed = zone.options[zone.selectedIndex]?.dataset.name;
      if (name.dataset.proposed !== undefined && proposed) {
        name.value = proposed;
        name.dispatchEvent(new Event("input", { bubbles: true }));
      }
    });
    playlist.addEventListener("change", preview);
    draw();
    if (field.classList.contains("invalid")) {
      asked = digits();
      field.classList.add("is-bad");
    } else {
      check();
    }
    preview();
  }
}

// Preview of a screen (ecrans.md, rule 9 bis): the contents of its playlist in turn, each for its duration up to 6 s; only the shown video plays.
// turnSlides is also called by scenes.js for a playlist chosen in a part of a scene; it stops once the box leaves the page.
function turnSlides(box) {
  const slides = [...box.querySelectorAll(".screen-slide")];
  if (slides.length === 0) return;
  let index = 0;
  const show = () => {
    if (!box.isConnected) return;
    slides.forEach((slide, i) => {
      slide.classList.toggle("is-on", i === index);
      const video = slide.querySelector("video");
      if (!video) return;
      if (i === index) {
        video.preload = "auto";
        video.currentTime = 0;
        video.play().catch(() => {});
      } else {
        video.pause();
      }
    });
    if (slides.length > 1) window.setTimeout(() => { index = (index + 1) % slides.length; show(); }, Number(slides[index].dataset.seconds || 5) * 1000);
  };
  show();
}
document.querySelectorAll("[data-screen-slides]").forEach(turnSlides);

// « Remplacer l'appareil » (ecrans.md, rules 10 bis to 10 quater): the same code in 6 boxes as « Connecter un écran », checked at its 6th digit;
// once found, the preview shows what the new device will show, and a device of the other format is pointed out.
{
  const form = document.querySelector("[data-replace]");
  if (form) {
    const input = form.querySelector("[data-code-input]");
    const field = input.closest(".code-field");
    const boxes = Array.from(form.querySelectorAll(".code-box"));
    const echo = Array.from(form.querySelectorAll("[data-code-echo] > span"));
    const result = form.querySelector("[data-code-result]");
    const hint = form.querySelector("[data-code-hint]");
    const caption = form.querySelector("[data-preview-caption]");
    const codeCaption = caption.textContent;
    const warning = form.querySelector("[data-format-warning]");
    const submit = form.querySelector("[data-replace-submit]");
    let asked = "";
    const digits = () => input.value.replace(/\D/g, "").slice(0, 6);
    const draw = () => {
      const typed = digits();
      const focused = document.activeElement === input;
      boxes.forEach((box, index) => {
        box.textContent = typed[index] ?? "";
        box.classList.toggle("focus", focused && index === Math.min(typed.length, 5));
      });
      echo.forEach((group, index) => {
        group.textContent = Array.from({ length: 3 }, (_, i) => typed[index * 3 + i] ?? "–").join(" ");
      });
    };
    const show = (answer) => {
      const state = answer ? (answer.found ? "ok" : "bad") : null;
      field.classList.toggle("is-ok", state === "ok");
      field.classList.toggle("is-bad", state === "bad");
      field.classList.toggle("invalid", state === "bad");
      result.hidden = !state;
      hint.hidden = !!state;
      result.classList.toggle("is-bad", state === "bad");
      form.querySelector("[data-code-title]").textContent = answer ? (answer.found ? form.dataset.found : answer.title) : "";
      form.querySelector("[data-code-detail]").textContent = answer?.detail ?? "";
      const found = state === "ok";
      form.querySelector("[data-stage-code]").hidden = found;
      form.querySelector("[data-stage-content]").hidden = !found;
      form.querySelector("[data-replace-note]").hidden = !found;
      caption.textContent = found ? caption.dataset.shows : codeCaption;
      warning.hidden = !(found && typeof answer.portrait === "boolean" && String(answer.portrait) !== form.dataset.portrait);
      submit.disabled = !found;
    };
    const check = async () => {
      const typed = digits();
      if (typed.length < 6) {
        asked = "";
        show(null);
        return;
      }
      if (typed === asked) return;
      asked = typed;
      try {
        const response = await fetch(`${form.dataset.codeCheck}?value=${typed}`, { cache: "no-store", headers: { Accept: "application/json" } });
        if (!response.ok || digits() !== typed) return;
        show(await response.json());
      } catch {
        asked = "";
      }
    };
    field.classList.add("is-boxed");
    input.addEventListener("input", () => { draw(); check(); });
    input.addEventListener("focus", draw);
    input.addEventListener("blur", draw);
    draw();
    if (field.classList.contains("invalid")) {
      asked = digits();
      field.classList.add("is-bad");
      submit.disabled = true;
    } else {
      check();
    }
  }
}
