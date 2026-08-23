import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ButtonComponent } from '../button/button.component';
import { ConfirmDialogService } from './confirm-dialog.service';

@Component({
  selector: 'gl-confirm-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonComponent],
  template: `
    @if (dialogService.request(); as request) {
      <!-- eslint-disable-next-line @angular-eslint/template/click-events-have-key-events, @angular-eslint/template/interactive-supports-focus -- mouse-only dismiss surface; Escape (below) is the keyboard equivalent -->
      <div class="gl-confirm-backdrop" (click)="dialogService.respond(false)">
        <div
          class="gl-confirm-dialog"
          (click)="$event.stopPropagation()"
          (keydown.escape)="dialogService.respond(false)"
          role="alertdialog"
          aria-modal="true"
          tabindex="-1"
        >
          <h2 class="gl-confirm-dialog__title">{{ request.title }}</h2>
          <p class="gl-confirm-dialog__message">{{ request.message }}</p>
          <div class="gl-confirm-dialog__actions">
            <gl-button variant="secondary" (pressed)="dialogService.respond(false)">{{ request.cancelLabel }}</gl-button>
            <gl-button
              [variant]="request.variant === 'danger' ? 'danger' : 'primary'"
              (pressed)="dialogService.respond(true)"
            >
              {{ request.confirmLabel }}
            </gl-button>
          </div>
        </div>
      </div>
    }
  `,
  styleUrl: './confirm-dialog.component.scss',
})
export class ConfirmDialogComponent {
  protected readonly dialogService = inject(ConfirmDialogService);
}
