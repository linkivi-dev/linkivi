// Dessine l'image des modèles de l'application Page HTML, en français et en anglais, dans wwwroot/page-models (applications.md, règle 141).
// À relancer quand un modèle change : node scripts/images-modeles.mjs [modèle…]. Demande Playwright (NODE_PATH vers son dossier) et ffmpeg.
import { execFileSync } from "node:child_process";
import { mkdtempSync, readdirSync, readFileSync, rmSync } from "node:fs";
import { createRequire } from "node:module";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { buildPage } from "../src/Linkivi.Player/src/page/document.ts";
import { readModel } from "../src/Linkivi.Player/src/page/models.ts";

const { chromium } = createRequire(import.meta.url)("playwright");
const root = join(import.meta.dirname, "../src/Linkivi.Host/wwwroot");
const folder = join(root, "page-models");
const asked = process.argv.slice(2);
const models = asked.length > 0 ? asked : readdirSync(folder).filter((name) => name.endsWith(".html")).map((name) => name.slice(0, -5));

const fonts = [400, 500, 700]
  .map((weight) => `@font-face{font-family:"IBM Plex Sans";font-weight:${weight};src:url("data:font/woff2;base64,${readFileSync(join(root, `fonts/ibm-plex-sans-latin-${weight}-normal.woff2`), "base64")}")}`)
  .join("");

// Un mardi à 10 h 12 en Suisse : ouvert, avec une étape et des réunions en cours.
const now = new Date(Date.UTC(2027, 0, 12, 9, 12));
const clock = `{const D=Date,ahead=${now.getTime()}-D.now();Date=class extends D{constructor(...a){if(a.length)super(...a);else super(D.now()+ahead)}static now(){return D.now()+ahead}}}`;

const pictures = mkdtempSync(join(tmpdir(), "modeles-"));
const browser = await chromium.launch();
const waiting = models.flatMap((model) => ["fr", "en"].map((language) => ({ model, language })));
await Promise.all(
  Array.from({ length: 4 }, async () => {
    for (let next = waiting.shift(); next; next = waiting.shift()) {
      const { model, language } = next;
      const page = await browser.newPage({ viewport: { width: 1920, height: 1080 }, timezoneId: "Europe/Zurich" });
      page.on("pageerror", (error) => console.error(model, language, error.message));
      await page.addInitScript(clock);
      const { text } = buildPage(readModel(readFileSync(join(folder, `${model}.html`), "utf8"), language === "fr", now), { fonts });
      await page.route("http://modele/", (route) => route.fulfill({ contentType: "text/html", body: text }));
      await page.goto("http://modele/");
      await page.waitForTimeout(2500);
      const picture = join(pictures, `${model}.${language}.png`);
      await page.screenshot({ path: picture });
      await page.close();
      execFileSync("ffmpeg", ["-v", "error", "-y", "-i", picture, "-vf", "scale=640:360:flags=lanczos", "-quality", "82", join(folder, `${model}.${language}.webp`)]);
    }
  }),
);
await browser.close();
rmSync(pictures, { recursive: true });
