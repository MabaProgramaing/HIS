import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  LabelMismatch,
  LabelPrintRecord,
  PharmacyLabelClass,
  PharmacyLabelTemplate,
  RecordPrintRequest,
  SaveLabelTemplateRequest,
} from './label-templates.models';

/**
 * Label layouts, the print record and the barcode check (spec §26; HIS-081). Rendering a dispense
 * label itself stays with HIS-053's endpoint; this is the configuration around it.
 */
@Injectable({ providedIn: 'root' })
export class LabelTemplateService {
  private readonly apiClient = inject(ApiClient);

  templates(options: { labelClass?: PharmacyLabelClass | null; facilityId?: string | null; activeOnly?: boolean } = {}): Observable<PharmacyLabelTemplate[]> {
    return this.apiClient.get<PharmacyLabelTemplate[]>('/pharmacy/labels/templates', {
      labelClass: options.labelClass ?? undefined,
      facilityId: options.facilityId ?? undefined,
      activeOnly: options.activeOnly ?? undefined,
    });
  }

  save(request: SaveLabelTemplateRequest): Observable<{ id: string }> {
    return this.apiClient.put<{ id: string }>('/pharmacy/labels/templates', request);
  }

  recordPrint(request: RecordPrintRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/labels/prints', request);
  }

  prints(options: { dispenseId?: string | null; reprintsOnly?: boolean } = {}): Observable<LabelPrintRecord[]> {
    return this.apiClient.get<LabelPrintRecord[]>('/pharmacy/labels/prints', {
      dispenseId: options.dispenseId ?? undefined,
      reprintsOnly: options.reprintsOnly ?? undefined,
    });
  }

  /** Checks a scanned code against a line; the answer says whether the page must stop. */
  checkScan(dispenseLineId: string, code: string): Observable<LabelMismatch> {
    return this.apiClient.get<LabelMismatch>('/pharmacy/labels/scan-check', { dispenseLineId, code });
  }
}
