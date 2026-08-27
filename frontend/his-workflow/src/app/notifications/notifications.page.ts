import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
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
    CheckboxModule, TagModule, WorkflowNavComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-workflow-nav />
      </div>

      <div class="notifications">
        <header class="notifications__header">
          <h1>Notifications</h1>
          <label class="notifications__filter" for="unreadOnly">
            <p-checkbox
              inputId="unreadOnly"
              [binary]="true"
              [ngModel]="unreadOnly()"
              (ngModelChange)="unreadOnly.set($event); reload(1)"
            />
            <span>Unread only</span>
          </label>
        </header>

        @if (notifications().length === 0 && !loading()) {
          <p class="notifications__empty">Nothing here — you are all caught up.</p>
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
                <strong>{{ notification.title }}</strong>
                <p-tag
                  [severity]="notification.category === 'escalation' ? 'danger'
                    : notification.category === 'sla-reminder' ? 'warn' : 'info'"
                  [value]="notification.category"
                />
              </div>
              <p class="notifications__body">{{ notification.body }}</p>
              <span class="notifications__time">{{ notification.createdAt | date: 'MMM d, y HH:mm' }}</span>
            </li>
          }
        </ul>

        <footer class="notifications__pager">
          <gl-button variant="ghost" [disabled]="pageNumber() <= 1" (click)="reload(pageNumber() - 1)">
            Previous
          </gl-button>
          <span>Page {{ pageNumber() }} of {{ totalPages() }}</span>
          <gl-button variant="ghost" [disabled]="pageNumber() >= totalPages()" (click)="reload(pageNumber() + 1)">
            Next
          </gl-button>
        </footer>
      </div>
    </gl-app-shell-layout>
  `,
})
export class NotificationsPage {
  private readonly workflowApi = inject(WorkflowApiService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly notifications = signal<WorkflowNotification[]>([]);
  protected readonly loading = signal(true);
  protected readonly unreadOnly = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalPages = signal(1);

  constructor() {
    this.reload(1);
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
        this.toastService.error('Failed to load notifications.');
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
