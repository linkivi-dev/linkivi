// A page written by a customer, made whole (applications.md, rules 139 to 149; ADR 0053): its three codes and its files become one text,
// which is shown apart from everything else (frame.ts). Pure logic, the same on the screen and in the back-office, tested with node --test.

export interface PageFile {
  type: string;
  /** In base 64; absent for a file that only the server holds. */
  data?: string | null;
}

export interface PagePackage {
  html: string;
  css: string;
  js: string;
  files: Record<string, PageFile>;
  /** What the page showed when it was saved, drawn in the thumbnails where its script does not run. */
  still?: string | null;
}

export interface PageOptions {
  muted?: boolean;
  /** The « @font-face » of the font of Linkivi (fonts.ts), its files inside. */
  fonts?: string;
  /** The animations are shown at their end: the preview while someone writes, the thumbnails. */
  calm?: boolean;
}

export interface BuiltPage {
  text: string;
  /** The line of the text before the first line of the HTML and of the JavaScript, to place an error. */
  htmlAt: number;
  jsAt: number;
}

/** Under the code of a page that is not a whole document; HtmlImport.cs gives the same one to a page that is downloaded. */
const base =
  '*{box-sizing:border-box}html,body{height:100%;margin:0;overflow:hidden}body{font-family:"IBM Plex Sans",system-ui,sans-serif;background:#fff}';

/** A page may name the same file many times: past this, the text stays as it is written rather than filling the memory of the device. */
const maxText = 60_000_000;

/** How often the page says that it is alive; frame.ts counts on it. */
export const beatMs = 500;

/**
 * What runs before the code of the page: it hides what the apps of the screens add to every page, says that the page is alive, tells its
 * errors, and hands over what it shows when asked, what a script drew in a canvas included.
 */
const spy = `(function(){var w=window,p=w.parent,s=function(m){m.linkiviPage=1;p.postMessage(m,"*")};
["LinkiviNative","linkiviShell"].forEach(function(n){try{Object.defineProperty(w,n,{value:undefined})}catch(e){}});
s({beat:1});setInterval(function(){s({beat:1})},${beatMs});
w.addEventListener("error",function(e){if(e.message)s({error:e.message,line:/^about:srcdoc/.test(e.filename)?e.lineno:0})});
w.addEventListener("unhandledrejection",function(e){s({error:String(e.reason&&e.reason.message||e.reason),line:0})});
w.addEventListener("message",function(e){if(e.source!==p||!e.data||e.data.linkiviPage!=="still")return;var c=document.documentElement.cloneNode(true),d=document.querySelectorAll("canvas");
c.querySelectorAll("canvas").forEach(function(n,i){try{n.style.background="url("+d[i].toDataURL("image/webp",.6)+") 0 0/100% 100%"}catch(e){}});
c.querySelectorAll("script,[data-linkivi]").forEach(function(n){n.remove()});s({still:e.data.whole?c.outerHTML:c.querySelector("body").innerHTML})})})();`;

/** A whole document, and not only what goes in its body. */
export function isWhole(html: string): boolean {
  return /<(!doctype|html|head|body)[\s>]/i.test(html);
}

