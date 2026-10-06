import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AppShellLayoutComponent, ButtonComponent, ToastService, notificationText } from '@greenland/his-shared';
import { CheckboxModule } from 'primeng/checkbox';
import { TagModule } from 'primeng/tag';
import { WorkflowNavComponent } from '../shared/workflow-nav.component';
import { WorkflowApiService } from '../shared/workflow-api.service';
import { WorkflowNotification } from '../shared/workflow.models';

/** The in-app notification center: task assignments, reminders, escalations and workflow outcomes. */
@Component({
  selector: 'his-workflow-notifications-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, DatePipe, FormsModule,
    CheckboxModule, TagModule, WorkflowNavComponent, TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-workflow-nav />
      </div>

      <div class="notifications">
        <header class="notifications__header">
          <h1>{{ 'notifications.title' | translate }}</h1>
          <label class="notifications__filter" for="unreadOnly">
            <p-checkbox
              inputId="unreadOnly"
              [binary]="true"
              [ngModel]="unreadOnly()"
              (ngModelChange)="unreadOnly.set($event); reload(1)"
            />
            <span>{{ 'notifications.unreadOnly' | translate }}</span>
          </label>
        </header>

        @if (notifications().length === 0 && !loading()) {
          <p class="notifications__empty">{{ 'notifications.empty' | translate }}</p>
        }

        <ul class="notifications__list">
          @for (notification of notifications(); track notification.id) {
            <li
              class="notifications__item"
              [class.notifications__item--unread]="!notification.readAt"
              tabindex="0"
              (click)="open(notification)"
              (keyup.enter)="open(notification)"
            >
              <div class="notifications__item-header">
                <strong>{{ titleOf(notification) }}</strong>
                <p-tag
                  [severity]="notification.category === 'escalation' ? 'danger'
                    : notification.category === 'sla-reminder' ? 'warn' : 'info'"
                  [value]="'enums.notificationCategory.' + notification.category | translate"
                />
              </div>
              <p class="notifications__body">{{ bodyOf(notification) }}</p>
              <span class="notifications__time">{{ notification.createdAt | date: 'MMM d, y HH:mm' }}</span>
            </li>
          }
        </ul>

        <footer class="notifications__pager">
          <gl-button variant="ghost" [disabled]="pageNumber() <= 1" (click)="reload(pageNumber() - 1)">
            {{ 'common.previous' | translate }}
          </gl-button>
          <span>{{ 'common.page' | translate: { page: pageNumber(), total: totalPages() } }}</span>
          <gl-button variant="ghost" [disabled]="pageNumber() >= totalPages()" (click)="reload(pageNumber() + 1)">
            {{ 'common.next' | translate }}
          </gl-button>
        </footer>

        <section class="notifications__preferences">
          <h2 class="notifications__preferences-title">{{ 'notifications.emailPreferences' | translate }}</h2>
          <p class="notifications__preferences-hint">
            {{ 'notifications.emailPreferencesHint' | translate }}
          </p>
          @for (preference of preferences(); track preference.category) {
            <label class="notifications__preference" [for]="'pref-' + preference.category">
              <p-checkbox
                [inputId]="'pref-' + preference.category"
                [binary]="true"
                [disabled]="preference.locked"
                [ngModel]="preference.emailEnabled"
                (ngModelChange)="setPreference(preference.category, $event)"
              />
              <span>{{ 'enums.notificationCategory.' + preference.category | translate }}</span>
            </label>
          }
        </section>
      </div>
    </gl-app-shell-layout>
  `,
})
export class NotificationsPage {
  private readonly workflowApi = inject(WorkflowApiService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);

  // Server-written titles and bodies carry message keys; older ones show their stored English.
  protected titleOf(notification: WorkflowNotification): string {
    this.translate.currentLang();
    return notificationText(this.translate, notification.titleKey, notification.messageParams, notification.title);
  }

  protected bodyOf(notification: WorkflowNotification): string {
    this.translate.currentLang();
    return notificationText(this.translate, notification.bodyKey, notification.messageParams, notification.body);
  }

  protected readonly notifications = signal<WorkflowNotification[]>([]);
  protected readonly loading = signal(true);
  protected readonly unreadOnly = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalPages = signal(1);
  protected readonly preferences = signal<{ category: string; emailEnabled: boolean; locked: boolean }[]>([]);

  constructor() {
    this.reload(1);
    this.workflowApi.getNotificationPreferences().subscribe({
      next: (preferences) => this.preferences.set(preferences),
      error: () => undefined,
    });
  }

  protected setPreference(category: string, emailEnabled: boolean): void {
    this.preferences.update((items) =>
      items.map((p) => (p.category === category ? { ...p, emailEnabled } : p)));
    this.workflowApi.setNotificationPreference(category, emailEnabled).subscribe({
      next: () => this.toastService.success(this.translate.instant('notifications.preferenceSaved')),
      error: () => this.toastService.error(this.translate.instant('notifications.preferenceSaveFailed')),
    });
  }

  protected reload(page: number): void {
    this.loading.set(true);
    this.workflowApi.listMyNotifications(this.unreadOnly(), page).subscribe({
      next: (result) => {
        this.notifications.set([...result.items]);
        this.pageNumber.set(result.pageNumber);
        this.totalPages.set(Math.max(result.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('notifications.loadFailed'));
        this.loading.set(false);
      },
    });
  }

  protected open(notification: WorkflowNotification): void {
    if (!notification.readAt) {
      this.workflowApi.markNotificationRead(notification.id).subscribe({ next: () => undefined });
      this.notifications.update((items) =>
        items.map((n) => (n.id === notification.id ? { ...n, readAt: new Date().toISOString() } : n)));
    }

    if (notification.taskId) {
      this.router.navigate(['/tasks', notification.taskId]);
    } else if (notification.workflowInstanceId) {
      this.router.navigate(['/instances', notification.workflowInstanceId]);
    }
  }
}
