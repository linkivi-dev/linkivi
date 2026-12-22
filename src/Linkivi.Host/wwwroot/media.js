"use strict";
// Médiathèque (spec medias.md, rule 11): the import sends with its progress, the tiles of videos in
// conversion follow it, and the preview of a video has Linkivi's own controls. Without script, the
// import is a plain form, the page shows the progress when reloaded and the video keeps the browser's controls.

// Import: the form is sent by the script to show « Envoi… 38 % ». When every file is taken, the server
// sends to the library, which is opened; otherwise the page answered (with the reasons) replaces this one.
// In a block: the import of media.js may write the answered page into this one, which runs the scripts again.
{
  document.querySelectorAll("form[data-upload]").forEach((form) => {
    const box = form.querySelector("[data-upload-progress]");
    if (!box) return;
    const label = box.querySelector("[data-upload-label]");
    const bar = box.querySelector("[data-upload-bar]");
    const failed = box.querySelector("[data-upload-failed]");
    form.addEventListener("submit", (event) => {
      if (!form.querySelector("input[type=file]")?.files.length) return;
      event.preventDefault();
      const request = new XMLHttpRequest();
      const show = (share) => {
        const percent = Math.floor(share * 100);
        label.textContent = label.dataset.template.replace("{0}", String(percent));
        bar.style.width = `${percent}%`;
      };
      box.hidden = false;
      failed.hidden = true;
      show(0);
      form.querySelectorAll("button[type=submit]").forEach((button) => { button.disabled = true; });
      request.upload.addEventListener("progress", (e) => { if (e.lengthComputable) show(e.loaded / e.total); });
      request.addEventListener("load", () => {
        if (request.status >= 400) {
          failed.hidden = false;
          form.querySelectorAll("button[type=submit]").forEach((button) => { button.disabled = false; });
          return;
        }
        if (new URL(request.responseURL).search !== new URL(form.action || window.location.href).search) {
          window.location.replace(request.responseURL);
          return;
        }
        history.replaceState(null, "", request.responseURL);
        document.open();
        document.write(request.responseText);
        document.close();
        if (!document.querySelector("form[data-upload]")) history.replaceState(null, "", "/media");
      });
      request.addEventListener("error", () => {
        failed.hidden = false;
        form.querySelectorAll("button[type=submit]").forEach((button) => { button.disabled = false; });
      });
      request.open("POST", form.action || window.location.href);
      // Only the files the offer accepts (import.js).
      const body = new FormData(form);
      if (form.linkiviFiles) {
        body.delete("files");
        form.linkiviFiles.forEach((file) => body.append("files", file));
      }
      request.send(body);
    });
  });

  // Videos in conversion: their progress is read every 3 seconds; once one is ready (or failed), the page is
  // shown again, unless a window is open.
  const converting = Array.from(document.querySelectorAll("[data-media-state=converting]"));
  window.clearInterval(window.linkiviConversions);
  if (converting.length) {
    window.linkiviConversions = window.setInterval(async () => {
      for (const card of converting.filter((c) => c.dataset.mediaState === "converting")) {
        try {
          const response = await fetch(`/media/${card.dataset.id}/state`, { cache: "no-store" });
          if (!response.ok) continue;
          const { state, progress } = await response.json();
          if (state !== "converting") {
            card.dataset.mediaState = state;
            if (!document.querySelector(".overlay")) {
              window.clearInterval(window.linkiviConversions);
              window.location.reload();
              return;
            }
            continue;
          }
          const label = card.querySelector("[data-progress-label]");
          if (label) label.textContent = label.dataset.template.replace("{0}", String(progress));
          const bar = card.querySelector("[data-progress-bar]");
          if (bar) bar.style.width = `${progress}%`;
        } catch {
          window.linkiviDown?.();
        }
      }
    }, 3000);
  }

  // Preview of a video: play / pause, a bar to move in it, the time.
  const clockOf = (seconds) => {
    const whole = Math.floor(seconds || 0);
    return `${Math.floor(whole / 60)}:${String(whole % 60).padStart(2, "0")}`;
  };
  const setUpVideo = (stage) => {
    const video = stage.querySelector("video");
    if (!video || stage.querySelector(".video-controls")) return;
    video.controls = false;
    const controls = document.createElement("div");
    controls.className = "video-controls";
    controls.innerHTML = '<button type="button"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M8 5v14l11-7z"/></svg></button><span class="bar"><span></span></span><span class="time">0:00 / 0:00</span>';
    const [button, bar, time] = [controls.querySelector("button"), controls.querySelector(".bar"), controls.querySelector(".time")];
    const labels = { play: stage.dataset.play || "Play", pause: stage.dataset.pause || "Pause" };
    const refresh = () => {
      button.setAttribute("aria-label", video.paused ? labels.play : labels.pause);
      button.querySelector("path").setAttribute("d", video.paused ? "M8 5v14l11-7z" : "M7 5h4v14H7zM13 5h4v14h-4z");
      bar.firstElementChild.style.width = video.duration ? `${(video.currentTime / video.duration) * 100}%` : "0";
      time.textContent = `${clockOf(video.currentTime)} / ${clockOf(video.duration)}`;
    };
    button.addEventListener("click", () => (video.paused ? video.play() : video.pause()));
    video.addEventListener("click", () => (video.paused ? video.play() : video.pause()));
    bar.addEventListener("click", (event) => {
      const box = bar.getBoundingClientRect();
      if (video.duration) video.currentTime = ((event.clientX - box.left) / box.width) * video.duration;
    });
    ["play", "pause", "timeupdate", "loadedmetadata", "seeked"].forEach((name) => video.addEventListener(name, refresh));
    stage.appendChild(controls);
    refresh();
  };
  document.querySelectorAll("[data-video]").forEach(setUpVideo);
  // The viewer opened without reloading the page (viewer.js) gives its video the same controls.
  window.linkiviVideoControls = (root) => root.querySelectorAll("[data-video]").forEach(setUpVideo);
}
