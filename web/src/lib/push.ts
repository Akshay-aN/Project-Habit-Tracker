// Reminders from the server (Web Push): this browser's subscription, kept in step with the API.
// The service worker (src/sw.ts) shows them, so they arrive even when the app is closed.
import { request, send } from './api.ts';

const toBase64Url = (buffer: ArrayBuffer): string =>
  btoa(String.fromCharCode(...new Uint8Array(buffer)))
    .replace(/\+/g, '-')
    .replace(/\//g, '_')
    .replace(/=+$/, '');

/** The page's service worker, or null where there is none (e.g. the dev server, or an old browser). */
async function serviceWorker(): Promise<ServiceWorkerRegistration | null> {
  if (!import.meta.env.PROD || !('serviceWorker' in navigator) || !('PushManager' in window)) return null;
  // On the very first visit it is still installing.
  const tooLong = new Promise<null>((resolve) => setTimeout(() => resolve(null), 10000));
  return Promise.race([navigator.serviceWorker.ready, tooLong]);
}

/**
 * Makes sure this browser gets the user's reminders. Needs notification permission. Safe to call on every
 * start, which also repairs a subscription the server has lost. Returns false if the browser has no push.
 */
export async function registerPush(): Promise<boolean> {
  const push = (await serviceWorker())?.pushManager;
  if (!push) return false;
  const { publicKey } = await request<{ publicKey: string }>('/push/key');

  let sub = await push.getSubscription();
  const usedKey = sub?.options.applicationServerKey;
  if (sub && (!usedKey || toBase64Url(usedKey) !== publicKey)) {
    // Made for another server key: messages would be refused.
    await sub.unsubscribe();
    sub = null;
  }
  sub ??= await push.subscribe({ userVisibleOnly: true, applicationServerKey: publicKey });

  const { endpoint, keys } = sub.toJSON();
  await send('PUT', '/push/devices', { endpoint, keys });
  return true;
}

/** Stops reminders on this browser: when the user turns them off or signs out. */
export async function removePush(): Promise<void> {
  if (!('serviceWorker' in navigator)) return;
  const sub = await (await navigator.serviceWorker.getRegistration())?.pushManager?.getSubscription();
  if (!sub) return;
  await send('DELETE', '/push/devices', { endpoint: sub.endpoint }).catch(console.error);
  await sub.unsubscribe();
}

/** Sends a sample reminder to all of the user's devices. Returns how many it was sent to. */
export const sendTestPush = async (): Promise<number> => (await send<{ sent: number }>('POST', '/push/test')).sent;
