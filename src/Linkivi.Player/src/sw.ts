// The service worker of the player (players.md, rule 10): the page opens again without network.
// Network first, so a new version of the player is used as soon as the server answers.

interface ExtendableEvent extends Event {
  waitUntil(work: Promise<unknown>): void;
}

interface FetchEvent extends ExtendableEvent {
  readonly request: Request;
  respondWith(response: Promise<Response>): void;
}

interface Worker {
  addEventListener(type: "install" | "activate", listener: (event: ExtendableEvent) => void): void;
  addEventListener(type: "fetch", listener: (event: FetchEvent) => void): void;
  skipWaiting(): Promise<void>;
  readonly clients: { claim(): Promise<void> };
}

const worker = self as unknown as Worker;
const shell = "linkivi-player";
// The fonts of the compositions too (compositions.md, rule 12): a composition shows without network in its own fonts.
const compositionFonts = [
  "bebas-neue-latin-400-normal.woff2",
  "ibm-plex-sans-latin-400-italic.woff2",
  "ibm-plex-sans-latin-400-normal.woff2",
  "ibm-plex-sans-latin-700-italic.woff2",
  "ibm-plex-sans-latin-700-normal.woff2",
  "jetbrains-mono-latin-400-italic.woff2",
  "jetbrains-mono-latin-400-normal.woff2",
  "jetbrains-mono-latin-700-italic.woff2",
  "jetbrains-mono-latin-700-normal.woff2",
  "merriweather-latin-400-italic.woff2",
  "merriweather-latin-400-normal.woff2",
  "merriweather-latin-700-italic.woff2",
  "merriweather-latin-700-normal.woff2",
  "montserrat-latin-400-italic.woff2",
  "montserrat-latin-400-normal.woff2",
  "montserrat-latin-700-italic.woff2",
  "montserrat-latin-700-normal.woff2",
];
const files = [
  "/player", "/player/player.js", "/player/player.css", "/fonts.css", "/fonts/ibm-plex-sans-latin-500-normal.woff2", "/composition-fonts.css",
  ...compositionFonts.map((font) => `/fonts/${font}`),
];

worker.addEventListener("install", (event) => {
  event.waitUntil(caches.open(shell).then((cache) => cache.addAll(files)).then(() => worker.skipWaiting()));
});

worker.addEventListener("activate", (event) => {
  event.waitUntil(worker.clients.claim());
});

worker.addEventListener("fetch", (event) => {
  const url = new URL(event.request.url);
  if (event.request.method !== "GET" || url.origin !== location.origin || !files.includes(url.pathname)) {
    return;
  }
  event.respondWith(fromNetwork(event.request, url.pathname).catch(() => fromCache(url.pathname)));
});

/** A server that answers with an error (a proxy in front of a stopped server: 502) counts as no network. */
async function fromNetwork(request: Request, path: string): Promise<Response> {
  const response = await fetch(request);
  if (!response.ok) {
    return (await (await caches.open(shell)).match(path)) ?? response;
  }
  await (await caches.open(shell)).put(path, response.clone());
  return response;
}

async function fromCache(path: string): Promise<Response> {
  return (await (await caches.open(shell)).match(path)) ?? Response.error();
}
