import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ToastModule } from 'primeng/toast';

/** Renders PrimeNG's toast outlet -- ToastService (backed by PrimeNG's MessageService) feeds it. */
@Component({
  selector: 'gl-toast-container',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ToastModule],
  template: `<p-toast />`,
})
export class ToastContainerComponent {}
