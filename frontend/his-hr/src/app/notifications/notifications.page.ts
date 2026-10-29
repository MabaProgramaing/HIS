import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Notification } from './notifications.models';
import { NotificationsService } from './notifications.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-notifications-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, AppShellLayoutComponent, ButtonComponent, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'notifications.title' | translate }}</h1>

        @if (notLinked()) {
          <p class="master-data-page__empty">
            {{ 'notifications.notLinked' | translate }}
          </p>
        } @else {
          <section class="master-data-page__card">
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">{{ 'notifications.list.title' | translate }}</h2>
              <span class="master-data-page__empty">
                @if (unreadCount() > 0) {
                  {{ translate.instant('notifications.list.unreadCount', { count: unreadCount() }) }}
                } @else {
                  {{ 'notifications.list.allCaughtUp' | translate }}
                }
              </span>
            </div>

            @if (loading()) {
              <p class="master-data-page__empty">{{ 'notifications.list.loading' | translate }}</p>
            } @else if (notifications().length === 0) {
              <p class="master-data-page__empty">{{ 'notifications.list.empty' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th></th>
                      <th>{{ 'notifications.list.subject' | translate }}</th>
                      <th>{{ 'notifications.list.body' | translate }}</th>
                      <th>{{ 'notifications.list.received' | translate }}</th>
                      <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (n of notifications(); track n.id) {
                      <tr class="master-data-page__row" (click)="openNotification(n)">
                        <td>
                          @if (!n.isRead) {
                            <span aria-hidden="true" style="color: var(--gl-color-primary);">●</span>
                          }
                        </td>
                        <td [style.font-weight]="n.isRead ? 'normal' : '600'">{{ n.subject }}</td>
                        <td>{{ n.body }}</td>
                        <td><bdi>{{ n.sentAt ?? n.createdAt | date: 'yyyy-MM-dd HH:mm' }}</bdi></td>
                        <td class="master-data-page__actions-col">
                          @if (!n.isRead) {
                            <gl-button variant="ghost" [loading]="markingId() === n.id" (pressed)="markRead(n)">
                              {{ 'notifications.list.markAsRead' | translate }}
                            </gl-button>
                          }
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }

            @if (totalCount() > 0 && totalPages() > 1) {
              <div style="display:flex; align-items:center; gap: var(--gl-space-3);">
                <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="page(-1)">{{ 'common.previous' | translate }}</gl-button>
                <span>{{ translate.instant('common.pageOf', { page: pageNumber(), total: totalPages() }) }}</span>
                <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="page(1)">{{ 'common.next' | translate }}</gl-button>
              </div>
            }
          </section>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class NotificationsPage {
  private readonly notificationsService = inject(NotificationsService);
  private readonly toastService = inject(ToastService);
  protected readonly translate = inject(TranslateService);

  protected readonly notifications = signal<Notification[]>([]);
  protected readonly unreadCount = signal(0);
  protected readonly loading = signal(false);
  protected readonly notLinked = signal(false);
  protected readonly markingId = signal<string | null>(null);

  protected readonly pageNumber = signal(1);
  protected readonly totalPages = signal(1);
  protected readonly totalCount = signal(0);

  constructor() {
    this.load();
  }

  protected page(delta: number): void {
    this.pageNumber.update((p) => p + delta);
    this.load();
  }

  protected openNotification(notification: Notification): void {
    if (!notification.isRead) {
      this.markRead(notification);
    }
  }

  protected markRead(notification: Notification): void {
    if (notification.isRead || this.markingId()) {
      return;
    }

    this.markingId.set(notification.id);

    this.notificationsService.markRead(notification.id).subscribe({
      next: () => {
        this.notifications.update((list) =>
          list.map((n) => (n.id === notification.id ? { ...n, isRead: true, readAt: new Date().toISOString() } : n)),
        );
        this.unreadCount.update((count) => Math.max(0, count - 1));
        this.markingId.set(null);
      },
      error: (err) => {
        this.toastService.error(err?.title ?? this.translate.instant('notifications.toast.markReadFailed'));
        this.markingId.set(null);
      },
    });
  }

  private load(): void {
    this.loading.set(true);

    this.notificationsService.listMy(this.pageNumber(), PAGE_SIZE).subscribe({
      next: (inbox) => {
        this.notifications.set([...inbox.notifications.items]);
        this.unreadCount.set(inbox.unreadCount);
        this.totalCount.set(inbox.notifications.totalCount);
        this.totalPages.set(Math.max(inbox.notifications.totalPages, 1));
        this.loading.set(false);
      },
      error: (err) => {
        this.loading.set(false);

        if (err?.title === 'Ess.NoLinkedEmployee') {
          this.notLinked.set(true);
          return;
        }

        this.toastService.error(err?.title ?? this.translate.instant('notifications.toast.loadFailed'));
      },
    });
  }
}
