import { DestroyRef, Directive, ElementRef, HostListener, inject, input, output } from '@angular/core';
import { ScanFocusService, ScanTarget, isEditable } from './scan-focus.service';

/**
 * How the wedge says a code is finished. Most Zebra DataWedge and Honeywell profiles ship with
 * Tab as the suffix, some with Enter, a few with nothing at all -- for those, silence after the
 * last key is the terminator. Enter always ends a code whatever the setting: a person typing one
 * by hand has nothing else to press.
 */
export type ScanTerminator = 'enter' | 'tab' | 'both' | 'timeout';

export const SCAN_TERMINATORS: readonly ScanTerminator[] = ['enter', 'tab', 'both', 'timeout'];

export function isScanTerminator(value: unknown): value is ScanTerminator {
  return typeof value === 'string' && (SCAN_TERMINATORS as readonly string[]).includes(value);
}

/**
 * Turns an `<input>` into the one field a keyboard-wedge scanner types into.
 *
 * A handheld with a wedge scanner (Zebra, Honeywell, ...) is a keyboard: it types the code and
 * then presses Enter or Tab, often with a configurable prefix and suffix character around it.
 * This directive reads a code on its terminator, strips the wedge's decoration, ignores the
 * double-fire some wedges produce, clears the field and emits the code -- and then keeps the field
 * focused, because a scanner cannot click. The page decides what the code means.
 *
 * Focus comes back only when nothing else editable took it: a person tapping into a quantity box
 * beside the scan field must be allowed to type there. While a dialog is open over the page the
 * refocus is paused (see ScanFocusService) and resumes when it closes.
 *
 *   <input glScanInput terminator="both" (scanned)="onScan($event)" />
 */
@Directive({
  selector: 'input[glScanInput]',
  exportAs: 'glScanInput',
  host: {
    autocomplete: 'off',
    autocapitalize: 'off',
    autocorrect: 'off',
    spellcheck: 'false',
    enterkeyhint: 'done',
  },
})
export class ScanInputDirective implements ScanTarget {
  private readonly elementRef = inject<ElementRef<HTMLInputElement>>(ElementRef);
  private readonly focusService = inject(ScanFocusService);

  /** Characters a wedge is configured to type before the code (e.g. a tab or `]`). Stripped if present. */
  readonly wedgePrefix = input<string>('');
  /** Characters typed after the code and before the terminator. Stripped if present. */
  readonly wedgeSuffix = input<string>('');
  /** A second, identical read inside this window is the wedge double-firing, not a second scan. */
  readonly debounceMs = input<number>(300);
  /** Whether the field takes focus back when it loses it to something that is not editable. */
  readonly refocus = input<boolean>(true);
  /** Which key ends a code; `both` takes Enter and Tab, `timeout` takes silence after the last key. */
  readonly terminator = input<ScanTerminator>('both');
  /** In `timeout` mode, how long after the last key the code is taken as complete. */
  readonly terminatorTimeoutMs = input<number>(50);

  /** The cleaned code, once per scan. */
  readonly scanned = output<string>();

  private lastCode: string | null = null;
  private lastAt = 0;
  private quietTimer: ReturnType<typeof setTimeout> | null = null;

  get element(): HTMLElement {
    return this.elementRef.nativeElement;
  }

  constructor() {
    this.focusService.register(this);
    inject(DestroyRef).onDestroy(() => {
      this.focusService.unregister(this);
      this.clearQuietTimer();
    });
  }

  /** Puts the caret back in the field; pages call this after an action that moved focus. */
  focus(): void {
    this.elementRef.nativeElement.focus();
  }

  /** A code read elsewhere (routed by the focus service) or typed here: same cleaning, same debounce. */
  accept(raw: string): void {
    this.clearQuietTimer();
    const code = this.clean(raw);
    this.elementRef.nativeElement.value = '';

    if (!code) {
      return;
    }

    const now = Date.now();

    if (code === this.lastCode && now - this.lastAt < this.debounceMs()) {
      return;
    }

    this.lastCode = code;
    this.lastAt = now;
    this.scanned.emit(code);
  }

  @HostListener('keydown', ['$event'])
  protected onKeydown(event: KeyboardEvent): void {
    if (event.key === 'Enter') {
      // The scan's terminator, not a form submission.
      event.preventDefault();
      event.stopPropagation();
      this.accept(this.elementRef.nativeElement.value);
      return;
    }

    if (event.key === 'Tab') {
      const mode = this.terminator();
      const takesTab = mode === 'tab' || mode === 'both';
      // An empty Tab is a person leaving the field; only a Tab after a code is the wedge's suffix.
      if (takesTab && this.clean(this.elementRef.nativeElement.value)) {
        event.preventDefault();
        event.stopPropagation();
        this.accept(this.elementRef.nativeElement.value);
      }
    }
  }

  @HostListener('input')
  protected onInput(): void {
    if (this.terminator() !== 'timeout') {
      return;
    }

    this.clearQuietTimer();
    this.quietTimer = setTimeout(() => {
      this.quietTimer = null;
      if (this.clean(this.elementRef.nativeElement.value)) {
        this.accept(this.elementRef.nativeElement.value);
      }
    }, this.terminatorTimeoutMs());
  }

  @HostListener('focus')
  protected onFocus(): void {
    this.focusService.focused(this);
  }

  @HostListener('blur', ['$event'])
  protected onBlur(event: FocusEvent): void {
    if (!this.refocus() || this.focusService.refocusPaused()) {
      return;
    }

    const next = event.relatedTarget as HTMLElement | null;

    if (next && isEditable(next)) {
      return;
    }

    // After the click that took focus has finished, so a button's own handler runs first -- and
    // so a dialog that opened on that click is seen before the field takes focus back.
    setTimeout(() => {
      if (this.focusService.refocusPaused()) {
        return;
      }
      const active = document.activeElement as HTMLElement | null;
      if (active === null || active === document.body || !isEditable(active)) {
        this.elementRef.nativeElement.focus();
      }
    });
  }

  private clearQuietTimer(): void {
    if (this.quietTimer !== null) {
      clearTimeout(this.quietTimer);
      this.quietTimer = null;
    }
  }

  private clean(raw: string): string {
    let value = raw.replace(/[\r\n\t]+$/g, '');

    const prefix = this.wedgePrefix();
    const suffix = this.wedgeSuffix();

    if (prefix && value.startsWith(prefix)) {
      value = value.slice(prefix.length);
    }

    if (suffix && value.endsWith(suffix)) {
      value = value.slice(0, -suffix.length);
    }

    return value.trim();
  }
}
