// The « Flux RSS » element of a composition (compositions.md, rule 11 ter; maquettes/applications-flux-rss.html, C1 to C4): the list of
// titles, one article at a time, or the titles running on one line, written in the element's font, size, colour and alignment.
import { relativeDate, type FeedTexts } from "../feed/when.ts";
import type { FeedArticle } from "../feed/render.ts";
import { fonts, type Element } from "./page.ts";

/** What the element knows of its feed: its articles (pictures already at a usable address), being read, a wrong address, or nothing. */
export interface FeedState {
  status: "found" | "loading" | "wrong" | "empty";
  title: string;
  articles: readonly FeedArticle[];
}

export interface RssDrawing {
  /** The state of the element's feed; absent, the element shows grey lines (thumbnails). */
  feed?: (el: Element) => FeedState;
  /** Nothing moves: the first article, the line from its start (composer). */
  still?: boolean;
  texts?: Partial<FeedTexts> & { FeedToCheck?: string };
  lang?: string;
}

const rssPath = '<path d="M4 11a9 9 0 0 1 9 9M4 4a16 16 0 0 1 16 16"/><circle cx="5" cy="19" r="1"/>';
const frenchDates: FeedTexts = { FeedNow: "à l’instant", FeedMinutes: "il y a {0} min", FeedHours: "il y a {0} h", FeedYesterday: "hier", FeedRead: "" };
const speeds: Readonly<Record<string, number>> = { slow: 2, normal: 3.5, fast: 5.5 };

function part(tag: string, css: string, text?: string): HTMLElement {
  const node = document.createElement(tag);
  node.style.cssText = css;
  if (text !== undefined) node.textContent = text;
  return node;
}

function badge(size: number): HTMLElement {
  const node = part("span", `display:inline-grid;place-items:center;flex:none;width:${size}px;height:${size}px;border-radius:50%;background:#F2541B;`);
  node.innerHTML = `<svg viewBox="0 0 24 24" style="width:60%;height:60%;fill:none;stroke:#fff;stroke-width:2.6;stroke-linecap:round">${rssPath}</svg>`;
  return node;
}

function picture(url: string, css: string): HTMLElement {
  const node = part("span", `display:block;background:center / cover no-repeat;${css}`);
  node.style.backgroundImage = `url("${url.replace(/["\\]/g, "")}")`;
  return node;
}

function words(el: Element, drawing: RssDrawing, feed: FeedState, article: FeedArticle): string {
  const when = el.showDate ? relativeDate(article.date, new Date(), { ...frenchDates, ...drawing.texts }, drawing.lang ?? "fr") : "";
  return [when, el.showSource ? feed.title : ""].filter(Boolean).join(" · ");
}

function list(box: HTMLElement, el: Element, drawing: RssDrawing, feed: FeedState, size: number): void {
  box.style.flexDirection = "column";
  box.style.gap = `${size * 0.6}px`;
  feed.articles.forEach((article) => {
    const item = part("div", `display:flex;align-items:center;gap:${size * 0.6}px;min-width:0;`);
    if (el.showImage) item.append(article.image ? picture(article.image, `flex:none;width:${size * 3.2}px;aspect-ratio:16/10;border-radius:${size * 0.15}px;`)
      : part("span", `flex:none;width:${size * 3.2}px;aspect-ratio:16/10;border-radius:${size * 0.15}px;background:rgba(127,127,127,.25);`));
    const text = part("span", "flex:1;min-width:0;");
    text.append(part("b", "display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:2;overflow:hidden;font-weight:500;line-height:1.2;", article.title));
    const small = words(el, drawing, feed, article);
    if (small) text.append(part("small", `display:block;font-size:${size * 0.7}px;opacity:.7;margin-top:${size * 0.15}px;`, small));
    if (el.showSummary && article.summary) text.append(part("span", `display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:2;overflow:hidden;font-size:${size * 0.6}px;opacity:.85;margin-top:${size * 0.15}px;`, article.summary));
    item.append(text);
    box.append(item);
  });
}

function article(box: HTMLElement, el: Element, drawing: RssDrawing, feed: FeedState, size: number): void {
  const tall = el.h > el.w * 0.8;
  const pages = feed.articles.map((item) => {
    const page = part("div", `position:absolute;inset:0;display:flex;flex-direction:${tall ? "column" : "row"};gap:${size * 0.8}px;padding:${size * 0.6}px;`);
    if (el.showImage && item.image) page.append(picture(item.image, `flex:none;${tall ? "height:45%" : "width:45%"};border-radius:${size * 0.2}px;`));
    const text = part("div", `flex:1;min-width:0;display:flex;flex-direction:column;justify-content:center;gap:${size * 0.4}px;overflow:hidden;`);
    const small = words(el, drawing, feed, item);
    if (small) text.append(part("div", `font-size:${size * 0.7}px;opacity:.75;`, small));
    text.append(part("div", `font-size:${size * 1.5}px;font-weight:500;line-height:1.15;`, item.title));
    if (el.showSummary && item.summary) text.append(part("div", `font-size:${size * 0.8}px;line-height:1.4;opacity:.85;`, item.summary));
    page.append(text);
    return page;
  });
  box.style.padding = "0";
  let index = 0;
  const show = () => box.replaceChildren(pages[index]!);
  show();
  if (drawing.still || pages.length < 2) return;
  const timer = window.setInterval(() => {
    if (!box.isConnected) {
      window.clearInterval(timer);
      return;
    }
    index = (index + 1) % pages.length;
    show();
  }, Math.max(1, el.seconds ?? 10) * 1000);
}

