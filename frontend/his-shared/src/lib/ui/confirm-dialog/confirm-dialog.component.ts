import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ConfirmationService } from 'primeng/api';
import { ConfirmDialogModule } from 'primeng/confirmdialog';

/**
 * Renders PrimeNG's confirm dialog outlet -- ConfirmDialogService (backed by PrimeNG's
 * ConfirmationService) drives it.
 *
 * The outlet element carries `role="alertdialog"` permanently, open or not, so with nothing to
 * confirm a screen reader finds an empty, unnamed alert dialog in every page. The host is hidden from
 * assistive technology until a confirmation is actually showing; the open dialog itself is named by
 * its header (`aria-labelledby`) and appended to the body, outside this host.
 */
@Component({
  selector: 'gl-confirm-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ConfirmDialogModule],
  host: { '[attr.aria-hidden]': 'open() ? null : "true"' },
  template: `<p-confirmdialog (onHide)="open.set(false)" />`,
})
export class ConfirmDialogComponent {
  protected readonly open = signal(false);

  constructor() {
    inject(ConfirmationService)
      .requireConfirmation$.pipe(takeUntilDestroyed())
      .subscribe((confirmation) => this.open.set(confirmation !== null && confirmation !== undefined));
  }
}
