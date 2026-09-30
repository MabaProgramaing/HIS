import { Injectable, computed, inject, signal } from '@angular/core';
import { ApiClient, ApiParamValue, AuthService, ToastService } from '@greenland/his-shared';
import { finalize } from 'rxjs';

export const EXPORT_PERMISSION = 'billing:reports:export';

/**
 * Downloads a billing list or report as CSV: the page's own endpoint and filters with `format=csv`, which the API
 * answers with the whole result and audits. Export is its own permission (spec §199) -- pages show the button only
 * to holders, and the API refuses everyone else regardless.
 */
@Injectable({ providedIn: 'root' })
export class BillingExportService {
  private readonly apiClient = inject(ApiClient);
  private readonly toastService = inject(ToastService);
  private readonly auth = inject(AuthService);

  readonly exporting = signal(false);
  readonly canExport = computed(() => this.auth.currentUser()?.permissions.includes(EXPORT_PERMISSION) ?? false);

  download(path: string, params: Record<string, ApiParamValue>, name: string): void {
    if (this.exporting()) {
      return;
    }

    this.exporting.set(true);

    this.apiClient
      .getBlob(path, { ...params, format: 'csv' })
      .pipe(finalize(() => this.exporting.set(false)))
      .subscribe({
        next: (blob) => {
          const url = URL.createObjectURL(blob);
          const link = document.createElement('a');
          link.href = url;
          link.download = `${name}-${new Date().toISOString().slice(0, 10)}.csv`;
          link.click();
          URL.revokeObjectURL(url);
          this.toastService.success('Export ready.');
        },
        error: (error: { status?: number }) =>
          this.toastService.error(error.status === 403 ? 'You do not have permission to export billing data.' : 'Export failed.'),
      });
  }
}