function ticker(box: HTMLElement, el: Element, drawing: RssDrawing, feed: FeedState, size: number): void {
  box.style.alignItems = "center";
  box.style.whiteSpace = "nowrap";
  const run = part("span", `display:inline-flex;align-items:center;gap:${size * 0.6}px;flex:none;`);
  if (el.showSource) run.append(badge(size * 1.1), part("b", "font-weight:500;", feed.title));
  feed.articles.forEach((item, k) => {
    if (k > 0 || el.showSource) run.append(part("span", "opacity:.5;", "•"));
    const when = el.showDate ? words({ ...el, showSource: false }, drawing, feed, item) : "";
    if (when) run.append(part("span", `opacity:.7;font-size:${size * 0.75}px;`, when));
    run.append(part("span", "", item.title));
  });
  box.append(run);
  if (drawing.still) return;
  requestAnimationFrame(() => {
    const from = box.clientWidth;
    const length = run.offsetWidth;
    const pixelsPerSecond = size * (speeds[el.speed ?? "normal"] ?? speeds.normal!);
    run.animate([{ transform: `translateX(${from}px)` }, { transform: `translateX(${-length}px)` }],
      { duration: ((from + length) / pixelsPerSecond) * 1000, iterations: Infinity });
  });
}

/** Grey lines where the articles go: no feed known yet; crossed with « Flux à vérifier » for a wrong address (rule 11 ter). */
function placeholder(node: HTMLElement, el: Element, wrong: string | null): void {
  const unit = Math.min(el.w, el.h);
  const box = part("div", `position:absolute;inset:0;overflow:hidden;display:grid;place-items:center;${wrong ? "border:2px dashed rgba(127,127,127,.7);" : ""}`);
  const lines = part("div", "position:absolute;inset:8% 6%;display:flex;flex-direction:column;justify-content:space-between;opacity:.25;");
  for (const width of [60, 100, 85, 100, 70]) lines.append(part("i", `display:block;height:9%;width:${width}%;border-radius:4px;background:#7f8a99;`));
  box.append(lines);
  if (wrong) {
    box.append(part("span", "position:absolute;left:-10%;right:-10%;top:50%;height:3px;background:rgba(200,55,45,.9);transform:rotate(-20deg);"));
    const pill = part("span", `position:relative;display:inline-flex;align-items:center;gap:.5em;padding:.35em .9em;border-radius:999px;background:#C8372D;color:#fff;font:500 ${Math.max(14, unit * 0.08)}px "IBM Plex Sans",sans-serif;`, "");
    pill.append(badge(Math.max(14, unit * 0.08)), document.createTextNode(wrong));
    box.append(pill);
  } else {
    box.append(badge(Math.max(16, unit * 0.18)));
  }
  node.append(box);
}

/** Fills the element's box with what its feed gives; nothing on the screen while the feed has no article. */
export function rss(node: HTMLElement, el: Element, drawing: RssDrawing): void {
  const feed = drawing.feed?.(el);
  if (!feed || feed.status === "loading") return placeholder(node, el, null);
  if (feed.status === "wrong") return placeholder(node, el, drawing.texts?.FeedToCheck ?? "Flux à vérifier");
  if (feed.status === "empty" || feed.articles.length === 0) return;
  const font = fonts[el.font ?? "plex"] ?? fonts.plex;
  const size = el.size ?? 40;
  const box = part("div", `position:absolute;inset:0;overflow:hidden;display:flex;padding:${size * 0.5}px;box-sizing:border-box;` +
    `font-family:${font.family};font-size:${size}px;line-height:1.2;color:${/^#[0-9A-Fa-f]{6}$/.test(el.color ?? "") ? el.color : "#0B1F3A"};` +
    `text-align:${el.align === "center" || el.align === "right" ? el.align : "left"};background:${/^#[0-9A-Fa-f]{6}$/.test(el.fill ?? "") ? el.fill : "transparent"};`);
  const articles = { ...feed, articles: feed.articles.slice(0, Math.max(1, Math.min(20, el.count ?? 5))) };
  if (el.pres === "article") article(box, el, drawing, articles, size);
  else if (el.pres === "ticker") ticker(box, el, drawing, articles, size);
  else list(box, el, drawing, articles, size);
  node.append(box);
}
