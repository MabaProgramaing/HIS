import { Injectable, inject, signal } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable, tap } from 'rxjs';

export type NotificationChannel = 'InApp' | 'Email' | 'Sms' | 'WhatsApp' | 'Push';

export interface MyNotification {
  id: string;
  channel: NotificationChannel;
  alertType: string;
  severity: 'High' | 'Medium';
  title: string;
  body: string;
  occurredAt: string;
  isRead: boolean;
  status: string;
  statusDetail: string | null;
}

export interface MyNotifications {
  unread: number;
  items: MyNotification[];
}

export interface NotificationChannelInfo {
  channel: NotificationChannel;
  /** SMS, WhatsApp and push can only deliver once a provider account has been set up on the server. */
  available: boolean;
}

export interface NotificationAlertPreference {
  alertType: string;
  title: string;
  enabled: Record<NotificationChannel, boolean>;
}

export interface MyNotificationPreferences {
  language: 'en' | 'ar';
  channels: NotificationChannelInfo[];
  alerts: NotificationAlertPreference[];
}

export interface SetPreferencesRequest {
  preferences: { alertType: string; channel: NotificationChannel; isEnabled: boolean }[];
  language: 'en' | 'ar';
}

export interface NotificationRunResult {
  usersConsidered: number;
  created: number;
  delivered: number;
  failed: number;
  notConfigured: number;
  noAddress: number;
}

const BASE = '/billing/notifications';
const BADGE_MAX_AGE_MS = 60_000;

@Injectable({ providedIn: 'root' })
export class BillingNotificationsService {
  private readonly apiClient = inject(ApiClient);
  private lastLoadedAt = 0;

  /** Unread inbox items, for the navigation badge. Zero until first read, never shown as "0". */
  readonly unread = signal(0);

  list(limit = 50, unreadOnly = false, allChannels = false): Observable<MyNotifications> {
    return this.apiClient.get<MyNotifications>(BASE, { limit, unreadOnly, allChannels }).pipe(
      tap((result) => {
        if (!unreadOnly && !allChannels) {
          this.unread.set(result.unread);
        }

        this.lastLoadedAt = Date.now();
      }),
    );
  }

  /** Refreshes the badge unless it was read recently; a failure leaves it as it was. */
  refreshBadge(): void {
    if (Date.now() - this.lastLoadedAt < BADGE_MAX_AGE_MS) {
      return;
    }

    this.lastLoadedAt = Date.now();
    this.list(1).subscribe({ error: () => undefined });
  }

  markRead(id: string): Observable<void> {
    return this.apiClient.put<void>(`${BASE}/${id}/read`, {});
  }

  markAllRead(): Observable<void> {
    return this.apiClient.put<void>(`${BASE}/read-all`, {});
  }

  preferences(): Observable<MyNotificationPreferences> {
    return this.apiClient.get<MyNotificationPreferences>(`${BASE}/preferences`);
  }

  setPreferences(request: SetPreferencesRequest): Observable<void> {
    return this.apiClient.put<void>(`${BASE}/preferences`, request);
  }

  run(): Observable<NotificationRunResult> {
    return this.apiClient.post<NotificationRunResult>(`${BASE}/run`, {});
  }
}
