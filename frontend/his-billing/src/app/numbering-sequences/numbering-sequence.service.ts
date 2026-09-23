import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateNumberingSequenceRequest, NumberingSequence } from './numbering-sequence.models';

@Injectable({ providedIn: 'root' })
export class NumberingSequenceService {
  private readonly apiClient = inject(ApiClient);

  list(): Observable<NumberingSequence[]> {
    return this.apiClient.get<NumberingSequence[]>('/billing/numbering-sequences');
  }

  create(request: CreateNumberingSequenceRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/numbering-sequences', request, idempotencyKey);
  }
}
