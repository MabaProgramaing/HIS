import { DestroyRef, Injectable, inject, signal } from '@angular/core';

/** What the focus service needs from a scan field: where it is, how to focus it, and how to hand it a code. */
export interface ScanTarget {
  readonly element: HTMLElement;
  focus(): void;
  accept(code: string): void;
}

/** A wedge types faster than any thumb: keys closer together than this, four or more in a row, are a scan. */
export const WEDGE_MAX_GAP_MS = 35;
export const WEDGE_MIN_LENGTH = 4;

const DIALOG_SELECTOR = '[role="dialog"], [role="alertdialog"]';

/**
 * Keeps a keyboard-wedge scan going to the right field when a dialog opens over a scanner page
 * (HIS-050). A PrimeNG dialog or confirm takes focus on open; the scan field's own refocus must
 * not fight it (the operator may need to type a reason in the dialog), so refocus is paused while
 * one is open and the field gets focus back the moment it closes. A hardware scan fired while the
 * dialog is open is recognised by its speed -- a run of keys closer than a thumb can manage --
 * and is routed to a scan field inside the dialog if there is one, or otherwise struck from
 * wherever it landed and answered with a beep; it is never left in an unrelated input.
 *
 * Dialogs are detected by watching the document for `[role=dialog]` / `[role=alertdialog]`
 * panels (what PrimeNG renders only while a dialog is visible), so no dialog service has to be
 * told about the scanner.
 */
@Injectable({ providedIn: 'root' })
export class ScanFocusService {
  private readonly _dialogOpen = signal(false);
  /** True while a dialog panel is in the document. */
  readonly dialogOpen = this._dialogOpen.asReadonly();

  private targets: ScanTarget[] = [];
  /** The field that had focus on the page under the dialog; gets it back on close. */
  private pageTarget: ScanTarget | null = null;

  private burst: { target: EventTarget | null; chars: string; lastAt: number } = { target: null, chars: '', lastAt: 0 };
  private audio: AudioContext | null = null;

  constructor() {
    if (typeof MutationObserver === 'function' && typeof document !== 'undefined') {
      const observer = new MutationObserver(() => this.refresh());
      observer.observe(document.body, { childList: true, subtree: true });
      const onKeydown = (event: KeyboardEvent) => this.intercept(event);
      document.addEventListener('keydown', onKeydown, true);
      inject(DestroyRef).onDestroy(() => {
        observer.disconnect();
        document.removeEventListener('keydown', onKeydown, true);
      });
      this.refresh();
    }
  }

  /** A scan field announcing itself; the one focused outside a dialog is the one restored on close. */
  register(target: ScanTarget): void {
    if (!this.targets.includes(target)) this.targets.push(target);
  }

  unregister(target: ScanTarget): void {
    this.targets = this.targets.filter((t) => t !== target);
    if (this.pageTarget === target) this.pageTarget = null;
  }

  /** Called by a field when it gains focus: remembered as the page's field unless it sits inside the open dialog. */
  focused(target: ScanTarget): void {
    if (!this.insideDialog(target.element)) this.pageTarget = target;
  }

  /** Whether a field should hold off taking focus back right now. */
  refocusPaused(): boolean {
    return this._dialogOpen();
  }

  private refresh(): void {
    const wasOpen = this._dialogOpen();
    const open = Array.from(document.querySelectorAll<HTMLElement>(DIALOG_SELECTOR))
      .some((panel) => !panel.tagName.includes('-') && !panel.hidden && panel.getAttribute('aria-hidden') !== 'true');
    if (open === wasOpen) return;
    this._dialogOpen.set(open);
    if (!open) {
      this.burst = { target: null, chars: '', lastAt: 0 };
      // After the dialog's own close handling has moved focus (usually to the trigger button).
      setTimeout(() => {
        const active = document.activeElement as HTMLElement | null;
        if (this.pageTarget && (!active || active === document.body || !isEditable(active))) this.pageTarget.focus();
      });
    }
  }

  private intercept(event: KeyboardEvent): void {
    if (!this._dialogOpen()) return;
    const target = event.target as HTMLElement | null;
    if (!target || target.hasAttribute('glscaninput')) return;

    const now = Date.now();
    if (event.key.length === 1 && !event.ctrlKey && !event.metaKey && !event.altKey) {
      const continues = this.burst.target === target && now - this.burst.lastAt <= WEDGE_MAX_GAP_MS;
      this.burst = { target, chars: continues ? this.burst.chars + event.key : event.key, lastAt: now };
      return;
    }

    if (event.key !== 'Enter' && event.key !== 'Tab') return;

    const isScan = this.burst.target === target && this.burst.chars.length >= WEDGE_MIN_LENGTH && now - this.burst.lastAt <= WEDGE_MAX_GAP_MS;
    const code = this.burst.chars;
    this.burst = { target: null, chars: '', lastAt: 0 };
    if (!isScan) return;

    event.preventDefault();
    event.stopImmediatePropagation();
    strike(target, code);

    const dialogField = this.targets.find((t) => this.insideDialog(t.element));
    if (dialogField) {
      dialogField.focus();
      dialogField.accept(code);
    } else {
      this.beep();
    }
  }

  private insideDialog(element: HTMLElement): boolean {
    return element.closest(DIALOG_SELECTOR) !== null;
  }

  /** A low tone: the scan went nowhere. Best-effort; a browser without audio stays quiet. */
  beep(): void {
    try {
      const Ctor = window.AudioContext ?? (window as unknown as { webkitAudioContext?: typeof AudioContext }).webkitAudioContext;
      if (!Ctor) return;
      this.audio ??= new Ctor();
      const oscillator = this.audio.createOscillator();
      const gain = this.audio.createGain();
      oscillator.type = 'square';
      oscillator.frequency.value = 320;
      gain.gain.value = 0.05;
      oscillator.connect(gain);
      gain.connect(this.audio.destination);
      oscillator.start();
      oscillator.stop(this.audio.currentTime + 0.15);
    } catch {
      // No audio device, or the context could not start; the code was still kept out of the field.
    }
  }
}

/** Removes the characters a wedge typed into a field that was never meant to receive them. */
function strike(target: HTMLElement, code: string): void {
  if (target instanceof HTMLInputElement || target instanceof HTMLTextAreaElement) {
    if (target.value.endsWith(code)) {
      target.value = target.value.slice(0, -code.length);
      target.dispatchEvent(new Event('input', { bubbles: true }));
    }
  } else if (target.isContentEditable && target.textContent?.endsWith(code)) {
    target.textContent = target.textContent.slice(0, -code.length);
  }
}

export function isEditable(element: HTMLElement): boolean {
  const tag = element.tagName;
  return tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT' || element.isContentEditable;
}
