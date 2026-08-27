import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { NotificationInbox } from './notifications.models';

/** Thin wrapper over NotificationsController (spec §102) -- the self-service notification inbox. */
@Injectable({ providedIn: 'root' })
export class NotificationsService {
  private readonly apiClient = inject(ApiClient);

  listMy(pageNumber = 1, pageSize = 20): Observable<NotificationInbox> {
    return this.apiClient.get<NotificationInbox>('/hr/notifications/my', { pageNumber, pageSize });
  }

  markRead(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/notifications/${id}/read`, {});
  }
}
