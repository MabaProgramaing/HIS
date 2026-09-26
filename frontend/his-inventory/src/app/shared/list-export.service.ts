import { Injectable, inject, signal } from '@angular/core';
import { ApiClient, ApiParamValue, ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';

/** What a list page hands the frame so Export can ask the server for the same list, whole. */
export interface ListExportRequest {
  /** The list's API path, e.g. `/inventory/purchase-orders`. */
  path: string;
  /** The filters currently applied -- the same ones the page sends when it loads. */
  params: Record<string, ApiParamValue>;
  /** File name stem; the server adds the timestamp. */
  name: string;
}

/**
 * Downloads a list as CSV from the server: the page's own endpoint and filters with `format=csv`,
 * which the API answers with every matching row, facility-scoped, and audits. Replaces the two
 * client-side exports that serialised only the rows already on screen -- a file that stops where
 * the scroll stopped is the sort of thing that gets quoted in a meeting.
 */
@Injectable({ providedIn: 'root' })
export class ListExportService {
  private readonly apiClient = inject(ApiClient);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  readonly exporting = signal(false);

  download(request: ListExportRequest): void {
    if (this.exporting()) {
      return;
    }

    this.exporting.set(true);

    this.apiClient
      .getBlob(request.path, { ...request.params, format: 'csv' })
      .pipe(finalize(() => this.exporting.set(false)))
      .subscribe({
        next: (blob) => {
          this.save(blob, `${request.name}-${new Date().toISOString().slice(0, 10)}.csv`);
          this.toastService.success(this.translate.instant('common.exportReady'));
        },
        error: (error: { status?: number; error?: { detail?: string } }) => {
          // 413: the server refused rather than truncate; say so in the words it chose.
          this.toastService.error(
            error.status === 413
              ? this.translate.instant('common.exportTooLarge')
              : (error.error?.detail ?? this.translate.instant('common.exportFailed')),
          );
        },
      });
  }

  private save(blob: Blob, fileName: string): void {
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');

    link.href = url;
    link.download = fileName;
    link.click();
    URL.revokeObjectURL(url);
  }
}
