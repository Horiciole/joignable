// Joignable : service worker minimal (JOI-047).
// Met en cache la coque statique (styles, script, police, icônes) et une page « Pas de connexion ».
// Aucune page HTML de l’application n’est mise en cache : elles contiennent des données personnelles.
"use strict";

const CACHE = "joignable-coque-v2";
const OFFLINE = "/hors-ligne.html";
const SHELL = [OFFLINE, "/css/site.css", "/js/site.js", "/fonts/figtree-latin.woff2", "/img/icon.svg", "/manifest.webmanifest"];

self.addEventListener("install", (event) => {
  event.waitUntil(caches.open(CACHE).then((cache) => cache.addAll(SHELL)).then(() => self.skipWaiting()));
});

self.addEventListener("activate", (event) => {
  event.waitUntil(
    caches.keys()
      .then((keys) => Promise.all(keys.filter((key) => key !== CACHE).map((key) => caches.delete(key))))
      .then(() => self.clients.claim()));
});

self.addEventListener("fetch", (event) => {
  const request = event.request;
  if (request.method !== "GET") {
    return;
  }

  const url = new URL(request.url);
  if (url.origin !== self.location.origin) {
    return;
  }

  // Pages : toujours le réseau ; hors connexion, la page d’explication.
  if (request.mode === "navigate") {
    event.respondWith(fetch(request).catch(() => caches.match(OFFLINE)));
    return;
  }

  // Ressources statiques (noms versionnés) : le cache d’abord.
  if (/^\/(css|js|fonts|img)\//.test(url.pathname)) {
    event.respondWith(
      caches.match(request).then((cached) => cached || fetch(request).then((response) => {
        if (response.ok) {
          const copy = response.clone();
          caches.open(CACHE).then((cache) => cache.put(request, copy));
        }
        return response;
      })));
  }
});
