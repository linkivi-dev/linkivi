// The articles of a feed drawn full screen (applications.md, rules 53 and 54; maquettes/applications-flux-rss.html): one article at a
// time, the list of titles, or the title over the image; the same drawing in the player and in the back-office's preview.
import qrcode from "qrcode-generator";
import { relativeDate, type FeedTexts } from "./when.ts";

export interface FeedShow {
  presentation: string;
  articles: number;
  secondsPerArticle: number;
  image: boolean;
  summary: boolean;
  date: boolean;
  source: boolean;
  qr: boolean;
  look: string;
}

export interface FeedArticle {
  title: string;
  summary?: string | null;
  date?: string | null;
  link?: string | null;
  image?: string | null;
}

export interface FeedDrawing {
  show: FeedShow;
  title: string;
  articles: readonly FeedArticle[];
  /** The article shown (one at a time), or put forward (the list). */
  index: number;
  /** Where the picture of an article comes from (a kept file); null without picture. */
  source: (article: FeedArticle) => string | null;
  texts: FeedTexts;
  lang: string;
  now: Date;
  portrait: boolean;
}

const rssIcon = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 11a9 9 0 0 1 9 9M4 4a16 16 0 0 1 16 16"/><circle cx="5" cy="19" r="1"/></svg>';

function el(tag: string, className: string, text?: string): HTMLElement {
  const node = document.createElement(tag);
  node.className = className;
  if (text !== undefined) node.textContent = text;
  return node;
}

function badge(): HTMLElement {
  const node = el("span", "rss-src");
  node.innerHTML = rssIcon;
  return node;
}

function picture(className: string, url: string): HTMLElement {
  const node = el("span", className);
  node.style.backgroundImage = `url("${url.replace(/["\\]/g, "")}")`;
  return node;
}

function looks(look: string): string {
  return look === "light" ? "look-light" : look === "color" ? "look-brand" : "look-dark";
}

function meta(drawing: FeedDrawing, article: FeedArticle): HTMLElement {
  const { show } = drawing;
  const line = el("div", "rss-meta");
  const when = show.date ? relativeDate(article.date, drawing.now, drawing.texts, drawing.lang) : "";
  if (show.source) line.append(badge(), el("span", "", drawing.title));
  if (show.source && when) line.append(el("span", "", "·"));
  if (when) line.append(el("span", "", when));
  return line;
}

/** The QR code of the article's link, black on white; nothing without a link. */
function code(link: string | null | undefined): SVGSVGElement | null {
  if (!link || !/^https?:\/\//i.test(link)) return null;
  const qr = qrcode(0, "M");
  qr.addData(link);
  qr.make();
  const count = qr.getModuleCount();
  const size = count + 4;
  let path = "";
  for (let row = 0; row < count; row++) {
    for (let col = 0; col < count; col++) if (qr.isDark(row, col)) path += `M${col + 2} ${row + 2}h1v1h-1z`;
  }
  const node = document.createElementNS("http://www.w3.org/2000/svg", "svg");
  node.setAttribute("viewBox", `0 0 ${size} ${size}`);
  node.setAttribute("class", "rss-qr");
  node.setAttribute("shape-rendering", "crispEdges");
  node.innerHTML = `<rect width="${size}" height="${size}" fill="#fff"/><path d="${path}" fill="#0B1F3A"/>`;
  return node;
}

function steps(count: number, index: number): HTMLElement {
  const bar = el("div", "stage-steps");
  for (let k = 0; k < count; k++) bar.append(el("span", k < index ? "done" : k === index ? "on" : ""));
  return bar;
}

function article(drawing: FeedDrawing): HTMLElement {
  const item = drawing.articles[drawing.index];
  const image = drawing.show.image ? drawing.source(item) : null;
  const root = el("div", `rss rss-article ${looks(drawing.show.look)}${image ? "" : " no-img"}`);
  if (image) root.append(picture("rss-img", image));
  const text = el("div", "rss-text");
  text.append(meta(drawing, item), el("div", "rss-title", item.title));
  if (drawing.show.summary && item.summary) text.append(el("div", "rss-sum", item.summary));
  const qr = drawing.show.qr ? code(item.link) : null;
  if (qr) {
    const row = el("div", "rss-qr-row");
    row.append(qr, el("span", "", drawing.texts.FeedRead));
    text.append(row);
  }
  root.append(text);
  return root;
}

function cover(drawing: FeedDrawing): HTMLElement {
  const item = drawing.articles[drawing.index];
  const image = drawing.show.image ? drawing.source(item) : null;
  if (!image) return article(drawing);
  const root = el("div", `rss rss-cover ${looks(drawing.show.look)}`);
  const caption = el("div", "rss-cap");
  caption.append(meta(drawing, item), el("div", "rss-title", item.title));
  const qr = drawing.show.qr ? code(item.link) : null;
  if (qr) caption.append(qr);
  root.append(picture("rss-img", image), caption);
  return root;
}

function list(drawing: FeedDrawing): HTMLElement {
  const root = el("div", `rss rss-list ${looks(drawing.show.look)}`);
  const head = el("div", "rss-head");
  head.append(badge(), el("span", "", drawing.title));
  root.append(head);
  drawing.articles.forEach((item, k) => {
    const image = drawing.show.image ? drawing.source(item) : null;
    const row = el("div", `rss-item${k === drawing.index ? " is-on" : ""}${drawing.show.image ? "" : " no-thumb"}`);
    if (drawing.show.image) {
      if (image) row.append(picture("rss-thumb", image));
      else {
        const none = el("span", "rss-thumb is-none");
        none.innerHTML = rssIcon;
        row.append(none);
      }
    }
    const words = el("span", "");
    words.append(el("b", "", item.title));
    const when = drawing.show.date ? relativeDate(item.date, drawing.now, drawing.texts, drawing.lang) : "";
    const small = [when, drawing.show.source ? drawing.title : ""].filter(Boolean).join(" · ");
    if (small) words.append(el("small", "", small));
    row.append(words);
    root.append(row);
  });
  return root;
}

/** The drawing, its size in proportion to `width` (1 em = 1 % of the width, as in the mock-up). */
export function drawFeed(drawing: FeedDrawing, width: number): HTMLElement {
  const root = drawing.show.presentation === "list" ? list(drawing) : drawing.show.presentation === "cover" ? cover(drawing) : article(drawing);
  if (drawing.portrait) root.classList.add("is-portrait");
  if (drawing.show.presentation !== "list" && drawing.articles.length > 1) root.append(steps(drawing.articles.length, drawing.index));
  root.style.fontSize = `${(width / 100) * (drawing.portrait && drawing.show.presentation === "list" ? 2.3 : 1)}px`;
  return root;
}
