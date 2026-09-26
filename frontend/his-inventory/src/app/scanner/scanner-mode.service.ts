import { Injectable, signal } from '@angular/core';
import { ScanTerminator, isScanTerminator } from '@greenland/his-shared';

const STORAGE_KEY = 'his-inventory.scanner-mode';
const TERMINATOR_KEY = 'his-inventory.scanner-terminator';

/**
 * Whether this session is on a handheld. When on, the receiving, picking and counting pages open
 * in their scanner layout -- one scan field, big targets -- instead of the desktop one. Kept for
 * the session only: a shared handheld is picked up and put down by different people, and the
 * choice belongs to the device in hand, not to the account.
 *
 * Beside it, how this device's wedge ends a code (HIS-050): Enter, Tab, either, or silence for a
 * wedge with no suffix. Also the device's, for the same reason, and kept next to the flag.
 */
@Injectable({ providedIn: 'root' })
export class ScannerModeService {
  private readonly state = signal(read());
  private readonly terminatorState = signal<ScanTerminator>(readTerminator());

  readonly enabled = this.state.asReadonly();
  readonly terminator = this.terminatorState.asReadonly();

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

  setTerminator(terminator: ScanTerminator): void {
    this.terminatorState.set(terminator);

    try {
      sessionStorage.setItem(TERMINATOR_KEY, terminator);
    } catch {
      // As above: the in-memory choice still holds for this page.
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

function readTerminator(): ScanTerminator {
  try {
    const stored = sessionStorage.getItem(TERMINATOR_KEY);
    return isScanTerminator(stored) ? stored : 'both';
  } catch {
    return 'both';
  }
}
