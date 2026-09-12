import { Directive, ElementRef, HostListener, inject, input, output } from '@angular/core';

/**
 * Turns an `<input>` into the one field a keyboard-wedge scanner types into.
 *
 * A handheld with a wedge scanner (Zebra, Honeywell, ...) is a keyboard: it types the code and
 * then presses Enter, often with a configurable prefix and suffix character around it. This
 * directive reads a code on Enter, strips the wedge's decoration, ignores the double-fire some
 * wedges produce, clears the field and emits the code -- and then keeps the field focused, because
 * a scanner cannot click. The page decides what the code means.
 *
 * Focus comes back only when nothing else editable took it: a person tapping into a quantity box
 * beside the scan field must be allowed to type there.
 *
 *   <input glScanInput (scanned)="onScan($event)" />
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
export class ScanInputDirective {
  private readonly element = inject<ElementRef<HTMLInputElement>>(ElementRef);

  /** Characters a wedge is configured to type before the code (e.g. a tab or `]`). Stripped if present. */
  readonly wedgePrefix = input<string>('');
  /** Characters typed after the code and before Enter. Stripped if present. */
  readonly wedgeSuffix = input<string>('');
  /** A second, identical read inside this window is the wedge double-firing, not a second scan. */
  readonly debounceMs = input<number>(300);
  /** Whether the field takes focus back when it loses it to something that is not editable. */
  readonly refocus = input<boolean>(true);

  /** The cleaned code, once per scan. */
  readonly scanned = output<string>();

  private lastCode: string | null = null;
  private lastAt = 0;

  /** Puts the caret back in the field; pages call this after an action that moved focus. */
  focus(): void {
    this.element.nativeElement.focus();
  }

  @HostListener('keydown.enter', ['$event'])
  protected onEnter(event: Event): void {
    // Enter is the scan's terminator, not a form submission.
    event.preventDefault();
    event.stopPropagation();

    const code = this.clean(this.element.nativeElement.value);
    this.element.nativeElement.value = '';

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

  @HostListener('blur', ['$event'])
  protected onBlur(event: FocusEvent): void {
    if (!this.refocus()) {
      return;
    }

    const next = event.relatedTarget as HTMLElement | null;

    if (next && isEditable(next)) {
      return;
    }

    // After the click that took focus has finished, so a button's own handler runs first.
    setTimeout(() => {
      if (document.activeElement === null || document.activeElement === document.body || !isEditable(document.activeElement as HTMLElement)) {
        this.element.nativeElement.focus();
      }
    });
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

function isEditable(element: HTMLElement): boolean {
  const tag = element.tagName;
  return tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT' || element.isContentEditable;
}
