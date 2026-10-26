import { Observable, merge } from 'rxjs';
import { startWith } from 'rxjs/operators';

/** Current connectivity -- `navigator.onLine` is a best-effort signal (a browser can say "online" while actually unreachable), not a guarantee a sync will succeed. */
export function isOnline(): boolean {
  return navigator.onLine;
}

/** Emits the current state immediately, then again on every transition. */
export function onConnectivityChange(): Observable<boolean> {
  const online$ = new Observable<boolean>((subscriber) => {
    const handler = () => subscriber.next(true);
    window.addEventListener('online', handler);
    return () => window.removeEventListener('online', handler);
  });

  const offline$ = new Observable<boolean>((subscriber) => {
    const handler = () => subscriber.next(false);
    window.addEventListener('offline', handler);
    return () => window.removeEventListener('offline', handler);
  });

  return merge(online$, offline$).pipe(startWith(isOnline()));
}
