import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreatedWebhook,
  CreateWebhookRequest,
  RotatedWebhookSecret,
  UpdateWebhookRequest,
  WebhookDelivery,
  WebhookEventType,
  WebhookSubscription,
} from './webhook.models';

const BASE = '/integrations/webhooks';

@Injectable({ providedIn: 'root' })
export class WebhookService {
  private readonly apiClient = inject(ApiClient);

  list(): Observable<WebhookSubscription[]> {
    return this.apiClient.get<WebhookSubscription[]>(BASE);
  }

  eventTypes(): Observable<WebhookEventType[]> {
    return this.apiClient.get<WebhookEventType[]>(`${BASE}/event-types`);
  }

  deliveries(id: string, limit = 25): Observable<WebhookDelivery[]> {
    return this.apiClient.get<WebhookDelivery[]>(`${BASE}/${id}/deliveries`, { limit });
  }

  create(request: CreateWebhookRequest, idempotencyKey: string): Observable<CreatedWebhook> {
    return this.apiClient.post<CreatedWebhook>(BASE, request, idempotencyKey);
  }

  update(id: string, request: UpdateWebhookRequest): Observable<void> {
    return this.apiClient.put<void>(`${BASE}/${id}`, request);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`${BASE}/${id}/active`, { isActive });
  }

  rotateSecret(id: string): Observable<RotatedWebhookSecret> {
    return this.apiClient.post<RotatedWebhookSecret>(`${BASE}/${id}/rotate-secret`, {});
  }

  sendTest(id: string): Observable<void> {
    return this.apiClient.post<void>(`${BASE}/${id}/test`, {});
  }

  requeue(id: string, deliveryId: string): Observable<void> {
    return this.apiClient.post<void>(`${BASE}/${id}/deliveries/${deliveryId}/requeue`, {});
  }
}
