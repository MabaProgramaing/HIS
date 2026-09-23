import { AfterViewInit, Directive, ElementRef, inject, input } from '@angular/core';

/**
 * Moves focus onto this element when it appears (HIS-130).
 *
 * <p>
 * The keyboard defect it fixes: a dialog, drawer or inline panel opens, the user sees it, and focus
 * is still on the button that opened it &mdash; behind the thing that just appeared. Tab then walks
 * the page underneath. Every one of this app's inline panels opened that way, because
 * <code>FocusMonitor</code>, <code>cdkTrapFocus</code> and <code>LiveAnnouncer</code> appear zero
 * times across both libraries.
 * </p>
 *
 * <p>
 * <b>Focus is moved once, on first render, and never again.</b> Re-focusing on later change
 * detection would yank the caret out of whatever the user had moved on to, which is worse than
 * never focusing at all. If a panel needs focus again it has been re-created, and this runs again
 * with it.
 * </p>
 *
 * <p>
 * <b>preventScroll is on.</b> Focusing a control below the fold otherwise jumps the page, which on
 * a long queue board throws away the position the user was reading.
 * </p>
 *
 * @example
 * <input glAutofocus pInputText [formControl]="reason" />
 * <input [glAutofocus]="isEditing()" pInputText />
 */
@Directive({
  selector: '[glAutofocus]',
})
export class GlAutofocusDirective implements AfterViewInit {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** False leaves focus alone, so a caller can make it conditional without an `@if`. */
  readonly glAutofocus = input(true, { transform: (value: boolean | string) => value !== false && value !== 'false' });

  ngAfterViewInit(): void {
    if (!this.glAutofocus()) {
      return;
    }

    // After the view exists, so the element is focusable; a queued task lets an overlay finish
    // opening first, which is when a dialog's own focus handling would otherwise win the race.
    queueMicrotask(() => this.host.nativeElement?.focus({ preventScroll: true }));
  }
}
