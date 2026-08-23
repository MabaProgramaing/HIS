import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ConfirmDialogModule } from 'primeng/confirmdialog';

/** Renders PrimeNG's confirm dialog outlet -- ConfirmDialogService (backed by PrimeNG's ConfirmationService) drives it. */
@Component({
  selector: 'gl-confirm-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ConfirmDialogModule],
  template: `<p-confirmdialog />`,
})
export class ConfirmDialogComponent {}
