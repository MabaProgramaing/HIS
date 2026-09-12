import { Injectable, signal } from '@angular/core';

const STORAGE_KEY = 'his-inventory.scanner-mode';

/**
 * Whether this session is on a handheld. When on, the receiving, picking and counting pages open
 * in their scanner layout -- one scan field, big targets -- instead of the desktop one. Kept for
 * the session only: a shared handheld is picked up and put down by different people, and the
 * choice belongs to the device in hand, not to the account.
 */
@Injectable({ providedIn: 'root' })
export class ScannerModeService {
  private readonly state = signal(read());

  readonly enabled = this.state.asReadonly();

  toggle(): void {
    this.set(!this.state());
  }

  set(enabled: boolean): void {
    this.state.set(enabled);

    try {
      if (enabled) {
        sessionStorage.setItem(STORAGE_KEY, '1');
      } else {
        sessionStorage.removeItem(STORAGE_KEY);
      }
    } catch {
      // Storage may be unavailable (private mode, quota); the in-memory flag still holds for this page.
    }
  }
}

function read(): boolean {
  try {
    return sessionStorage.getItem(STORAGE_KEY) === '1';
  } catch {
    return false;
  }
}
