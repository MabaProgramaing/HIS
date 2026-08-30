import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  AbcAnalysisResult,
  AbcClass,
  ItemClassification,
  RunAbcAnalysisRequest,
  SetVedRequest,
  VedClass,
} from './classification.models';

export interface ClassificationFilters {
  abc?: AbcClass | null;
  ved?: VedClass | null;
  itemId?: string | null;
  unclassifiedOnly?: boolean;
}

@Injectable({ providedIn: 'root' })
export class ClassificationService {
  private readonly apiClient = inject(ApiClient);

  list(filters: ClassificationFilters = {}): Observable<ItemClassification[]> {
    return this.apiClient.get<ItemClassification[]>('/inventory/classification', {
      abc: filters.abc ?? undefined,
      ved: filters.ved ?? undefined,
      itemId: filters.itemId ?? undefined,
      unclassifiedOnly: filters.unclassifiedOnly ?? undefined,
    });
  }

  /** Items whose criticality nobody has judged — silently under-protected until someone does. */
  listUnclassified(limit = 100): Observable<ItemClassification[]> {
    return this.apiClient.get<ItemClassification[]>('/inventory/classification/unclassified', { limit });
  }

  runAbcAnalysis(request: RunAbcAnalysisRequest, idempotencyKey: string): Observable<AbcAnalysisResult> {
    return this.apiClient.post<AbcAnalysisResult>('/inventory/classification/abc-analysis', request, idempotencyKey);
  }

  setVed(itemId: string, request: SetVedRequest): Observable<void> {
    return this.apiClient.put<void>(`/inventory/classification/${itemId}/ved`, request);
  }
}
