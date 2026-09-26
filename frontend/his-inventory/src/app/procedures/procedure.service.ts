import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  AddBomLineRequest,
  AddKitComponentRequest,
  AddVersionRequest,
  CreateLogicalKitRequest,
  CreateProcedureTemplateRequest,
  LogicalKit,
  ProcedureDemand,
  ProcedureTemplate,
  ProcedureTemplateSummary,
  ReserveProcedureMaterialsRequest,
} from './procedure.models';

@Injectable({ providedIn: 'root' })
export class ProcedureTemplateService {
  private readonly apiClient = inject(ApiClient);

  list(search?: string | null, includeInactive = false): Observable<ProcedureTemplateSummary[]> {
    return this.apiClient.get<ProcedureTemplateSummary[]>('/inventory/procedure-templates', {
      search: search ?? undefined,
      includeInactive,
    });
  }

  getById(id: string): Observable<ProcedureTemplate> {
    return this.apiClient.get<ProcedureTemplate>(`/inventory/procedure-templates/${id}`);
  }

  create(request: CreateProcedureTemplateRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/procedure-templates', request, idempotencyKey);
  }

  addVersion(id: string, request: AddVersionRequest, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/procedure-templates/${id}/versions`, request, idempotencyKey);
  }

  addLine(id: string, versionNumber: number, request: AddBomLineRequest, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(
      `/inventory/procedure-templates/${id}/versions/${versionNumber}/lines`,
      request,
      idempotencyKey,
    );
  }

  removeLine(id: string, versionNumber: number, lineId: string): Observable<void> {
    return this.apiClient.delete<void>(`/inventory/procedure-templates/${id}/versions/${versionNumber}/lines/${lineId}`);
  }

  publish(id: string, versionNumber: number, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(
      `/inventory/procedure-templates/${id}/versions/${versionNumber}/publish`,
      {},
      idempotencyKey,
    );
  }

  calculateDemand(
    id: string,
    warehouseId: string,
    multiplier = 1,
    templateVersionNumber?: number | null,
    asOfDate?: string | null,
  ): Observable<ProcedureDemand> {
    return this.apiClient.get<ProcedureDemand>(`/inventory/procedure-templates/${id}/demand`, {
      warehouseId,
      multiplier,
      templateVersionNumber: templateVersionNumber ?? undefined,
      asOfDate: asOfDate ?? undefined,
    });
  }

  reserve(id: string, request: ReserveProcedureMaterialsRequest, idempotencyKey: string): Observable<number> {
    return this.apiClient.post<number>(`/inventory/procedure-templates/${id}/reserve`, request, idempotencyKey);
  }
}

@Injectable({ providedIn: 'root' })
export class LogicalKitService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false): Observable<LogicalKit[]> {
    return this.apiClient.get<LogicalKit[]>('/inventory/logical-kits', { includeInactive });
  }

  create(request: CreateLogicalKitRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/logical-kits', request, idempotencyKey);
  }

  addComponent(id: string, request: AddKitComponentRequest, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/logical-kits/${id}/components`, request, idempotencyKey);
  }

  removeComponent(id: string, componentId: string): Observable<void> {
    return this.apiClient.delete<void>(`/inventory/logical-kits/${id}/components/${componentId}`);
  }
}
