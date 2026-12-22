// The measures of a Google Docs content (applications.md, rule 129): pure logic, tested with node --test.

/** A page: its image, its height for a width of 1, and the part of it shown, in shares of the page. */
export interface DocumentPage {
  url: string;
  ratio: number;
  left: number;
  top: number;
  right: number;
  bottom: number;
}

export interface DocumentShow {
  pages: readonly DocumentPage[];
  /** « scroll », « two » or « one ». */
  layout: string;
  secondsPerView: number;
  background: string;
}

/** The height of what is shown of a page, for a width of 1. */
export function shownRatio(page: DocumentPage): number {
  return (page.ratio * (page.bottom - page.top)) / (page.right - page.left);
}

/** How many pages are on the screen at once, and how many times the screen changes. */
export function viewsOf(show: DocumentShow): { perView: number; views: number } {
  const perView = show.layout === "two" ? 2 : 1;
  return { perView, views: Math.ceil(show.pages.length / perView) };
}

export interface Box {
  left: number;
  top: number;
  width: number;
  height: number;
}

/**
 * Where the pages of a view stand on a screen of this size: whole, side by side, or one above the other on a portrait screen, the group in
 * the middle. A last page alone stays in the middle, at the size of the others.
 */
export function placesOf(ratios: readonly number[], perView: number, width: number, height: number): Box[] {
  const stacked = height > width && perView > 1;
  const gap = 0.02 * (stacked ? height : width);
  const [roomWide, roomHigh] = [0.97 * width, 0.95 * height];
  const cellWide = stacked ? roomWide : (roomWide - gap * (perView - 1)) / perView;
  const cellHigh = stacked ? (roomHigh - gap * (perView - 1)) / perView : roomHigh;
  const sizes = ratios.map((ratio) => {
    const wide = Math.min(cellWide, cellHigh / ratio);
    return { width: wide, height: wide * ratio };
  });
  const gaps = gap * (sizes.length - 1);
  const [wide, high] = stacked ? [0, sizes.reduce((sum, s) => sum + s.height, gaps)] : [sizes.reduce((sum, s) => sum + s.width, gaps), 0];
  let at = stacked ? (height - high) / 2 : (width - wide) / 2;
  return sizes.map((size) => {
    const box = stacked ? { left: (width - size.width) / 2, top: at, ...size } : { left: at, top: (height - size.height) / 2, ...size };
    at += (stacked ? size.height : size.width) + gap;
    return box;
  });
}

/** How long a scrolling document stays still at its start, and as long at its end; it lasts 10 seconds at least. */
export const stillMs = 3000;

/** The order the pages of a scrolling document come in: from the one on the screen to the last, then those before it. */
export function loadingOrder(count: number, share: number): number[] {
  const from = Math.max(0, Math.min(count - 1, Math.floor(share * count) - 1));
  return Array.from({ length: count }, (_, index) => (from + index) % count);
}

/** The pages the screen shows at once when the content starts: they are ready before it comes in, the others follow. */
export function firstPages(show: DocumentShow): readonly DocumentPage[] {
  return show.pages.slice(0, show.layout === "one" ? 1 : 2);
}
