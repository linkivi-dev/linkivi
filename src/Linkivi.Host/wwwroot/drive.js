// Window of a Google Drive content (applications.md, rules 130 to 130 quater): the thumbnails give the order of the files and say which pass; a click
// shows a file, a drag moves it, and the cross of the list on the left removes it. The count and the total follow. Without script, the
// form posts the files and the ticks as they are.
{
  const form = document.querySelector("[data-drive-window]");
  const strip = form?.querySelector("[data-drive-strip]");
  if (form && strip) {
    const files = form.querySelector("[data-drive-files]");
    const stage = form.querySelector("[data-drive-stage]");
    const chips = () => Array.from(strip.children);
    const passes = (chip) => chip.querySelector("input[name=Passes]").checked;
    const clock = (seconds) => `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, "0")}`;
    const fill = (template, ...values) => values.reduce((text, value, i) => text.replace(`{${i}}`, String(value)), template);
    const secondsOf = () => {
      const [minutes, seconds] = (form.querySelector("[name=Seconds]")?.value ?? "0:10").split(":").map(Number);
      return seconds === undefined ? minutes : minutes * 60 + seconds;
    };

    const update = () => {
      const all = chips();
      all.forEach((chip, i) => {
        chip.classList.toggle("is-out", !passes(chip));
        chip.querySelector(".slide-chip-rank").textContent = String(i + 1);
      });
      form.querySelector("[data-drive-count]").textContent = all.length === 1 ? form.dataset.one : fill(form.dataset.many, all.length);
      const shown = all.filter(passes);
      const videos = shown.filter((chip) => chip.dataset.video);
      const images = shown.filter((chip) => !chip.dataset.video).reduce((sum, chip) => sum + Number(chip.dataset.pages), 0);
      const films = videos.reduce((sum, chip) => sum + Number(chip.dataset.seconds), 0);
      form.querySelector("[data-total-label]").textContent = fill(form.dataset.totalTemplate, images, form.querySelector("[name=Seconds]")?.value ?? "")
        + (videos.length === 0 ? "" : videos.length === 1 ? form.dataset.videoOne : fill(form.dataset.videoMany, videos.length));
      form.querySelector("[data-total]").textContent = clock(images * secondsOf() + films);
      const on = all.findIndex((chip) => chip.classList.contains("on"));
      form.querySelector("[data-stage-label]").textContent = fill(form.dataset.stageTemplate, on + 1, all.length);
    };

    const show = (chip) => {
      const picture = chip?.querySelector("[data-go]")?.dataset.go;
      if (picture) stage.querySelectorAll(":scope > img").forEach((img) => { img.src = picture; });
      chips().forEach((other) => other.classList.toggle("on", other === chip));
      update();
    };

    strip.addEventListener("click", (event) => {
      const chip = event.target.closest("[data-go]")?.closest(".slide-chip");
      if (chip) show(chip);
    });
    // « Revoir la transition »: the next one that passes comes in (transitions.js).
    form.addEventListener("linkivi:next", (event) => {
      const all = chips();
      const on = all.findIndex((chip) => chip.classList.contains("on"));
      const next = [...all.slice(on + 1), ...all.slice(0, on + 1)].find((chip) => passes(chip) && chip.querySelector("[data-go]")?.dataset.go) ?? all[on];
      show(next);
      event.detail.seconds = next?.dataset.video ? Number(next.dataset.seconds) : secondsOf();
    });
    files.addEventListener("click", (event) => {
      const row = event.target.closest("[data-drive-remove]")?.closest("li");
      if (!row) return;
      const chip = chips().find((one) => one.dataset.file === row.dataset.file);
      const shown = chip.classList.contains("on");
      const next = row.nextElementSibling ?? row.previousElementSibling;
      row.remove();
      chip.remove();
      if (shown) show(chips()[0]);
      else update();
      next?.querySelector("[data-drive-remove]")?.focus();
    });
    form.addEventListener("change", (event) => { if (["Passes", "Seconds"].includes(event.target.name)) update(); });
    form.addEventListener("input", (event) => { if (event.target.name === "Seconds") update(); });

    let dragged = null;
    strip.addEventListener("dragstart", (event) => {
      dragged = event.target.closest(".slide-chip");
      if (!dragged) return;
      event.dataTransfer.effectAllowed = "move";
      dragged.classList.add("is-dragged");
    });
    strip.addEventListener("dragover", (event) => {
      const over = event.target.closest(".slide-chip");
      if (!dragged || !over || over === dragged) return;
      event.preventDefault();
      const box = over.getBoundingClientRect();
      strip.insertBefore(dragged, event.clientX < box.left + box.width / 2 ? over : over.nextElementSibling);
    });
    strip.addEventListener("dragend", () => {
      dragged?.classList.remove("is-dragged");
      dragged = null;
      chips().forEach((chip) => files.append([...files.children].find((row) => row.dataset.file === chip.dataset.file)));
      update();
    });
  }
}
