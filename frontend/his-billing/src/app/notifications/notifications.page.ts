import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { AppShellLayoutComponent, ToastService, type AppError } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { TagModule } from 'primeng/tag';
import { BillingNavComponent } from '../shared/billing-nav.component';
import {
  BillingNotificationsService,
  MyNotification,
  MyNotificationPreferences,
  NotificationChannel,
} from './notifications.service';

@Component({
  selector: 'his-billing-notifications-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonModule, CardModule, DatePipe, TagModule, TranslatePipe, BillingNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="notif-page">
        <header class="notif-page__header">
          <div>
            <h1>{{ 'notifications.title' | translate }}</h1>
            <p class="notif-page__subtitle">
              {{ 'notifications.subtitle' | translate }}
            </p>
          </div>
          <p-button severity="secondary" [outlined]="true" icon="pi pi-refresh" [label]="'notifications.checkNow' | translate" [loading]="running()" (onClick)="runNow()" />
        </header>

        <p-card>
          <ng-template #header>
            <div class="notif-page__card-header">
              <span class="notif-page__card-title">{{ 'notifications.inbox' | translate }} @if (unread() > 0) { <p-tag severity="danger" [value]="'notifications.unreadCount' | translate: { count: unread() }" /> }</span>
              <p-button severity="secondary" [text]="true" [label]="'notifications.markAllRead' | translate" [disabled]="unread() === 0" (onClick)="markAllRead()" />
            </div>
          </ng-template>

          @if (items().length === 0) {
            <div class="notif-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-inbox" aria-hidden="true"></i></span>
              <p class="billing-empty__title">{{ 'notifications.emptyTitle' | translate }}</p>
              <p class="billing-empty__subtitle">{{ 'notifications.emptySubtitle' | translate }}</p>
            </div>
          } @else {
            <ul class="notif-page__list">
              @for (item of items(); track item.id) {
                <li [class.notif-page__item--unread]="!item.isRead" dir="auto">
                  <div class="notif-page__item-head">
                    <p-tag [severity]="item.severity === 'High' ? 'danger' : 'warn'" [value]="('notifications.severity.' + item.severity) | translate" />
                    <strong>{{ item.title }}</strong>
                    <span class="notif-page__when">{{ item.occurredAt | date: 'medium' }}</span>
                  </div>
                  <p class="notif-page__body">{{ item.body }}</p>
                  @if (!item.isRead) {
                    <p-button severity="secondary" [text]="true" size="small" [label]="'notifications.markRead' | translate" (onClick)="markRead(item)" />
                  }
                </li>
              }
            </ul>
          }
        </p-card>

        @if (prefs(); as p) {
          <p-card [header]="'notifications.preferencesTitle' | translate">
            <div class="notif-page__language">
              <label for="notif-language">{{ 'notifications.language' | translate }}</label>
              <select id="notif-language" class="notif-page__select" [value]="language()" (change)="language.set($any($event.target).value)">
                <option value="en">{{ 'notifications.languageEn' | translate }}</option>
                <option value="ar">{{ 'notifications.languageAr' | translate }}</option>
              </select>
            </div>

            @if (p.alerts.length === 0) {
              <p class="notif-page__hint">{{ 'notifications.noAlertsAccess' | translate }}</p>
            } @else {
              <table class="notif-page__matrix">
                <thead>
                  <tr>
                    <th>{{ 'notifications.alert' | translate }}</th>
                    @for (channel of p.channels; track channel.channel) {
                      <th [class.notif-page__col--off]="!channel.available">
                        {{ label(channel.channel) | translate }}
                        @if (!channel.available) {
                          <span class="notif-page__hint">{{ 'notifications.noProvider' | translate }}</span>
                        }
                      </th>
                    }
                  </tr>
                </thead>
                <tbody>
                  @for (alert of p.alerts; track alert.alertType) {
                    <tr>
                      <td>{{ alert.title }}</td>
                      @for (channel of p.channels; track channel.channel) {
                        <td>
                          <input
                            type="checkbox"
                            [attr.aria-label]="'notifications.alertByChannel' | translate: { alert: alert.title, channel: (label(channel.channel) | translate) }"
                            [checked]="isOn(alert.alertType, channel.channel)"
                            [disabled]="!channel.available"
                            (change)="toggle(alert.alertType, channel.channel, $any($event.target).checked)"
                          />
                        </td>
                      }
                    </tr>
                  }
                </tbody>
              </table>
            }

            <div class="notif-page__actions">
              <p-button [label]="'common.save' | translate" [loading]="saving()" (onClick)="save()" />
            </div>
          </p-card>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './notifications.page.scss',
})
export class NotificationsPage {
  private readonly service = inject(BillingNotificationsService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly items = signal<MyNotification[]>([]);
  protected readonly unread = signal(0);
  protected readonly prefs = signal<MyNotificationPreferences | null>(null);
  protected readonly language = signal<'en' | 'ar'>('en');
  protected readonly running = signal(false);
  protected readonly saving = signal(false);

  /** Choices being edited, keyed "AlertType|Channel"; anything not in here shows the server's value. */
  private readonly edits = signal<Record<string, boolean>>({});

  constructor() {
    this.loadInbox();
    this.loadPreferences();
  }

  protected label(channel: NotificationChannel): string {
    return `notifications.channel.${channel}`;
  }

  protected isOn(alertType: string, channel: NotificationChannel): boolean {
    const edited = this.edits()[`${alertType}|${channel}`];

    return edited ?? this.prefs()?.alerts.find((a) => a.alertType === alertType)?.enabled[channel] ?? false;
  }

  protected toggle(alertType: string, channel: NotificationChannel, on: boolean): void {
    this.edits.update((current) => ({ ...current, [`${alertType}|${channel}`]: on }));
  }

  protected save(): void {
    const changes = Object.entries(this.edits()).map(([key, isEnabled]) => {
      const [alertType, channel] = key.split('|') as [string, NotificationChannel];
      return { alertType, channel, isEnabled };
    });

    this.saving.set(true);

    this.service.setPreferences({ preferences: changes, language: this.language() }).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('notifications.settingsSaved'));
        this.saving.set(false);
        this.edits.set({});
        this.loadPreferences();
        this.loadInbox();
      },
      error: (err: AppError) => {
        this.toastService.error(err.detail);
        this.saving.set(false);
      },
    });
  }

  protected markRead(item: MyNotification): void {
    this.service.markRead(item.id).subscribe({
      next: () => this.loadInbox(),
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  protected markAllRead(): void {
    this.service.markAllRead().subscribe({
      next: () => this.loadInbox(),
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  protected runNow(): void {
    this.running.set(true);

    this.service.run().subscribe({
      next: (result) => {
        this.running.set(false);
        this.toastService.success(
          result.created === 0
            ? this.translate.instant('notifications.runNothingNew')
            : this.translate.instant('notifications.runCreated', { created: result.created, users: result.usersConsidered }),
        );
        this.loadInbox();
      },
      error: (err: AppError) => {
        this.running.set(false);
        this.toastService.error(err.detail);
      },
    });
  }

  private loadInbox(): void {
    this.service.list().subscribe((result) => {
      this.items.set(result.items);
      this.unread.set(result.unread);
    });
  }

  private loadPreferences(): void {
    this.service.preferences().subscribe((preferences) => {
      this.prefs.set(preferences);
      this.language.set(preferences.language);
    });
  }
}
