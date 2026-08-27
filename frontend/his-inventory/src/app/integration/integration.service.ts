import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { IntegrationDiagnostics } from './integration.models';

@Injectable({ providedIn: 'root' })
export class IntegrationService {
  private readonly apiClient = inject(ApiClient);

  getDiagnostics(): Observable<IntegrationDiagnostics> {
    return this.apiClient.get<IntegrationDiagnostics>('/inventory/integration/diagnostics');
  }
}
