// Small helpers to build the composer's interface: elements, icons of the sprite, texts in the person's language.

export type Texts = Readonly<Record<string, string>>;

let texts: Texts = {};
let sprite = "/icons.svg";

export function setup(given: Texts, iconSprite: string): void {
  texts = given;
  sprite = iconSprite;
}

/** The text of `key`, with {0}, {1}… replaced; the key itself when it is missing (seen at once in a test). */
export function t(key: string, ...values: (string | number)[]): string {
  const text = texts[key] ?? key;
  return values.reduce<string>((done, value, index) => done.split(`{${index}}`).join(String(value)), text);
}

type Child = Node | string | null | undefined | false;
type Attributes = Record<string, string | number | boolean | null | undefined | EventListener>;

/** An element with its attributes (`on…` are listeners, false or null leave it out) and its children. */
export function h<K extends keyof HTMLElementTagNameMap>(tag: K, attributes: Attributes = {}, ...children: (Child | Child[])[]): HTMLElementTagNameMap[K] {
  const node = document.createElement(tag);
  for (const [name, value] of Object.entries(attributes)) {
    if (value === null || value === undefined || value === false) continue;
    if (name.startsWith("on") && typeof value === "function") {
      node.addEventListener(name.slice(2), value);
    } else if (name === "class") {
      node.className = String(value);
    } else if (name === "style") {
      node.setAttribute("style", String(value));
    } else {
      node.setAttribute(name, value === true ? "" : String(value));
    }
  }
  append(node, children);
  return node;
}

function append(node: Node, children: (Child | Child[])[]): void {
  for (const child of children) {
    if (Array.isArray(child)) append(node, child);
    else if (child !== null && child !== undefined && child !== false) node.appendChild(typeof child === "string" ? document.createTextNode(child) : child);
  }
}

const svgNs = "http://www.w3.org/2000/svg";

/** An icon of the Linkivi sprite (charte, « Icônes »), or a drawing of the composer (`glyphs`). */
export function icon(name: string, small = false): SVGSVGElement {
  const node = document.createElementNS(svgNs, "svg");
  node.setAttribute("class", small ? "i i-sm" : "i");
  node.setAttribute("aria-hidden", "true");
  node.setAttribute("focusable", "false");
  const own = glyphs[name];
  if (own) {
    node.setAttribute("viewBox", "0 0 24 24");
    node.innerHTML = own;
  } else {
    const use = document.createElementNS(svgNs, "use");
    use.setAttribute("href", `${sprite}#${name}`);
    node.append(use);
  }
  return node;
}

/** Drawings the sprite does not have (maquette compositions-editeur.html). */
const glyphs: Readonly<Record<string, string>> = {
  redo: '<path d="m15 14 5-5-5-5"/><path d="M20 9H10a6 6 0 0 0 0 12h3"/>',
  type: '<path d="M5 6V4h14v2M12 4v16M9 20h6"/>',
  shapes: '<path d="M8 3 3 11h10L8 3Z"/><circle cx="17" cy="16" r="4"/><rect x="3" y="14" width="7" height="7"/>',
  template: '<rect x="3" y="3" width="18" height="18" rx="2"/><path d="M3 9h18M9 9v12"/>',
  layers: '<path d="m12 3 9 5-9 5-9-5 9-5Z"/><path d="m3 13 9 5 9-5"/>',
  fit: '<path d="M4 9V4h5M20 9V4h-5M4 15v5h5M20 15v5h-5"/>',
  front: '<rect x="8" y="8" width="12" height="12" rx="1"/><path d="M4 16V4h12"/>',
  back: '<rect x="4" y="4" width="12" height="12" rx="1"/><path d="M20 8v12H8"/>',
  "al-l": '<path d="M4 3v18M8 8h12v3H8zM8 13h7v3H8z"/>',
  "al-c": '<path d="M12 3v18M6 8h12v3H6zM8 13h8v3H8z"/>',
  "al-r": '<path d="M20 3v18M4 8h12v3H4zM9 13h7v3H9z"/>',
  "al-t": '<path d="M3 4h18M8 8h3v12H8zM13 8h3v7h-3z"/>',
  "al-m": '<path d="M3 12h18M8 6h3v12H8zM13 8h3v8h-3z"/>',
  "al-b": '<path d="M3 20h18M8 4h3v12H8zM13 9h3v7h-3z"/>',
  "tx-l": '<path d="M4 6h16M4 12h10M4 18h13"/>',
  "tx-c": '<path d="M4 6h16M7 12h10M5 18h14"/>',
  "tx-r": '<path d="M4 6h16M10 12h10M7 18h13"/>',
  "dist-h": '<path d="M4 4v16M20 4v16M9 8h6v8H9z"/>',
  "dist-v": '<path d="M4 4h16M4 20h16M8 9h8v6H8z"/>',
  grid: '<rect x="4" y="4" width="7" height="7"/><rect x="13" y="4" width="7" height="7"/><rect x="4" y="13" width="7" height="7"/><rect x="13" y="13" width="7" height="7"/>',
  "same-w": '<path d="M4 12h16M7 9l-3 3 3 3M17 9l3 3-3 3"/>',
  "same-h": '<path d="M12 4v16M9 7l3-3 3 3M9 17l3 3 3-3"/>',
  replace: '<path d="M4 9h13l-4-4M20 15H7l4 4"/>',
  "fill-page": '<rect x="3" y="3" width="18" height="18" rx="1"/><path d="M8 8h8v8H8z"/>',
  unlock: '<rect x="5" y="11" width="14" height="9" rx="1.5"/><path d="M8 11V8a4 4 0 0 1 7.5-2"/>',
  "eye-off": '<path d="M3 3l18 18M10.6 6.1A9.9 9.9 0 0 1 12 6c6 0 10 6 10 6a17 17 0 0 1-3.2 3.7M6.6 7.6A17 17 0 0 0 2 12s4 6 10 6c1.4 0 2.7-.3 3.9-.8"/>',
  keyboard: '<rect x="2" y="6" width="20" height="12" rx="2"/><path d="M6 10h.01M10 10h.01M14 10h.01M18 10h.01M7 14h10"/>',
  "cloud-check": '<path d="M7 18a5 5 0 0 1-.6-10A6 6 0 0 1 18 9a4.5 4.5 0 0 1-.5 9H7Z"/><path d="m9.5 13 2 2 3.5-3.5"/>',
  italic: '<path d="M19 4h-9M14 20H5M15 4 9 20"/>',
};

/** Clamps `value` between `min` and `max`. */
export function clamp(value: number, min: number, max: number): number {
  return Math.min(max, Math.max(min, value));
}
