// On-device storage using IndexedDB (the browser's built-in database).
// Data never leaves the device unless the user exports a backup.
import type { Repository, StoredData, Habit, Settings, CheckKey } from '../types.ts';

const DB_NAME = 'habit-tracker-db';
const VERSION = 1;
const STORES = ['habits', 'checks', 'settings'] as const;
type StoreName = (typeof STORES)[number];

let dbPromise: Promise<IDBDatabase> | undefined;

function openDb(): Promise<IDBDatabase> {
  if (!dbPromise) {
    dbPromise = new Promise((resolve, reject) => {
      const r = indexedDB.open(DB_NAME, VERSION);
      r.onupgradeneeded = () => {
        const db = r.result;
        if (!db.objectStoreNames.contains('habits')) db.createObjectStore('habits', { keyPath: 'id' });
        // checks: key = "<habitId>|<yyyy-mm-dd>", value = true (a missing key means "not done")
        if (!db.objectStoreNames.contains('checks')) db.createObjectStore('checks');
        if (!db.objectStoreNames.contains('settings')) db.createObjectStore('settings');
      };
      r.onsuccess = () => resolve(r.result);
      r.onerror = () => reject(r.error);
    });
  }
  return dbPromise;
}

const req = <T>(r: IDBRequest<T>): Promise<T> =>
  new Promise((res, rej) => {
    r.onsuccess = () => res(r.result);
    r.onerror = () => rej(r.error);
  });

async function write(stores: StoreName[], fn: (t: IDBTransaction) => void): Promise<void> {
  const db = await openDb();
  return new Promise((resolve, reject) => {
    const t = db.transaction(stores, 'readwrite');
    fn(t);
    t.oncomplete = () => resolve();
    t.onerror = () => reject(t.error);
    t.onabort = () => reject(t.error);
  });
}

export const indexedDbRepository: Repository = {
  async loadAll(): Promise<StoredData> {
    const db = await openDb();
    const t = db.transaction([...STORES], 'readonly');
    const [habits, checks, settings] = await Promise.all([
      req(t.objectStore('habits').getAll() as IDBRequest<Habit[]>),
      req(t.objectStore('checks').getAllKeys() as IDBRequest<CheckKey[]>),
      req(t.objectStore('settings').get('app') as IDBRequest<Settings | undefined>),
    ]);
    return { habits, checks, settings: settings ?? null };
  },

  saveHabits(habits) {
    return write(['habits'], (t) => habits.forEach((h) => t.objectStore('habits').put(h)));
  },

  deleteHabit(id) {
    return write(['habits', 'checks'], (t) => {
      t.objectStore('habits').delete(id);
      t.objectStore('checks').delete(IDBKeyRange.bound(`${id}|`, `${id}|\uffff`));
    });
  },

  setCheck(habitId, dateKey, done) {
    const key = `${habitId}|${dateKey}`;
    return write(['checks'], (t) => {
      if (done) t.objectStore('checks').put(true, key);
      else t.objectStore('checks').delete(key);
    });
  },

  saveSettings(settings) {
    return write(['settings'], (t) => t.objectStore('settings').put(settings, 'app'));
  },

  replaceAll({ habits, checks, settings }) {
    return write([...STORES], (t) => {
      STORES.forEach((s) => t.objectStore(s).clear());
      habits.forEach((h) => t.objectStore('habits').put(h));
      checks.forEach((k) => t.objectStore('checks').put(true, k));
      t.objectStore('settings').put(settings, 'app');
    });
  },
};

// Ask the browser not to evict our data when the device is low on space.
export async function requestPersistentStorage(): Promise<void> {
  try {
    if (navigator.storage?.persist && !(await navigator.storage.persisted())) await navigator.storage.persist();
  } catch {
    /* not supported: ignore */
  }
}
