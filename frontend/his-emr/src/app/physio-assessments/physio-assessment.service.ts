import { Injectable, inject } from '@angular/core';
import { Observable, forkJoin, map, shareReplay } from 'rxjs';
import { ApiClient } from '@greenland/his-shared';
import { ClinicalReferenceService } from '../clinical-reference/clinical-reference.service';
import { CatalogOption, PHYSIO_CATALOGS, PhysioAssessment, PhysioCatalog, PhysioContent, PhysioReference } from './physio-assessment.models';

export type PhysioCatalogItems = Record<PhysioCatalog, (CatalogOption & { nameEn: string; nameAr: string | null })[]>;

@Injectable({ providedIn: 'root' })
export class PhysioAssessmentService {
  private readonly apiClient = inject(ApiClient);
  private readonly referenceService = inject(ClinicalReferenceService);

  private referenceCache: Observable<PhysioReference> | null = null;

  /** The fixed lists (ranges of motion, muscle groups, reflexes, body regions); they never change at run time. */
  reference(): Observable<PhysioReference> {
    this.referenceCache ??= this.apiClient.get<PhysioReference>('/emr/physio-assessments/reference').pipe(shareReplay(1));
    return this.referenceCache;
  }

  /** Every active item of the form's reference catalogs (each is short: at most a few dozen items). */
  catalogItems(): Observable<PhysioCatalogItems> {
    const codes = Object.values(PHYSIO_CATALOGS);
    return forkJoin(codes.map((catalog) => this.referenceService.lookup({ kind: 'catalog', catalog }, '', 50))).pipe(
      map((lists) =>
        Object.fromEntries(
          codes.map((code, i) => [code, lists[i].map((item) => ({ id: item.id, code: item.code, nameEn: item.nameEn, nameAr: item.nameAr, label: item.nameEn }))]),
        ) as PhysioCatalogItems,
      ),
    );
  }

  forPatient(patientId: string): Observable<PhysioAssessment[]> {
    return this.apiClient.get<PhysioAssessment[]>(`/emr/physio-assessments/patient/${patientId}`);
  }

  start(patientId: string): Observable<string> {
    return this.apiClient.post<string>('/emr/physio-assessments', { patientId }, crypto.randomUUID());
  }

  save(id: string, content: PhysioContent): Observable<void> {
    return this.apiClient.put<void>(`/emr/physio-assessments/${id}`, content);
  }

  finalize(id: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/physio-assessments/${id}/finalize`, {});
  }

  discard(id: string): Observable<void> {
    return this.apiClient.delete<void>(`/emr/physio-assessments/${id}`);
  }

  markEnteredInError(id: string, reasonItemId: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/physio-assessments/${id}/entered-in-error`, { reasonItemId });
  }
}
