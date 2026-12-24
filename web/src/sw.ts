// The service worker: opens the app without internet, and shows reminders sent by the server.
// Built to dist/sw.js by vite-plugin-pwa (see vite.config.ts), which fills in the list of files to keep.
/// <reference lib="webworker" />
import { cleanupOutdatedCaches, matchPrecache, precacheAndRoute, type PrecacheEntry } from 'workbox-precaching';
import { NavigationRoute, registerRoute } from 'workbox-routing';

declare const self: ServiceWorkerGlobalScope & { __WB_MANIFEST: (PrecacheEntry | string)[] };

self.addEventListener('install', () => void self.skipWaiting());
self.addEventListener('activate', (e) => {
  // 'habit-tracker-v…' were the caches of the earlier hand-written version.
  const old = caches.keys().then((keys) => Promise.all(keys.filter((k) => k.startsWith('habit-tracker-')).map((k) => caches.delete(k))));
  e.waitUntil(old.then(() => self.clients.claim()));
});

// Pages: network first, so a new release shows at once; the saved page when offline.
// Never handle /api: /api/auth/csrf relies on a fresh Set-Cookie on each response, and a cached
// answer silently hides Set-Cookie, breaking the CSRF double-submit. (Other /api calls match no route here.)
registerRoute(
  new NavigationRoute(async ({ request }) => fetch(request).catch(async () => (await matchPrecache('index.html')) ?? Response.error()), {
    denylist: [/^\/api\//],
  })
);

// The app's own files (scripts, styles, font, icons): all saved on install, then served from there.
cleanupOutdatedCaches();
precacheAndRoute(self.__WB_MANIFEST);

self.addEventListener('push', (e) => {
  let note = { title: '⏰ Habit reminder', body: 'Time to tick off your habits.', tag: 'habit-reminder' };
  try {
    note = { ...note, ...(e.data?.json() as Partial<typeof note> | undefined) };
  } catch {
    // Not our format: browsers still require a notification for every push, so show the default.
  }
  // A new reminder replaces an unread one with the same tag; renotify makes it alert again (not in the DOM typings).
  const options: NotificationOptions & { renotify: boolean } = {
    body: note.body,
    icon: './icon-192.png',
    badge: './icon-192.png',
    tag: note.tag,
    renotify: true,
  };
  e.waitUntil(self.registration.showNotification(note.title, options));
});

self.addEventListener('notificationclick', (e) => {
  e.notification.close();
  e.waitUntil(
    self.clients.matchAll({ type: 'window', includeUncontrolled: true }).then((list) => {
      for (const c of list) if ('focus' in c) return c.focus();
      return self.clients.openWindow('./');
    })
  );
});
