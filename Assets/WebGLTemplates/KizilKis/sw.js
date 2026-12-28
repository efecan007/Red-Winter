// Lets the game open without internet: keeps the page and its icons. The game's big files
// (Build/) are kept by the page itself.
const KEEP = "kizilkis-page";
const PAGE = ["./", "manifest.webmanifest", "icon-180.png", "icon-512.png"];

self.addEventListener("install", event => {
  self.skipWaiting();
  event.waitUntil(caches.open(KEEP).then(box => box.addAll(PAGE.map(url => new Request(url, { cache: "reload" })))));
});

self.addEventListener("activate", event => event.waitUntil(self.clients.claim()));

self.addEventListener("fetch", event => {
  const url = new URL(event.request.url);
  if (event.request.method !== "GET" || url.origin !== location.origin || url.pathname.includes("/Build/")) return;
  event.respondWith(answer(event.request));
});

// The newest page when there is internet, the kept one when there is none (or it is very slow).
async function answer(request) {
  const box = await caches.open(KEEP);
  const name = request.mode === "navigate" ? "./" : request;
  const fresh = fetch(request.url, { cache: "no-cache" }).then(async reply => {
    if (reply.ok) await box.put(name, reply.clone());
    return reply;
  });
  const kept = await box.match(name, { ignoreSearch: true });
  if (!kept) return fresh;
  fresh.catch(() => { });
  const slow = new Promise(done => setTimeout(() => done(kept), 5000));
  return Promise.race([fresh.then(reply => reply.ok ? reply : kept, () => kept), slow]);
}
