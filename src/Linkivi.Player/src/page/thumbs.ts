// The pages as small pictures: drawn once they come into view, from what the page showed when it was saved. No code runs in them.
import { buildPage, type PagePackage } from "./document.ts";
import { pageFonts } from "./fonts.ts";

const width = 1920;
const height = 1080;

export function followThumbs(thumbs: readonly HTMLElement[]): void {
  if (thumbs.length === 0) return;
  const seen = new IntersectionObserver(
    (entries) =>
      entries.filter((entry) => entry.isIntersecting).forEach((entry) => {
        seen.unobserve(entry.target);
        void draw(entry.target as HTMLElement);
      }),
    { rootMargin: "200px" },
  );
  thumbs.forEach((thumb) => seen.observe(thumb));
}

async function draw(thumb: HTMLElement): Promise<void> {
  try {
    const answer = await fetch(thumb.dataset.pageThumb!, { credentials: "same-origin" });
    if (answer.ok) drawStill(thumb, (await answer.json()) as PagePackage, await pageFonts());
  } catch {
    // An empty picture: the name says what it is.
  }
}

export function drawStill(host: HTMLElement, page: PagePackage, fonts: string): void {
  const node = document.createElement("iframe");
  node.className = "page-frame";
  node.tabIndex = -1;
  node.setAttribute("sandbox", "");
  node.setAttribute("referrerpolicy", "no-referrer");
  node.srcdoc = buildPage({ ...page, html: page.still ?? page.html, js: "" }, { fonts, calm: true }).text;
  node.style.width = `${width}px`;
  node.style.height = `${height}px`;
  const fit = () => {
    // The whole page, whatever the shape of the picture.
    const scale = Math.min(host.clientWidth / width, host.clientHeight / height);
    node.style.transform = `translate(${(host.clientWidth - width * scale) / 2}px, ${(host.clientHeight - height * scale) / 2}px) scale(${scale})`;
  };
  host.replaceChildren(node);
  new ResizeObserver(fit).observe(host);
  fit();
}

