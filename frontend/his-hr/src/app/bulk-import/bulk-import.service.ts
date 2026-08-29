import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { BulkImportResult } from './bulk-import.models';

@Injectable({ providedIn: 'root' })
export class BulkImportService {
  private readonly apiClient = inject(ApiClient);

  importEmployees(file: File): Observable<BulkImportResult> {
    return this.upload('/hr/bulk-import/employees', file);
  }

  importLeaveBalances(file: File): Observable<BulkImportResult> {
    return this.upload('/hr/bulk-import/leave-balances', file);
  }

  importContracts(file: File): Observable<BulkImportResult> {
    return this.upload('/hr/bulk-import/contracts', file);
  }

  private upload(path: string, file: File): Observable<BulkImportResult> {
    const formData = new FormData();
    formData.set('file', file, file.name);

    return this.apiClient.post<BulkImportResult>(path, formData);
  }
}