/** True when the page asks for something on the Internet: it will be missing without network. */
export function usesInternet(page: PagePackage): boolean {
  return /(?:src(?:set)?=|<link[^>]*href=|url\(|fetch\(|import\b[^"'`\n]*)\s*["'`]?\s*(?:https?:)?\/\/\w/i.test(`${page.html}\n${page.css}\n${page.js}`);
}

/** In a part of a scene without sound: whatever the page plays is muted as it starts. */
const silence = `<script data-linkivi>(function(){var P=HTMLMediaElement.prototype,play=P.play;P.play=function(){this.muted=true;return play.apply(this,arguments)};
["play","volumechange"].forEach(function(n){document.addEventListener(n,function(e){if(!e.target.muted)e.target.muted=true},true)})})()</script>`;

export function buildPage(page: PagePackage, options: PageOptions = {}): BuiltPage {
  const files = new Files(page.files);
  const whole = isWhole(page.html);
  const styles = `${(options.fonts ?? "").replace(/\s*\n\s*/g, " ")}${whole ? "" : base}`;
  const calm = options.calm ? "*,*::before,*::after{animation-delay:-60s!important;transition:none!important}" : "";
  const first = `<script data-linkivi>${spy.replace(/\n/g, "")}</script>${options.muted ? silence.replace(/\n/g, "") : ""}<style data-linkivi>${styles}</style>${calm ? `<style data-linkivi>${calm}</style>` : ""}`;
  const css = page.css.trim() ? `<style data-linkivi>${files.inside(page.css, "", "css").replace(/<\/style/gi, "<\\/style")}</style>` : "";
  const js = files.inside(page.js, "", "js").replace(/<\/(script)/gi, "<\\/$1").replace(/<!--/g, "<\\!--");
  const html = files.inside(page.html, "", "html");

  let head: string;
  let body: string;
  if (whole) {
    const at = headOf(html);
    const opened = html.slice(0, at) + first;
    const rest = html.slice(at);
    const close = rest.search(/<\/head\s*>/i);
    const styled = close >= 0 ? rest.slice(0, close) + css + rest.slice(close) : css + rest;
    head = opened;
    body = styled;
  } else {
    head = `<!DOCTYPE html><html><head><meta charset="utf-8">${first}${css}</head><body>\n`;
    body = `${html}\n`;
  }
  const end = whole ? lastBodyEnd(body) : body.length;
  const before = `${head}${body.slice(0, end)}${js.trim() ? "\n<script data-linkivi>\n" : ""}`;
  return {
    text: `${before}${js.trim() ? `${js}\n</script>` : ""}${body.slice(end)}${whole ? "" : "</body></html>"}`,
    htmlAt: whole ? 0 : linesOf(head),
    jsAt: linesOf(before),
  };
}

/** The addresses of the files put back in a text taken from the page: `still` holds « logo.svg », not the picture again. */
export function fold(text: string, page: PagePackage): string {
  let folded = text;
  for (const [path, file] of Object.entries(page.files)) {
    if (file.data) folded = folded.split(`data:${file.type};base64,${file.data}`).join(path);
  }
  return folded;
}

function linesOf(text: string): number {
  return text.split("\n").length - 1;
}

/** Where the head of a whole document begins; what is before it stays, so that the browser reads the page as it was written. */
function headOf(html: string): number {
  for (const tag of [/<head(?:\s[^>]*)?>/i, /<html(?:\s[^>]*)?>/i, /<!doctype[^>]*>/i]) {
    const found = tag.exec(html);
    if (found) return found.index + found[0].length;
  }
  return 0;
}

function lastBodyEnd(html: string): number {
  const at = html.toLowerCase().lastIndexOf("</body");
  return at >= 0 ? at : html.length;
}

type Kind = "html" | "css" | "js";

const kinds: Record<string, Kind> = {
  "text/html": "html",
  "image/svg+xml": "html",
  "application/xml": "html",
  "text/css": "css",
  "text/javascript": "js",
  "application/json": "js",
};

/** The files of a page, each named in the code being replaced by its content: a page shown apart has no address to fetch them from. */
class Files {
  private readonly files: Record<string, PageFile>;
  private readonly made = new Map<string, string>();
  private readonly open = new Set<string>();
  private length = 0;

  constructor(files: Record<string, PageFile>) {
    this.files = files;
  }

  /** `text`, found in the folder `folder`, with its files inside. */
  inside(text: string, folder: string, kind: Kind): string {
    if (Object.keys(this.files).length === 0) return text;
    const put = (whole: string, path: string, around: (address: string) => string): string => {
      const address = this.address(path, folder, kind);
      return address === null ? whole : around(address);
    };
    let out = text.replace(/(["'`])([^"'`<>\n]{1,300})\1/g, (whole: string, quote: string, path: string) =>
      put(whole, path, (address) => quote + address + quote),
    );
    if (kind !== "js") {
      out = out.replace(/url\(\s*([^"'()\s]{1,300})\s*\)/g, (whole: string, path: string) => put(whole, path, (address) => `url("${address}")`.replace(/"/g, kind === "css" ? '"' : "'")));
    }
    if (kind === "html") {
      out = out.replace(/(\ssrcset\s*=\s*)(["'])([^"']{1,4000})\2/gi, (_, name: string, quote: string, list: string) => name + quote + this.list(list, folder) + quote);
      out = out.replace(/(\s(?:src|href|poster|data)\s*=\s*)([^"'\s<>]{1,300})(?=[\s>])/gi, (whole: string, name: string, path: string) =>
        put(whole, path, (address) => `${name}"${address}"`),
      );
    }
    return out;
  }

  /** « photo.png 1x, photo-2.png 2x »; an address with its content inside holds a comma, but no space. */
  private list(list: string, folder: string): string {
    return list
      .split(/,\s+|,$/)
      .map((entry) => {
        const [path, ...size] = entry.trim().split(/\s+/);
        return [this.address(path, folder, "html") ?? path, ...size].join(" ");
      })
      .join(", ");
  }

  private address(written: string, folder: string, kind: Kind): string | null {
    const path = this.find(written, folder) ?? (kind === "js" && folder ? this.find(written, "") : null);
    if (path === null || this.open.has(path)) return null;
    let address = this.made.get(path);
    if (address === undefined) {
      const file = this.files[path];
      const inner = kinds[file.type];
      let data = file.data ?? "";
      if (inner) {
        this.open.add(path);
        const text = decode(data);
        const filled = this.inside(text, path.slice(0, path.lastIndexOf("/") + 1), inner);
        if (filled !== text) data = encode(filled);
        this.open.delete(path);
      }
      address = `data:${file.type};base64,${data}`;
      this.made.set(path, address);
    }
    if (this.length + address.length > maxText) return null;
    this.length += address.length;
    return address;
  }

  /** The file that « ../images/logo.svg?v=2 » names from `folder`. */
  private find(written: string, folder: string): string | null {
    let clean = written.trim().replace(/[?#].*$/, "");
    if (!clean || /^(?:[a-z][a-z0-9+.-]*:|\/\/)/i.test(clean)) return null;
    try {
      clean = decodeURIComponent(clean);
    } catch {
      // A name with a real « % ».
    }
    const parts: string[] = [];
    for (const part of (clean.startsWith("/") ? clean : folder + clean).split("/")) {
      if (part === "..") parts.pop();
      else if (part !== "" && part !== ".") parts.push(part);
    }
    const path = parts.join("/");
    return Object.prototype.hasOwnProperty.call(this.files, path) ? path : null;
  }
}

function decode(data: string): string {
  return new TextDecoder().decode(Uint8Array.from(atob(data), (c) => c.charCodeAt(0)));
}

export function encode(text: string): string {
  let bytes = "";
  for (const byte of new TextEncoder().encode(text)) bytes += String.fromCharCode(byte);
  return btoa(bytes);
}
