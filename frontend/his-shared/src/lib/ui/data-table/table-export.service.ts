import { Injectable, inject, signal } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { ApiClient } from '../../http/api-client.service';
import { localDateKey } from '../local-date.util';
import { ToastService } from '../toast/toast.service';
import type { TableExportRequest } from './data-table.models';

/**
 * Downloads a table's full filtered list as CSV from the server -- the table's own endpoint and
 * filters with `format=csv` appended, which the API answers with every matching row, not just the
 * page on screen. Shared by every `gl-data-table` consumer so export doesn't get reimplemented
 * per app the way `ListExportService` (his-inventory) and `BillingExportService` (his-billing) did
 * before this existed; those two keep working as is and can move onto this one when their pages
 * migrate to `gl-data-table`.
 */
@Injectable({ providedIn: 'root' })
export class TableExportService {
  private readonly apiClient = inject(ApiClient);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  readonly exporting = signal(false);

  download(request: TableExportRequest): void {
    if (this.exporting()) {
      return;
    }

    this.exporting.set(true);

    this.apiClient
      .getBlob(request.path, { ...request.params, format: 'csv' })
      .pipe(finalize(() => this.exporting.set(false)))
      .subscribe({
        next: (blob) => {
          this.save(blob, `${request.name}-${localDateKey()}.csv`);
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
