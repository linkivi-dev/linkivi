// The page beside its code, or in the window of a content: the new drawing takes the place of the old one once it is ready, without a flash.
import { buildPage, type BuiltPage, type PagePackage } from "./document.ts";
import { pageFonts } from "./fonts.ts";
import { PageFrame } from "./frame.ts";

export interface PreviewError {
  part: "html" | "js";
  /** From 1; 0 when the browser does not say. */
  line: number;
  message: string;
}

export class Preview {
  private readonly host: HTMLElement;
  private readonly onState: (error: PreviewError | "silent" | null) => void;
  private front: PageFrame | null = null;
  private back: PageFrame | null = null;
  private asked = 0;

  constructor(host: HTMLElement, onState: (error: PreviewError | "silent" | null) => void) {
    this.host = host;
    this.onState = onState;
  }

  async show(page: PagePackage, calm = false): Promise<void> {
    const turn = ++this.asked;
    const built = buildPage(page, { fonts: await pageFonts(), calm });
    if (turn !== this.asked) return;
    this.back?.dispose();
    let failed = false;
    const frame = new PageFrame(this.host, built.text, {
      onError: (message, line) => {
        if (failed || turn !== this.asked) return;
        failed = true;
        this.onState(placed(built, message, line));
      },
      onBlocked: () => this.silent(turn),
    });
    this.back = frame;
    frame.node.style.opacity = "0";
    try {
      await frame.ready;
    } catch {
      this.silent(turn);
      return;
    }
    if (turn !== this.asked) return;
    frame.node.style.opacity = "";
    this.front?.dispose();
    this.front = frame;
    this.back = null;
    if (!failed) this.onState(null);
  }

  /** Nothing is shown any more. */
  clear(): void {
    this.asked++;
    this.back?.dispose();
    this.front?.dispose();
    this.back = this.front = null;
  }

  /** What the page shows, for its thumbnail. */
  async still(whole: boolean): Promise<string | null> {
    return this.front && !this.front.blocked ? this.front.still(whole) : null;
  }

  /** The page is stopped: it would go on using the computer for nothing. */
  private silent(turn: number): void {
    if (turn !== this.asked) return;
    this.clear();
    this.onState("silent");
  }
}

function placed(built: BuiltPage, message: string, line: number): PreviewError {
  const inJs = line > built.jsAt;
  return { part: inJs || line === 0 ? "js" : "html", line: line === 0 ? 0 : line - (inJs ? built.jsAt : built.htmlAt), message };
}
