// Service worker of the back-office (interface.md, rule 4): when a page is opened or reloaded while the server does not
// answer, the waiting page is shown in place of the browser's error page. It keeps no data, only the waiting page and the
// files it needs. The player has its own (/player-sw.js).
const store = "linkivi-waiting";
const kept = [
  "/waiting",
  "/app.css",
  "/fonts.css",
  "/reconnect.css",
  "/reconnect.js",
  "/fonts/ibm-plex-sans-latin-400-normal.woff2",
  "/fonts/ibm-plex-sans-latin-500-normal.woff2",
];

self.addEventListener("install", (event) => {
  event.waitUntil(
    caches
      .open(store)
      .then((cache) => cache.addAll(kept))
      .then(() => self.skipWaiting()),
  );
});

self.addEventListener("activate", (event) => {
  event.waitUntil(self.clients.claim());
});

self.addEventListener("fetch", (event) => {
  const url = new URL(event.request.url);
  if (url.origin !== self.location.origin || url.pathname.startsWith("/player")) return;
  if (event.request.mode === "navigate") {
    event.respondWith(page(event.request));
  } else if (event.request.method === "GET" && kept.includes(url.pathname)) {
    event.respondWith(fresh(event.request, url.pathname).catch(() => cached(url.pathname)));
  }
});

// A proxy answers 502 or 503 while the application restarts: the waiting page is shown then too.
async function page(request) {
  try {
    const response = await fetch(request);
    return response.status >= 502 && response.status <= 504 ? await cached("/waiting") : response;
  } catch {
    return cached("/waiting");
  }
}

// The file from the server when it gives it, else the one kept: a proxy answering 502 must not stand for a style sheet.
async function fresh(request, path) {
  const response = await fetch(request);
  if (!response.ok) return (await (await caches.open(store)).match(path)) ?? response;
  await (await caches.open(store)).put(path, response.clone());
  return response;
}

async function cached(path) {
  return (await (await caches.open(store)).match(path)) ?? Response.error();
}
