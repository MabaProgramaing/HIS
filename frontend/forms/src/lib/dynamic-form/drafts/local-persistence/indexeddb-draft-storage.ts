import { Observable } from 'rxjs';
import type { DraftRecord, DraftStorage } from '../../../contracts/draft';

const STORE_NAME = 'drafts';

function openDatabase(databaseName: string): Observable<IDBDatabase> {
  return new Observable((subscriber) => {
    const request = indexedDB.open(databaseName, 1);

    request.onupgradeneeded = () => {
      if (!request.result.objectStoreNames.contains(STORE_NAME)) {
        request.result.createObjectStore(STORE_NAME);
      }
    };

    request.onsuccess = () => {
      subscriber.next(request.result);
      subscriber.complete();
    };

    request.onerror = () => subscriber.error(request.error);
  });
}

function runRequest<T>(db: IDBDatabase, mode: IDBTransactionMode, run: (store: IDBObjectStore) => IDBRequest<T>): Observable<T> {
  return new Observable((subscriber) => {
    const transaction = db.transaction(STORE_NAME, mode);
    const request = run(transaction.objectStore(STORE_NAME));

    request.onsuccess = () => {
      subscriber.next(request.result);
      subscriber.complete();
    };

    request.onerror = () => subscriber.error(request.error);
  });
}

/**
 * The browser-only `DraftStorage` adapter -- IndexedDB is architecture §7.7's "initial candidate"
 * for local persistence. Values must already be structured-clone-safe (plain objects/arrays/
 * primitives/dates) -- a field whose value is something richer (a class instance, a function)
 * needs its own serialization step before reaching here; this adapter does not add one.
 *
 * Not unit-tested directly in this library -- jsdom (this repo's Jest environment) does not
 * implement IndexedDB. `in-memory-draft-storage` is the fully-tested reference implementation of
 * the SAME contract; an application using this adapter verifies it in a real browser.
 */
export function createIndexedDbDraftStorage(databaseName = 'greenland-forms-drafts'): DraftStorage {
  return {
    save: (draftId, record) => new Observable((subscriber) => {
      const subscription = openDatabase(databaseName).subscribe({
        next: (db) => runRequest(db, 'readwrite', (store) => store.put(record, draftId)).subscribe(() => {
          subscriber.next(undefined);
          subscriber.complete();
        }),
        error: (error) => subscriber.error(error),
      });

      return () => subscription.unsubscribe();
    }),
    load: (draftId) => new Observable((subscriber) => {
      const subscription = openDatabase(databaseName).subscribe({
        next: (db) => runRequest<DraftRecord | undefined>(db, 'readonly', (store) => store.get(draftId)).subscribe((record) => {
          subscriber.next(record ?? null);
          subscriber.complete();
        }),
        error: (error) => subscriber.error(error),
      });

      return () => subscription.unsubscribe();
    }),
    delete: (draftId) => new Observable((subscriber) => {
      const subscription = openDatabase(databaseName).subscribe({
        next: (db) => runRequest(db, 'readwrite', (store) => store.delete(draftId)).subscribe(() => {
          subscriber.next(undefined);
          subscriber.complete();
        }),
        error: (error) => subscriber.error(error),
      });

      return () => subscription.unsubscribe();
    }),
    listByUser: (userId) => new Observable((subscriber) => {
      const subscription = openDatabase(databaseName).subscribe({
        next: (db) => runRequest<DraftRecord[]>(db, 'readonly', (store) => store.getAll()).subscribe((records) => {
          subscriber.next(records.filter((record) => record.identity.userId === userId));
          subscriber.complete();
        }),
        error: (error) => subscriber.error(error),
      });

      return () => subscription.unsubscribe();
    }),
  };
}
