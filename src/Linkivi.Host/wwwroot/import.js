"use strict";
// The files chosen for an import are compared with the limits of the offer before anything is sent (medias.md, rules 10 bis and 10 ter):
// the weight, the length of a video and the storage left. What the browser cannot read is left to the server, which always checks again.
// Used by the import window below, the media window of a list (playlists.js) and the composition tool (upload.ts).
// In a block: the import of media.js may write the answered page into this one, which runs the scripts again.
{
  const isVideo = (file) => file.type.startsWith("video/") || /\.(mp4|mov|m4v|webm|avi|mkv)$/i.test(file.name);

  /** The length of a video in seconds; 0 when the browser cannot read it, or not soon enough. */
  const secondsOf = (file) => new Promise((resolve) => {
    const video = document.createElement("video");
    const address = URL.createObjectURL(file);
    const end = (seconds) => {
      window.clearTimeout(late);
      URL.revokeObjectURL(address);
      video.removeAttribute("src");
      resolve(Number.isFinite(seconds) ? seconds : 0);
    };
    const late = window.setTimeout(() => end(0), 5000);
    video.preload = "metadata";
    video.addEventListener("loadedmetadata", () => end(video.duration), { once: true });
    video.addEventListener("error", () => end(0), { once: true });
    video.src = address;
  });

  const readRules = async () => {
    try {
      const answer = await fetch("/media/import-rules", { cache: "no-store" });
      return answer.ok ? await answer.json() : null;
    } catch {
      return null;
    }
  };

  window.linkiviImport = {
    isVideo,

    /** For each file: its length, and « heavy », « long » or « full » with the reason when the offer refuses it. */
    async check(files) {
      const rules = await readRules();
      let room = rules?.room ?? Infinity;
      const checked = [];
      for (const file of files) {
        const found = { file, seconds: 0, refusal: null, why: "" };
        checked.push(found);
        if (!rules) continue;
        if (isVideo(file)) {
          if (file.size > rules.videoBytes) {
            Object.assign(found, { refusal: "heavy", why: rules.heavy });
            continue;
          }
          found.seconds = await secondsOf(file);
          if (found.seconds > rules.videoSeconds + 1) {
            Object.assign(found, { refusal: "long", why: rules.long });
            continue;
          }
        }
        if (file.size > room) Object.assign(found, { refusal: "full", why: rules.full });
        else room -= file.size;
      }
      return checked;
    },

    /** What the person may do about a file refused: { text, linkText, link }; null when the server accepts it. */
    async note({ file, seconds }) {
      try {
        const answer = await fetch(`/media/import-note?${new URLSearchParams({ name: file.name, size: file.size, seconds })}`, { cache: "no-store" });
        return answer.ok ? await answer.json() : null;
      } catch {
        return null;
      }
    },
  };

  /** « 780 Mo », « 1,2 Go », as the server writes them. */
  const sizeText = (bytes, words) => {
    const megabytes = bytes / 1048576;
    const say = (template, value, digits) => template.replace("{0}", value.toLocaleString(document.documentElement.lang || undefined, { maximumFractionDigits: digits }));
    if (megabytes < 1) return say(words.kb, Math.max(1, Math.round(bytes / 1024)), 0);
    return megabytes >= 1024 ? say(words.gb, megabytes / 1024, 1) : say(words.mb, megabytes, megabytes < 10 ? 1 : 0);
  };

  document.querySelectorAll("form[data-upload]").forEach((form) => {
    const input = form.querySelector("input[type=file]");
    const list = form.querySelector("[data-import-files]");
    const template = form.querySelector("[data-import-file]");
    const submit = form.querySelector("[data-import-submit]");
    if (!input || !list || !template || !submit) return;
    const cards = Array.from(form.querySelectorAll("[data-advice]"));
    const label = submit.textContent;
    let turn = 0;

    const row = ({ file, refusal, why }) => {
      const item = template.content.firstElementChild.cloneNode(true);
      item.querySelectorAll("[data-kind]").forEach((icon) => { icon.hidden = (icon.dataset.kind === "video") !== isVideo(file); });
      item.querySelector("b").textContent = file.name;
      item.querySelector("small").textContent = sizeText(file.size, template.dataset);
      item.classList.toggle("refused", refusal !== null);
      const reason = item.querySelector(".why");
      reason.hidden = refusal === null;
      reason.textContent = why;
      return item;
    };

    /** The card of the first file refused: the offers that take it, or advice when none does. */
    const advise = (refused) => {
      cards.forEach((card) => { card.hidden = card.dataset.advice !== refused?.refusal; });
      const card = cards.find((c) => !c.hidden);
      if (!card || refused.refusal === "full") return;
      const need = refused.refusal === "heavy" ? refused.file.size : Math.floor(refused.seconds);
      const steps = Array.from(card.querySelectorAll("[data-limit]"));
      const fits = steps.filter((step) => step.dataset.above === "true" && Number(step.dataset.limit) > Number(card.dataset.present) && Number(step.dataset.limit) >= need);
      steps.forEach((step) => {
        if (step.matches(".limit-step")) step.classList.toggle("fits", fits.includes(step));
        else step.hidden = step !== fits[0];
      });
      card.querySelector("[data-advice-offers]").hidden = fits.length === 0;
      card.querySelector("[data-advice-help]").hidden = fits.length > 0;
      const title = card.querySelector("[data-advice-title]");
      if (title && fits.length > 0) {
        const said = [refused.file.name.replace(/\.[^.]+$/, ""), ...fits.map((step) => step.dataset.name)];
        title.textContent = (fits.length > 1 ? title.dataset.two : title.dataset.one).replace(/\{(\d)\}/g, (_, at) => said[at]);
      }
    };

    input.addEventListener("change", async () => {
      const mine = ++turn;
      const files = Array.from(input.files);
      form.linkiviFiles = undefined;
      submit.disabled = files.length > 0;
      const checked = await window.linkiviImport.check(files);
      if (mine !== turn) return;
      const taken = checked.filter((c) => c.refusal === null).map((c) => c.file);
      form.linkiviFiles = taken;
      list.replaceChildren(...checked.map(row));
      list.hidden = checked.length === 0;
      advise(checked.find((c) => c.refusal !== null));
      submit.disabled = files.length > 0 && taken.length === 0;
      submit.textContent = taken.length === files.length || taken.length === 0 ? label
        : taken.length === 1 ? submit.dataset.one : submit.dataset.many.replace("{0}", String(taken.length));
    });
  });
}
