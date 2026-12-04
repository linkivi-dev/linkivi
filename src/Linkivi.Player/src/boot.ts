// The start screen (players.md, rule 18; maquettes/attente-filtres-logo.html, decision 6): the letters of the logo rise,
// the orange dot of the last i falls on it, then a bar and « Starting… » until the code or the first content.

/** At least this long, so the animation is seen to its end. */
const shortest = 1500;
/** At most this long: past it, what is behind (the loading note) shows. */
const longest = 10000;

/** The logo: one path per letter, round dots, only the last one orange (charte « Logo », Linkivi.Ui/Wordmark.razor). */
export const logoLetters =
  '<svg viewBox="0 0 536 149" aria-hidden="true" focusable="false"><path class="wm-l" d="M0.0 1.8L0.0 148.8L20.5 148.8L20.5 1.8Z"/><path class="wm-l" d="M59.5 44.8L59.5 148.8L79.8 148.8L79.8 44.8Z"/><path class="wm-l" d="M187.2 50.2L181.8 46.8L175.0 44.2L167.5 43.0L157.0 43.2L148.5 45.5L142.5 48.5L138.8 51.2L134.2 55.8L132.0 59.0L131.5 44.8L111.0 44.8L111.2 148.8L131.8 148.8L131.8 91.2L133.0 82.0L135.2 74.8L139.2 68.0L144.2 63.8L149.5 61.5L153.5 60.8L161.2 60.8L164.8 61.5L169.0 63.2L171.5 65.0L174.5 68.2L176.5 71.8L177.8 75.2L179.0 81.2L179.5 87.8L179.5 148.8L199.8 148.8L199.8 76.8L199.2 72.5L197.8 66.0L194.8 59.0L192.2 55.2Z"/><path class="wm-l" d="M230.2 1.8L230.2 148.8L251.0 148.8L251.0 115.2L268.0 97.2L301.2 148.8L325.2 148.8L282.8 83.2L320.2 44.8L294.2 44.8L251.2 89.0L251.0 1.8Z"/><path class="wm-l" d="M346.8 44.8L346.8 148.8L367.0 148.8L367.0 44.8Z"/><path class="wm-l" d="M388.5 44.8L430.8 148.8L448.0 148.8L487.0 53.0L490.0 44.8L468.0 45.0L439.2 122.0L411.0 45.0Z"/><path class="wm-l" d="M512.0 44.8L512.0 148.8L532.2 148.8L532.2 44.8Z"/><circle class="wm-dot" cx="69.5" cy="13.3" r="13.4"/><circle class="wm-dot" cx="357.0" cy="13.3" r="13.4"/><circle class="wm-dot wm-last" cx="522.0" cy="13.3" r="13.4"/></svg>';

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
