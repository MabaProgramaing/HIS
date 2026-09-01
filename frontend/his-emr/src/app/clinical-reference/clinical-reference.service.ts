import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';

/** One row every clinical autocomplete consumes: display the localized name, submit the id. */
export interface ClinicalLookupItem {
  id: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
  detail: string | null;
}

/** Where a lookup searches: a generic catalog (by code) or one of the dedicated definition masters. */
export type ClinicalLookupSource =
  /**
   * `parentCode` narrows a hierarchical catalog to one branch -- visit reasons under the
   * department that is going to see the patient. Null means the whole catalog.
   */
  | { kind: 'catalog'; catalog: string; parentCode?: string | null }
  | { kind: 'diagnoses' }
  | { kind: 'medications' }
  | { kind: 'procedures' }
  | { kind: 'lab-tests' }
  | { kind: 'radiology-studies'; modality?: string | null }
  | { kind: 'users' };

export interface ClinicalCatalog {
  id: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
  description: string | null;
  isSystem: boolean;
  isActive: boolean;
  itemCount: number;
}

export interface ClinicalCatalogItem {
  id: string;
  catalogId: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
  descriptionEn: string | null;
  descriptionAr: string | null;
  parentId: string | null;
  synonymsCsv: string | null;
  standardCode: string | null;
  codingSystem: string | null;
  isActive: boolean;
  displayOrder: number;
  effectiveFrom: string | null;
  effectiveTo: string | null;
}

export interface DefinitionRow {
  id: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
  isActive: boolean;
  displayOrder: number;
  [extra: string]: unknown;
}

@Injectable({ providedIn: 'root' })
export class ClinicalReferenceService {
  private readonly apiClient = inject(ApiClient);

  lookup(source: ClinicalLookupSource, search: string, limit = 20): Observable<ClinicalLookupItem[]> {
    const query = `search=${encodeURIComponent(search)}&limit=${limit}`;
    switch (source.kind) {
      case 'catalog': {
        const parent = source.parentCode ? `&parentCode=${encodeURIComponent(source.parentCode)}` : '';
        return this.apiClient.get<ClinicalLookupItem[]>(
          `/emr/reference/lookup/${encodeURIComponent(source.catalog)}?${query}${parent}`);
      }
      case 'diagnoses':
        return this.apiClient.get<ClinicalLookupItem[]>(`/emr/reference/lookup-diagnoses?${query}`);
      case 'medications':
        return this.apiClient.get<ClinicalLookupItem[]>(`/emr/reference/lookup-medications?${query}`);
      case 'procedures':
        return this.apiClient.get<ClinicalLookupItem[]>(`/emr/reference/lookup-procedures?${query}`);
      case 'lab-tests':
        return this.apiClient.get<ClinicalLookupItem[]>(`/emr/reference/lookup-lab-tests?${query}`);
      case 'users':
        return this.apiClient.get<ClinicalLookupItem[]>(`/emr/reference/lookup-users?${query}`);
      case 'radiology-studies': {
        const modality = source.modality ? `&modality=${encodeURIComponent(source.modality)}` : '';
        return this.apiClient.get<ClinicalLookupItem[]>(
          `/emr/reference/lookup-radiology-studies?${query}${modality}`);
      }
    }
  }

  // Admin — generic catalogs
  listCatalogs(): Observable<ClinicalCatalog[]> {
    return this.apiClient.get<ClinicalCatalog[]>('/emr/reference/catalogs');
  }

  createCatalog(code: string, nameEn: string, nameAr: string | null, description: string | null): Observable<unknown> {
    return this.apiClient.post('/emr/reference/catalogs', { code, nameEn, nameAr, description });
  }

  listCatalogItems(catalogId: string, search: string | null, pageNumber: number, pageSize: number):
    Observable<OffsetPagedResponse<ClinicalCatalogItem>> {
    const query = `pageNumber=${pageNumber}&pageSize=${pageSize}${search ? `&search=${encodeURIComponent(search)}` : ''}`;
    return this.apiClient.get<OffsetPagedResponse<ClinicalCatalogItem>>(
      `/emr/reference/catalogs/${catalogId}/items?${query}`);
  }

  createCatalogItem(catalogId: string, body: Partial<ClinicalCatalogItem>): Observable<unknown> {
    return this.apiClient.post(`/emr/reference/catalogs/${catalogId}/items`, body);
  }

  updateCatalogItem(itemId: string, body: Partial<ClinicalCatalogItem>): Observable<void> {
    return this.apiClient.put<void>(`/emr/reference/catalog-items/${itemId}`, body);
  }

  setCatalogItemActive(itemId: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/emr/reference/catalog-items/${itemId}/active`, { isActive });
  }

  // Admin — dedicated definitions (list/create/update per kind, one toggle endpoint)
  listDefinitions(kindPath: string, search: string | null, pageNumber: number, pageSize: number):
    Observable<OffsetPagedResponse<DefinitionRow>> {
    const query = `pageNumber=${pageNumber}&pageSize=${pageSize}${search ? `&search=${encodeURIComponent(search)}` : ''}`;
    return this.apiClient.get<OffsetPagedResponse<DefinitionRow>>(`/emr/reference/${kindPath}?${query}`);
  }

  createDefinition(kindPath: string, body: Record<string, unknown>): Observable<unknown> {
    return this.apiClient.post(`/emr/reference/${kindPath}`, body);
  }

  updateDefinition(kindPath: string, id: string, body: Record<string, unknown>): Observable<void> {
    return this.apiClient.put<void>(`/emr/reference/${kindPath}/${id}`, { id, ...body });
  }

  setDefinitionActive(kind: string, id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/emr/reference/definitions/${kind}/${id}/active`, { isActive });
  }
}
