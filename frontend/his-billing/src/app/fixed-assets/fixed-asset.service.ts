import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  AssetImpairment,
  CreateFixedAssetRequest,
  DepreciationEntry,
  DisposeFixedAssetRequest,
  FixedAsset,
  MergeFixedAssetsRequest,
  RecordAssetImpairmentRequest,
  RevaluationEntry,
  RevalueFixedAssetRequest,
  RunDepreciationRequest,
  SellFixedAssetRequest,
  SplitFixedAssetRequest,
  TransferFixedAssetRequest,
} from './fixed-asset.models';

@Injectable({ providedIn: 'root' })
export class FixedAssetService {
  private readonly apiClient = inject(ApiClient);

  list(): Observable<FixedAsset[]> {
    return this.apiClient.get<FixedAsset[]>('/billing/fixed-assets');
  }

  create(request: CreateFixedAssetRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/fixed-assets', request, idempotencyKey);
  }

  listDepreciationEntries(fixedAssetId: string): Observable<DepreciationEntry[]> {
    return this.apiClient.get<DepreciationEntry[]>(`/billing/fixed-assets/${fixedAssetId}/depreciation-entries`);
  }

  runDepreciation(fixedAssetId: string, request: RunDepreciationRequest, idempotencyKey: string): Observable<{ journalEntryId: string }> {
    return this.apiClient.post<{ journalEntryId: string }>(`/billing/fixed-assets/${fixedAssetId}/run-depreciation`, request, idempotencyKey);
  }

  dispose(fixedAssetId: string, request: DisposeFixedAssetRequest, idempotencyKey: string): Observable<{ journalEntryId: string }> {
    return this.apiClient.post<{ journalEntryId: string }>(`/billing/fixed-assets/${fixedAssetId}/dispose`, request, idempotencyKey);
  }

  sell(fixedAssetId: string, request: SellFixedAssetRequest, idempotencyKey: string): Observable<{ journalEntryId: string }> {
    return this.apiClient.post<{ journalEntryId: string }>(`/billing/fixed-assets/${fixedAssetId}/sell`, request, idempotencyKey);
  }

  listImpairments(fixedAssetId: string): Observable<AssetImpairment[]> {
    return this.apiClient.get<AssetImpairment[]>(`/billing/fixed-assets/${fixedAssetId}/impairments`);
  }

  recordImpairment(fixedAssetId: string, request: RecordAssetImpairmentRequest, idempotencyKey: string): Observable<{ journalEntryId: string }> {
    return this.apiClient.post<{ journalEntryId: string }>(`/billing/fixed-assets/${fixedAssetId}/impairments`, request, idempotencyKey);
  }

  transfer(fixedAssetId: string, request: TransferFixedAssetRequest): Observable<void> {
    return this.apiClient.put<void>(`/billing/fixed-assets/${fixedAssetId}/cost-center`, request);
  }

  listRevaluations(fixedAssetId: string): Observable<RevaluationEntry[]> {
    return this.apiClient.get<RevaluationEntry[]>(`/billing/fixed-assets/${fixedAssetId}/revaluations`);
  }

  revalue(fixedAssetId: string, request: RevalueFixedAssetRequest, idempotencyKey: string): Observable<{ journalEntryId: string }> {
    return this.apiClient.post<{ journalEntryId: string }>(`/billing/fixed-assets/${fixedAssetId}/revaluations`, request, idempotencyKey);
  }

  split(fixedAssetId: string, request: SplitFixedAssetRequest, idempotencyKey: string): Observable<{ childAssetIds: string[] }> {
    return this.apiClient.post<{ childAssetIds: string[] }>(`/billing/fixed-assets/${fixedAssetId}/split`, request, idempotencyKey);
  }

  merge(request: MergeFixedAssetsRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/fixed-assets/merge', request, idempotencyKey);
  }
}
