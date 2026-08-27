import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { AnatomicalStructure } from './anatomical-structure.models';

@Injectable({ providedIn: 'root' })
export class AnatomicalStructureService {
  private readonly apiClient = inject(ApiClient);

  list(): Observable<AnatomicalStructure[]> {
    return this.apiClient.get<AnatomicalStructure[]>('/emr/anatomical-structures');
  }
}
