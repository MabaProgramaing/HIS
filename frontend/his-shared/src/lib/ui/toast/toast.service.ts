import { Injectable, inject } from '@angular/core';
import { MessageService } from 'primeng/api';

export type ToastVariant = 'success' | 'error' | 'info' | 'warning';

const SEVERITY: Record<ToastVariant, 'success' | 'error' | 'info' | 'warn'> = {
  success: 'success',
  error: 'error',
  info: 'info',
  warning: 'warn',
};

const DEFAULT_DURATION_MS = 5000;

/** Thin wrapper over PrimeNG's MessageService -- keeps the success/error/info/warning API every page already calls. */
@Injectable({ providedIn: 'root' })
export class ToastService {
  private readonly messageService = inject(MessageService);

  success(message: string, durationMs = DEFAULT_DURATION_MS): void {
    this.show('success', message, durationMs);
  }

  error(message: string, durationMs = DEFAULT_DURATION_MS): void {
    this.show('error', message, durationMs);
  }

  info(message: string, durationMs = DEFAULT_DURATION_MS): void {
    this.show('info', message, durationMs);
  }

  warning(message: string, durationMs = DEFAULT_DURATION_MS): void {
    this.show('warning', message, durationMs);
  }

  private show(variant: ToastVariant, message: string, durationMs: number): void {
    this.messageService.add({
      severity: SEVERITY[variant],
      detail: message,
      life: durationMs > 0 ? durationMs : undefined,
      sticky: durationMs <= 0,
    });
  }
}
