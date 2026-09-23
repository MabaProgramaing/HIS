import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  BindRfidTagRequest,
  EpcResolution,
  RegisterRfidTagRequest,
  RfidRead,
  RfidTag,
  RfidTagStatus,
} from './rfid.models';

@Injectable({ providedIn: 'root' })
export class RfidService {
  private readonly apiClient = inject(ApiClient);

  /** Decodes an EPC and says what is registered against it. An unknown tag is a result, not a 404. */
  resolve(epc: string): Observable<EpcResolution> {
    return this.apiClient.get<EpcResolution>('/inventory/rfid/resolve', { epc });
  }

  listTags(filters: {
    search?: string | null;
    itemId?: string | null;
    status?: RfidTagStatus | null;
    warehouseId?: string | null;
  }): Observable<RfidTag[]> {
    return this.apiClient.get<RfidTag[]>('/inventory/rfid/tags', {
      search: filters.search || undefined,
      itemId: filters.itemId ?? undefined,
      status: filters.status ?? undefined,
      warehouseId: filters.warehouseId ?? undefined,
    });
  }

  registerTag(request: RegisterRfidTagRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/rfid/tags', request, idempotencyKey);
  }

  bindTag(request: BindRfidTagRequest): Observable<void> {
    return this.apiClient.put<void>(`/inventory/rfid/tags/${request.id}/binding`, request);
  }

  retireTag(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/rfid/tags/${id}/retire`, {}, idempotencyKey);
  }

  listReads(filters: {
    epc?: string | null;
    readerCode?: string | null;
    warehouseId?: string | null;
    unknownTagsOnly?: boolean;
  }): Observable<RfidRead[]> {
    return this.apiClient.get<RfidRead[]>('/inventory/rfid/reads', {
      epc: filters.epc || undefined,
      readerCode: filters.readerCode || undefined,
      warehouseId: filters.warehouseId ?? undefined,
      unknownTagsOnly: filters.unknownTagsOnly || undefined,
    });
  }
}
