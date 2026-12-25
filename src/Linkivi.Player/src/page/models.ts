// The models a new page starts from (applications.md, rule 141): wwwroot/page-models/{model}.html. A model holds the style, the HTML and the
// script of a page, each text in both languages « {{français|English}} », and its files in « <template data-file="logo.svg"> ».
// « %day+60% » is the date in 60 days, so that a countdown always has something to count.
import { t } from "../composer/dom.ts";
import { encode, type PageFile, type PagePackage } from "./document.ts";

export const blank = "blank";

const types: Record<string, string> = { svg: "image/svg+xml" };

export function readModel(source: string, french: boolean, now: Date): PagePackage {
  const text = source
    .replace(/\{\{([^|]*?)\|([\s\S]*?)\}\}/g, (_, fr: string, en: string) => (french ? fr : en))
    .replace(/%day([+-]\d+)%/g, (_, days: string) => dateIn(now, Number(days)));
  const files: Record<string, PageFile> = {};
  let css = "";
  let js = "";
  const html = text
    .replace(/<template data-file="([^"]+)">([\s\S]*?)<\/template>/g, (_, name: string, content: string) => {
      files[name] = { type: types[name.slice(name.lastIndexOf(".") + 1)], data: encode(content) };
      return "";
    })
    .replace(/<style>([\s\S]*?)<\/style>/, (_, content: string) => {
      css = content.trim();
      return "";
    })
    .replace(/<script>([\s\S]*?)<\/script>/, (_, content: string) => {
      js = content.trim();
      return "";
    })
    .trim();
  return { html, css, js, files };
}

function dateIn(now: Date, days: number): string {
  const date = new Date(now.getFullYear(), now.getMonth(), now.getDate() + days);
  return [date.getFullYear(), String(date.getMonth() + 1).padStart(2, "0"), String(date.getDate()).padStart(2, "0")].join("-");
}

/** Where the texts to change are: in the script when the HTML has none to show. */
export function textsOf(page: PagePackage): "html" | "js" {
  const shown = page.html.replace(/<!--[\s\S]*?-->|<[^>]*>/g, "").trim();
  return page.js && !shown ? "js" : "html";
}

const blankPage = (): PagePackage => ({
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
});

/** Fails when the model cannot be reached. */
export async function modelOf(key: string): Promise<PagePackage> {
  if (key === blank) return blankPage();
  const answer = await fetch(`/page-models/${encodeURIComponent(key)}.html`);
  if (!answer.ok) throw new Error(String(answer.status));
  return readModel(await answer.text(), document.documentElement.lang.startsWith("fr"), new Date());
}
