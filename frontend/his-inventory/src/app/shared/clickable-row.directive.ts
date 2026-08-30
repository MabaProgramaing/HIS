import { Directive, HostListener, output } from '@angular/core';

/**
 * Makes a table row that responds to a click respond to the keyboard as well.
 *
 * A `<tr>` carrying only a `(click)` handler is invisible to Tab and inert to Enter, so every
 * row-activated list in this module was mouse-only -- which for staff working a keyboard and a
 * barcode scanner meant those screens could not be driven at all.
 *
 * Applied as a directive rather than repeated per page because the part that is easy to get wrong
 * is subtle and must be identical in all 18 places: a row contains buttons, links and checkboxes,
 * and Enter or Space pressed on one of those belongs to that control. Activating the row as well
 * would toggle a checkbox and open the record in the same keystroke.
 *
 * Usage: `<tr hisInventoryClickableRow (rowActivate)="open(row)" (click)="open(row)">`.
 */
@Directive({
  selector: '[hisInventoryClickableRow]',
  host: {
    role: 'button',
    tabindex: '0',
  },
})
export class ClickableRowDirective {
  readonly rowActivate = output<void>();

  @HostListener('keydown', ['$event'])
  protected onKeydown(event: KeyboardEvent): void {
    if (event.key !== 'Enter' && event.key !== ' ') {
      return;
    }

    // The keystroke belongs to whatever control the user is actually on. Without this, tabbing to a
    // row's checkbox and pressing Space would tick it and open the record at once.
    const target = event.target as HTMLElement | null;
    if (target?.closest('button, a, input, select, textarea, [role="button"]:not([hisInventoryClickableRow])')) {
      return;
    }

    // Space scrolls the page by default, and Enter would submit a surrounding form.
    event.preventDefault();
    this.rowActivate.emit();
  }
}
