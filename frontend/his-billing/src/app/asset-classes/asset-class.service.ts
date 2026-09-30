import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { AssetClass, CreateAssetClassRequest } from './asset-class.models';

@Injectable({ providedIn: 'root' })
export class AssetClassService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false, assetCategoryId?: string): Observable<AssetClass[]> {
    return this.apiClient.get<AssetClass[]>('/billing/asset-classes', { includeInactive, assetCategoryId });
  }

  create(request: CreateAssetClassRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/asset-classes', request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/billing/asset-classes/${id}/active`, { isActive });
  }
}
