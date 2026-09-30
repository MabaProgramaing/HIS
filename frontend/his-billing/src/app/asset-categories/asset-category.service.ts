import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { AssetCategory, CreateAssetCategoryRequest } from './asset-category.models';

@Injectable({ providedIn: 'root' })
export class AssetCategoryService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false): Observable<AssetCategory[]> {
    return this.apiClient.get<AssetCategory[]>('/billing/asset-categories', { includeInactive });
  }

  create(request: CreateAssetCategoryRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/asset-categories', request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/billing/asset-categories/${id}/active`, { isActive });
  }
}
