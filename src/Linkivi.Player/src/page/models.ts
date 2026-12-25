// The models a new page starts from (applications.md, rule 141), in the language of the person.
import { t } from "../composer/dom.ts";
import { encode, type PageFile, type PagePackage } from "./document.ts";

export interface Model {
  name: string;
  page: PagePackage;
}

const logo = (bottom: string, top: string): PageFile => ({
  type: "image/svg+xml",
  data: encode(
    `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 48 52"><path fill="${top}" d="M2 24a22 22 0 0 1 44 0z"/><path fill="${bottom}" d="M2 28a22 22 0 0 0 44 0z"/></svg>`,
  ),
});

const language = () => (document.documentElement.lang.startsWith("en") ? "en-GB" : "fr");

const models: Record<string, () => Model> = {
  blank: () => ({
    name: t("JsNewName"),
    page: {
      files: {},
      html: `<h1>${t("JsTplTitle")}</h1>`,
      css: `body {
  display: grid;
  place-items: center;
}
h1 {
  font-size: 16vmin;
  font-weight: 500;
}`,
      js: "",
    },
  }),
  announcement: () => ({
    name: t("JsTplEvent"),
    page: {
      files: { "logo.svg": logo("#14213d", "#14213d") },
      html: `<!-- ${t("JsTplEdit")} -->
<section class="text">
  <img class="logo" src="logo.svg" alt="Horizon SA">
  <h1>${t("JsTplEvent")}</h1>
  <p>${t("JsTplPlace")}</p>
</section>
<section class="date">
  <span>${t("JsTplDay")}</span>
  <strong>14</strong>
  <span>${t("JsTplDate")}</span>
</section>`,
      css: `/* ${t("JsTplColors")} */
:root {
  --background: #ffd23f;
  --ink: #14213d;
}
body {
  display: grid;
  grid-template-columns: 58% 42%;
  background: var(--background);
  color: var(--ink);
}
.text {
  display: flex;
  flex-direction: column;
  padding: 8vmin;
}
.logo { width: 9vmin; }
h1 {
  margin: auto 0 4vmin;
  font-size: 18vmin;
  font-weight: 500;
  line-height: 0.95;
  letter-spacing: -0.035em;
}
p { margin: 0; font-size: 5.5vmin; }
.date {
  display: flex;
  flex-direction: column;
  justify-content: center;
  align-items: center;
  background: var(--ink);
  color: var(--background);
  font-size: 7vmin;
  animation: enter 0.7s ease-out;
}
.date strong {
  font-size: 54vmin;
  font-weight: 500;
  line-height: 0.95;
  letter-spacing: -0.06em;
}
@keyframes enter {
  from { transform: translateX(100%); }
}
/* ${t("JsTplPortrait")} */
@media (orientation: portrait) {
  body { grid-template-columns: 100%; grid-template-rows: 50% 50%; }
}`,
      js: `// ${t("JsTplNoJs")}`,
    },
  }),
  figures: () => ({
    name: t("JsTplFiguresName"),
    page: {
      files: { "logo.svg": logo("#cae9ff", "#62b6cb") },
      html: `<header>
  <h1>${t("JsTplReview")}</h1>
  <img src="logo.svg" alt="Horizon SA">
</header>
<main id="figures"></main>`,
      css: `body {
  display: flex;
  flex-direction: column;
  background: #0a2434;
  color: #fff;
}
header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 6vmin;
}
h1 { margin: 0; font-size: 8vmin; font-weight: 500; letter-spacing: -0.02em; }
header img { width: 8vmin; }
main { flex: 1; display: flex; }
article {
  flex: 1;
  display: flex;
  flex-direction: column;
  justify-content: flex-end;
  padding: 6vmin;
}
article:nth-child(1) { background: #1b4965; }
article:nth-child(2) { background: #62b6cb; color: #06202f; }
article:nth-child(3) { background: #cae9ff; color: #06202f; }
strong { font-size: 19vmin; font-weight: 500; line-height: 1; letter-spacing: -0.05em; }
span { margin-top: 2vmin; font-size: 5vmin; line-height: 1.15; }

/* ${t("JsTplPortrait")} */
@media (orientation: portrait) {
  main { flex-direction: column; }
  strong { font-size: 24vmin; }
}`,
      js: `// ${t("JsTplFigures")}
const figures = [
  { value: 98, unit: " %", text: "${t("JsTplClients")}" },
  { value: 1240, unit: "", text: "${t("JsTplVisitors")}" },
  { value: 12, unit: "", text: "${t("JsTplProjects")}" }
];

const board = document.getElementById("figures");

for (const c of figures) {
  const block = document.createElement("article");
  block.innerHTML = "<strong></strong><span>" + c.text + "</span>";
  board.append(block);
  count(block.firstChild, c);
}

// ${t("JsTplCount")}
function count(element, c) {
  const start = performance.now();
  function frame(now) {
    const share = Math.min((now - start) / 1000, 1);
    const value = Math.round(c.value * share);
    element.textContent = value.toLocaleString("${language()}") + c.unit;
    if (share < 1) requestAnimationFrame(frame);
  }
  requestAnimationFrame(frame);
}`,
    },
  }),
  welcome: () => ({
    name: t("JsTplWelcome"),
    page: {
      files: { "logo.svg": logo("#1e2243", "#1e2243") },
      html: `<img class="logo" src="logo.svg" alt="Horizon SA">
<h1>${t("JsTplWelcome")}</h1>
<div class="sun"></div>
<footer>
  <strong id="time"></strong>
  <span id="date"></span>
</footer>`,
      css: `body {
  position: relative;
  background: #f6c6b0;
  color: #1e2243;
}
.logo { position: absolute; left: 8vmin; top: 8vmin; width: 9vmin; }
h1 {
  position: absolute;
  z-index: 1;
  left: 8vmin;
  top: 21vmin;
  width: 90vmin;
  margin: 0;
  font-size: 15vmin;
  font-weight: 500;
  line-height: 1;
  letter-spacing: -0.035em;
}
.sun {
  position: absolute;
  right: 12vmin;
  bottom: calc(38% - 30vmin);
  width: 62vmin;
  height: 62vmin;
  border-radius: 50%;
  background: #e4503a;
  animation: rise 1.2s ease-out;
}
footer {
  position: absolute;
  inset: 62% 0 0 0;
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 0 8vmin;
  background: #1e2243;
  color: #fff;
}
strong { font-size: 27vmin; font-weight: 500; line-height: 1; letter-spacing: -0.05em; }
span { font-size: 6vmin; }
@keyframes rise {
  from { transform: translateY(50%); }
}
/* ${t("JsTplPortrait")} */
@media (orientation: portrait) {
  footer { flex-direction: column; justify-content: center; align-items: flex-start; gap: 3vmin; }
  strong { font-size: 34vmin; }
}`,
      js: `// ${t("JsTplClock")}
function show() {
  const now = new Date();
  document.getElementById("time").textContent =
    now.toLocaleTimeString("${language()}", { hour: "2-digit", minute: "2-digit" });
  document.getElementById("date").textContent =
    now.toLocaleDateString("${language()}", { weekday: "long", day: "numeric", month: "long" });
}
show();
setInterval(show, 1000);`,
    },
  }),
};

export function modelOf(key: string): Model {
  return (models[key] ?? models.blank)();
}
