// A page of a customer, shown apart (ADR 0053): a frame whose code reaches neither Linkivi, nor the token of the screen, nor the other pages.
// A page that gives no sign for 5 seconds is blocked (applications.md, rule 149).

/** The page does not answer. */
export class PageBlocked extends Error {}

export interface PageEvents {
  onError?: (message: string, line: number) => void;
  /** Told once, after `ready`. */
  onBlocked?: () => void;
}

/** The longest side of the page, in its own pixels: what is written in pixels has the same size on every screen and in the previews. */
const longSide = 1920;

const tickMs = 1000;
const silentTicks = 5;

/** What comes from the Internet is waited for this long, then the page is shown without it. */
const patienceMs = 3000;

interface Said {
  linkiviPage?: unknown;
  beat?: unknown;
  error?: unknown;
  line?: unknown;
  still?: unknown;
}

export class PageFrame {
  readonly node: HTMLIFrameElement;
  /** Once the page is drawn; fails with `PageBlocked`. */
  readonly ready: Promise<void>;
  blocked = false;
  private silent = 0;
  private readonly timer: number;
  private readonly size: ResizeObserver;
  private readonly events: PageEvents;
  private settle!: { done: () => void; fail: (error: Error) => void } | null;
  private asked: ((still: string | null) => void) | null = null;

  constructor(host: HTMLElement, text: string, events: PageEvents = {}) {
    this.events = events;
    const node = document.createElement("iframe");
    this.node = node;
    node.className = "page-frame";
    node.tabIndex = -1;
    node.setAttribute("sandbox", "allow-scripts");
    node.setAttribute("allow", "autoplay");
    node.setAttribute("referrerpolicy", "no-referrer");
    node.srcdoc = text;
    this.ready = new Promise((done, fail) => (this.settle = { done, fail }));
    this.ready.catch(() => undefined);
    node.addEventListener("load", () => this.drawn());
    window.addEventListener("message", this.hear);
    this.timer = window.setInterval(() => this.count(), tickMs);
    window.setTimeout(() => {
      if (this.silent < 2) this.drawn();
    }, patienceMs);
    this.size = new ResizeObserver(() => this.fit(host));
    host.append(node);
    this.fit(host);
    this.size.observe(host);
  }

  /** What the page shows now, or null when it does not say. */
  still(whole: boolean): Promise<string | null> {
    return new Promise((done) => {
      this.asked = done;
      window.setTimeout(() => done(null), 1000);
      this.node.contentWindow?.postMessage({ linkiviPage: "still", whole }, "*");
    });
  }

  dispose(): void {
    window.clearInterval(this.timer);
    window.removeEventListener("message", this.hear);
    this.size.disconnect();
    this.node.remove();
    this.settle?.fail(new Error("The page is gone."));
    this.settle = null;
  }

  private fit(host: HTMLElement): void {
    const width = host.clientWidth;
    const height = host.clientHeight;
    if (width === 0 || height === 0) return;
    const scale = Math.max(width, height) / longSide;
    this.node.style.width = `${width / scale}px`;
    this.node.style.height = `${height / scale}px`;
    this.node.style.transform = `scale(${scale})`;
  }

  private readonly hear = (event: MessageEvent): void => {
    const said = event.data as Said | null;
    if (event.source !== this.node.contentWindow || !said || said.linkiviPage !== 1) return;
    this.silent = 0;
    if (typeof said.error === "string") this.events.onError?.(said.error, typeof said.line === "number" ? said.line : 0);
    if (typeof said.still === "string") this.asked?.(said.still);
  };

  private drawn(): void {
    if (this.blocked) return;
    this.settle?.done();
    this.settle = null;
  }

  /** Counts its own ticks and not the time: when the whole player is late, the page is not to blame. */
  private count(): void {
    if (this.blocked || document.hidden || ++this.silent < silentTicks) return;
    this.blocked = true;
    window.clearInterval(this.timer);
    if (this.settle) {
      this.settle.fail(new PageBlocked("The page does not answer."));
      this.settle = null;
    } else {
      this.events.onBlocked?.();
    }
  }
}
