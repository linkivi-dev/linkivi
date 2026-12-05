// The preview of a Flux RSS content in its window (applications.md, rule 53): the real articles of the checked feed, drawn by the
// player's own drawing, following the fields as they change; one article after the other, a click shows the next.
import { drawFeed, type FeedArticle, type FeedShow } from "../feed/render.ts";
import type { FeedTexts } from "../feed/when.ts";

interface FeedData {
  title: string;
  lang: string;
  texts: FeedTexts;
  articles: FeedArticle[];
}

/** « 90 », « 1:30 » → seconds; null otherwise. */
export function secondsOf(text: string): number | null {
  const parts = text.trim().split(":");
  if (parts.length > 2 || parts.some((p) => !/^\d+$/.test(p))) return null;
  return parts.reduce((total, part) => total * 60 + Number(part), 0);
}

/** « 5 × 10 s = 0:50 », « 2 × 1:30 = 3:00 ». */
export function totalOf(articles: number, seconds: number): string {
  const clock = (s: number) => `${Math.floor(s / 60)}:${String(s % 60).padStart(2, "0")}`;
  return `${articles} × ${seconds < 60 ? `${seconds} s` : clock(seconds)} = ${clock(articles * seconds)}`;
}

function showOf(form: HTMLFormElement): FeedShow {
  const value = (name: string) => (form.elements.namedItem(name) as RadioNodeList | HTMLInputElement | null)?.value ?? "";
  const on = (name: string) => (form.elements.namedItem(name) as HTMLInputElement | null)?.checked ?? false;
  return {
    presentation: value("Presentation") || "article",
    articles: Math.max(1, Math.min(20, Number(value("Articles")) || 5)),
    secondsPerArticle: secondsOf(value("Seconds")) ?? 10,
    image: on("Image"),
    summary: on("Summary"),
    date: on("Date"),
    source: on("Source"),
    qr: on("Qr"),
    look: value("Look") || "dark",
  };
}

/** The articles sent with the page, read again at each drawing: a « Vérifier » may have replaced them without reloading the page. */
function dataOf(form: HTMLFormElement): FeedData | null {
  const node = form.querySelector("[data-feed-data]");
  try {
    return node?.textContent ? (JSON.parse(node.textContent) as FeedData) : null;
  } catch {
    return null;
  }
}

function wire(stage: HTMLElement): void {
  const form = stage.closest("form");
  if (!form) return;
  let index = 0;
  let timer = 0;
  const draw = () => {
    window.clearTimeout(timer);
    if (!stage.isConnected) return;
    const show = showOf(form);
    const total = form.querySelector<HTMLElement>("[data-rss-total]");
    const template = total?.dataset.template;
    if (total && template) total.textContent = template.replace("{0}", totalOf(show.articles, show.secondsPerArticle));
    const data = dataOf(form);
    if (!data) return;
    const articles = data.articles.slice(0, show.articles);
    index = articles.length ? index % articles.length : 0;
    const portrait = stage.classList.contains("is-portrait") || !!form.querySelector('[name="preview-format"][value="portrait"]:checked');
    stage.replaceChildren(drawFeed({
      show, title: data.title, articles, index, texts: data.texts, lang: data.lang, now: new Date(), portrait,
      source: (article) => article.image ?? null,
    }, stage.clientWidth));
    timer = window.setTimeout(() => { index += 1; draw(); }, Math.min(show.secondsPerArticle, 5) * 1000);
  };
  form.addEventListener("input", draw);
  form.addEventListener("change", draw);
  stage.addEventListener("click", () => { index += 1; draw(); });
  stage.addEventListener("feed-data", draw);
  new ResizeObserver(() => draw()).observe(stage);
  draw();
}

const wired = new WeakSet<HTMLElement>();

/** Every [data-feed-preview] not yet wired. */
export function feedPreviews(): void {
  document.querySelectorAll<HTMLElement>("[data-feed-preview]").forEach((stage) => {
    if (wired.has(stage)) {
      stage.dispatchEvent(new Event("feed-data"));
      return;
    }
    wired.add(stage);
    wire(stage);
  });
}
