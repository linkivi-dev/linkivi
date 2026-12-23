// The transition of a content in its preview (applications.md, rules 39 to 39 ter): choosing a transition or a speed, or « Revoir la
// transition », brings the next element in the way the player will, in the same time (src/Linkivi.Player/src/transition.ts). The window that
// owns the strip moves to the next element on « linkivi:next » and says how many seconds it stays. An Immich window has no large preview: nothing plays there.
{
  const field = document.querySelector("[data-transition-field]");
  const form = field?.closest("form");
  const stage = form?.querySelector("[data-look-stage]");
  const again = form?.querySelector("[data-transition-again]");
  if (stage && again) {
    const usual = { fade: 800, slide: 600, "fade-black": 1000 };
    const shares = { slow: 2, fast: 0.5 };
    const chosen = (name) => field.querySelector(`[name="${name}"]:checked`)?.value;
    let playing = null;

    // What the stage shows now, kept as it is while the stage changes under it.
    const picture = () => {
      const layer = document.createElement("div");
      layer.className = "transition-picture";
      layer.style.backgroundColor = getComputedStyle(stage).backgroundColor;
      stage.querySelectorAll(":scope > img").forEach((img) => {
        const shown = getComputedStyle(img);
        const copy = img.cloneNode();
        Object.assign(copy.style, {
          display: shown.display, objectFit: shown.objectFit, objectPosition: shown.objectPosition, transform: shown.transform, animation: "none",
        });
        layer.append(copy);
      });
      return layer;
    };

    const stop = () => {
      playing?.remove();
      playing = null;
    };

    const play = async () => {
      stop();
      const mode = chosen("Transition");
      const asked = (usual[mode] ?? 0) * (shares[chosen("TransitionSpeed")] ?? 1);
      const cover = document.createElement("div");
      cover.className = "transition-cover";
      const leaving = picture();
      cover.append(leaving);
      if (asked > 0) {
        stage.append(cover);
        playing = cover;
      }
      const next = { seconds: 0 };
      form.dispatchEvent(new CustomEvent("linkivi:next", { detail: next }));
      if (asked === 0) return;
      // At most half of the time the next element stays.
      const time = next.seconds > 0 ? Math.min(asked, next.seconds * 500) : asked;
      await stage.querySelector(".look-media")?.decode?.().catch(() => undefined);
      if (playing !== cover) return;
      const coming = picture();
      cover.append(coming);
      const run = (layer, frames) => layer.animate(frames, { duration: time, easing: "ease", fill: "both" });
      if (mode === "slide") {
        run(leaving, [{ translate: "0 0", opacity: 1 }, { translate: "-100% 0", opacity: 0 }]);
        run(coming, [{ translate: "100% 0", opacity: 0 }, { translate: "0 0", opacity: 1 }]);
      } else if (mode === "fade-black") {
        run(leaving, [{ opacity: 1 }, { opacity: 0, offset: 0.5 }, { opacity: 0 }]);
        run(coming, [{ opacity: 0 }, { opacity: 0, offset: 0.5 }, { opacity: 1 }]);
      } else {
        run(leaving, [{ opacity: 1 }, { opacity: 0 }]);
        run(coming, [{ opacity: 0 }, { opacity: 1 }]);
      }
      // The clock and not the end of the animation: a page in the background plays none.
      window.setTimeout(() => { if (playing === cover) stop(); }, time);
    };

    const follow = () => { again.disabled = chosen("Transition") === "none"; };
    again.hidden = false;
    follow();
    again.addEventListener("click", play);
    field.addEventListener("change", () => {
      follow();
      void play();
    });
    // Anything else asked of the preview is seen at once.
    form.addEventListener("click", (event) => { if (event.target.closest("[data-go], [data-panel-go]")) stop(); });
  }
}
