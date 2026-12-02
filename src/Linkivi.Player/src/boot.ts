// The start screen (players.md, rule 18; maquettes/attente-filtres-logo.html, decision 6): the letters of the logo rise,
// the orange dot of the last i falls on it, then a bar and « Starting… » until the code or the first content.

/** At least this long, so the animation is seen to its end. */
const shortest = 1500;
/** At most this long: past it, what is behind (the loading note) shows. */
const longest = 10000;

/** The letters of the logo: three dotless i under square dots, only the last one orange (charte « Logo »). */
export const logoLetters =
  '<span class="wm-l">l</span><span class="wm-l wm-i">ı<b class="wm-dot"></b></span><span class="wm-l">n</span>' +
  '<span class="wm-l">k</span><span class="wm-l wm-i">ı<b class="wm-dot"></b></span><span class="wm-l">v</span>' +
  '<span class="wm-l wm-i wm-last">ı<b class="wm-dot"></b></span>';

export interface Boot {
  /** The code or the first content is shown: the start screen fades out, once the animation has played. */
  ready(): void;
}

export function startBoot(message: string, version: string): Boot {
  const screen = document.createElement("section");
  screen.className = "boot-screen";
  const mark = document.createElement("span");
  mark.className = "wordmark";
  mark.setAttribute("role", "img");
  mark.setAttribute("aria-label", "Linkivi");
  mark.innerHTML = logoLetters;
  const bar = document.createElement("span");
  bar.className = "boot-bar";
  const text = document.createElement("span");
  text.className = "boot-msg";
  text.textContent = message;
  const ver = document.createElement("span");
  ver.className = "boot-ver";
  ver.textContent = version;
  screen.append(mark, bar, text, ver);
  document.body.append(screen);
  const started = Date.now();
  let done = false;
  const leave = () => {
    if (done) return;
    done = true;
    screen.classList.add("out");
    window.setTimeout(() => screen.remove(), 700);
  };
  window.setTimeout(leave, longest);
  return {
    ready() {
      window.setTimeout(leave, Math.max(0, shortest - (Date.now() - started)));
    },
  };
}
