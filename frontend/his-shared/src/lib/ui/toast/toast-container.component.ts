import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ToastService } from './toast.service';

@Component({
  selector: 'gl-toast-container',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="gl-toast-container" role="status" aria-live="polite">
      @for (toast of toastService.toasts(); track toast.id) {
        <div class="gl-toast gl-toast--{{ toast.variant }}">
          <span>{{ toast.message }}</span>
          <button type="button" class="gl-toast__close" (click)="toastService.dismiss(toast.id)" aria-label="Dismiss">
            &times;
          </button>
        </div>
      }
    </div>
  `,
  styleUrl: './toast-container.component.scss',
})
export class ToastContainerComponent {
  protected readonly toastService = inject(ToastService);
}
