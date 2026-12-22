// A Google Docs content drawn full screen (applications.md, rule 129; ADR 0045; maquettes/applications-google.html, section 6): the same
// drawing in the player and in the back-office's preview.
import { firstPages, loadingOrder, placesOf, shownRatio, stillMs, viewsOf, type DocumentPage, type DocumentShow } from "./pages.ts";

export interface DocumentDrawing {
  show: DocumentShow;
  /** How long the content lasts, and how long ago it began. */
  totalMs: number;
  elapsedMs: number;
  source: PageSource;
  /** Whether the document is still the one to show once its first pages are there. */
  wanted: () => boolean;
}

/** Gives the image of a page once the device has it. */
export type PageSource = (url: string) => Promise<string>;

const fadeMs = 600;

function sheetOf(page: DocumentPage): { sheet: HTMLElement; image: HTMLImageElement } {
  const sheet = document.createElement("div");
  sheet.className = "document-page";
  const image = document.createElement("img");
  image.alt = "";
  image.decoding = "async";
  const [wide, high] = [page.right - page.left, page.bottom - page.top];
  image.style.width = `${100 / wide}%`;
  image.style.height = `${100 / high}%`;
  image.style.left = `${(-100 * page.left) / wide}%`;
  image.style.top = `${(-100 * page.top) / high}%`;
  sheet.append(image);
  return { sheet, image };
}

/**
 * Draws the document in `box`, which must be on the page, and moves it from where it stands until it leaves the page; true once it is there,
 * false when it is no longer wanted. Fails when one of its first pages cannot be read; the others come as soon as the device has them.
 */
export async function drawDocument(box: HTMLElement, drawing: DocumentDrawing): Promise<boolean> {
  const { show, source } = drawing;
  const began = performance.now() - drawing.elapsedMs;
  const root = document.createElement("div");
  root.className = "document";
  root.style.backgroundColor = show.background;
  const put = async (image: HTMLImageElement, url: string) => {
    image.src = await source(url);
  };

  // The first pages before anything is seen, even when the document is joined further on.
  const first = firstPages(show);
  const ready = await Promise.all(first.map((page) => source(page.url)));
  await Promise.all(ready.map((url) => Object.assign(new Image(), { src: url }).decode()));
  if (!drawing.wanted()) return false;
  box.replaceChildren(root);
  const width = box.clientWidth || window.innerWidth;
  const height = box.clientHeight || window.innerHeight;

  if (show.layout === "scroll") {
    const strip = document.createElement("div");
    strip.className = "document-strip";
    const images = show.pages.map((page) => {
      const { sheet, image } = sheetOf(page);
      sheet.style.height = `${width * shownRatio(page)}px`;
      strip.append(sheet);
      return image;
    });
    root.append(strip);
    const travel = show.pages.reduce((sum, page) => sum + width * shownRatio(page), 0) - height;
    if (travel <= 0) {
      strip.style.top = `${-travel / 2}px`;
    } else {
      const still = stillMs / drawing.totalMs;
      const from = "translate3d(0, 0, 0)";
      const to = `translate3d(0, ${-travel}px, 0)`;
      const moving = strip.animate(
        [{ transform: from }, { transform: from, offset: still }, { transform: to, offset: 1 - still }, { transform: to }],
        { duration: drawing.totalMs, fill: "both" },
      );
      moving.currentTime = performance.now() - began;
    }
    images.slice(0, ready.length).forEach((image, index) => (image.src = ready[index]));
    void (async () => {
      for (const index of loadingOrder(images.length, drawing.elapsedMs / drawing.totalMs)) {
        if (index < ready.length) continue;
        if (!root.isConnected) return;
        await put(images[index], show.pages[index].url).catch(() => undefined);
      }
    })();
    return true;
  }

  const { perView, views } = viewsOf(show);
  const viewAt = (index: number): HTMLElement => {
    const view = document.createElement("div");
    view.className = "document-view";
    const pages = show.pages.slice(index * perView, (index + 1) * perView);
    placesOf(pages.map(shownRatio), perView, width, height).forEach((place, rank) => {
      const { sheet, image } = sheetOf(pages[rank]);
      Object.assign(sheet.style, { left: `${place.left}px`, top: `${place.top}px`, width: `${place.width}px`, height: `${place.height}px` });
      if (index === 0) image.src = ready[rank];
      else void put(image, pages[rank].url).catch(() => undefined);
      view.append(sheet);
    });
    root.append(view);
    return view;
  };
  const every = show.secondsPerView * 1000;
  const now = () => Math.min(views - 1, Math.max(0, Math.floor((performance.now() - began) / every)));
  let shown = now();
  let front = viewAt(shown);
  front.classList.add("is-on");
  // The next pages wait behind, so that they are decoded when their turn comes.
  let next = shown + 1 < views ? viewAt(shown + 1) : null;
  const timer = window.setInterval(() => {
    if (!root.isConnected) {
      window.clearInterval(timer);
      return;
    }
    const index = now();
    if (index === shown) return;
    const old = front;
    front = index === shown + 1 && next ? next : viewAt(index);
    if (next && next !== front) next.remove();
    shown = index;
    front.classList.add("is-on");
    old.classList.remove("is-on");
    window.setTimeout(() => old.remove(), fadeMs + 200);
    next = shown + 1 < views ? viewAt(shown + 1) : null;
  }, 200);
  return true;
}
