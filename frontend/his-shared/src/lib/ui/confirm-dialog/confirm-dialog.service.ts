import { Injectable, inject } from '@angular/core';
import { ConfirmationService } from 'primeng/api';

export interface ConfirmDialogOptions {
  title: string;
  message: string;
  confirmLabel?: string;
  cancelLabel?: string;
  variant?: 'default' | 'danger';
}

/** Thin wrapper over PrimeNG's ConfirmationService -- keeps the Promise<boolean>-returning confirm() API every call site already uses. */
@Injectable({ providedIn: 'root' })
export class ConfirmDialogService {
  private readonly confirmationService = inject(ConfirmationService);

  confirm(options: ConfirmDialogOptions): Promise<boolean> {
    return new Promise((resolve) => {
      let resolved = false;
      const resolveOnce = (value: boolean) => {
        if (!resolved) {
          resolved = true;
          resolve(value);
        }
      };

      this.confirmationService.confirm({
        header: options.title,
        message: options.message,
        acceptLabel: options.confirmLabel ?? 'Confirm',
        rejectLabel: options.cancelLabel ?? 'Cancel',
        acceptButtonProps: { severity: options.variant === 'danger' ? 'danger' : 'primary' },
        rejectButtonProps: { severity: 'secondary', outlined: true },
        accept: () => resolveOnce(true),
        reject: () => resolveOnce(false),
      });
    });
  }
}
