import { Injectable, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, tap } from 'rxjs';
import { ApiClient } from '../../http/api-client.service';
import { ApiConfigService } from '../../config/api-config.service';
import { AppNotification, NotificationBadge, NotificationPage, NotificationPreference } from './notification.models';

/** How often the bell asks for the badge; there is no push hub in the API, so this is the wire. */
export const NOTIFICATION_POLL_MS = 60_000;

/**
 * The notification centre's client (HIS-066): the badge, the inbox, mark-read, the preferences,
 * and opening a notification -- inside this app as a router link, in another module as a plain
 * navigation, decided by the app's module code (the shell mounts at `/<moduleCode>/`).
 */
@Injectable({ providedIn: 'root' })
export class NotificationService {
  private readonly apiClient = inject(ApiClient);
  private readonly apiConfig = inject(ApiConfigService);
  private readonly router = inject(Router);

  readonly badge = signal<NotificationBadge>({ unread: 0, byCategory: [] });

  refreshBadge(): Observable<NotificationBadge> {
    return this.apiClient.get<NotificationBadge>('/notifications/badge').pipe(tap((badge) => this.badge.set(badge)));
  }

  list(options: { category?: string | null; unreadOnly?: boolean; pageNumber?: number; pageSize?: number } = {}): Observable<NotificationPage> {
    return this.apiClient.get<NotificationPage>('/notifications', {
      category: options.category ?? undefined,
      unreadOnly: options.unreadOnly ?? false,
      pageNumber: options.pageNumber ?? 1,
      pageSize: options.pageSize ?? 25,
    });
  }

  markRead(id: string): Observable<void> {
    return this.apiClient.post<void>(`/notifications/${id}/read`, {});
  }

  markAllRead(category: string | null = null): Observable<number> {
    return this.apiClient.post<number>(`/notifications/read-all${category ? `?category=${encodeURIComponent(category)}` : ''}`, {});
  }

  preferences(): Observable<NotificationPreference[]> {
    return this.apiClient.get<NotificationPreference[]>('/notifications/preferences');
  }

  savePreferences(preferences: NotificationPreference[]): Observable<NotificationPreference[]> {
    return this.apiClient.put<NotificationPreference[]>('/notifications/preferences', {
      preferences: preferences.map((p) => ({ category: p.category, inAppEnabled: p.inAppEnabled, emailEnabled: p.emailEnabled })),
    });
  }

  /** A deep link under this app's mount becomes a router link; any other is another module. */
  toAppRoute(deepLink: string): string | null {
    const base = `/${this.apiConfig.moduleCode}`;
    if (deepLink === base) {
      return '/';
    }
    return deepLink.startsWith(`${base}/`) ? deepLink.slice(base.length) : null;
  }

  open(notification: AppNotification): void {
    if (!notification.deepLink) {
      return;
    }
    const inApp = this.toAppRoute(notification.deepLink);
    if (inApp !== null) {
      void this.router.navigateByUrl(inApp);
    } else {
      this.leaveApp(notification.deepLink);
    }
  }

  protected leaveApp(deepLink: string): void {
    window.location.assign(deepLink);
  }
}
