import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { AppShellLayoutComponent, ToastService, type AppError } from '@greenland/his-shared';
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

const CHANNEL_LABEL: Record<NotificationChannel, string> = {
  InApp: 'In-app',
  Email: 'Email',
  Sms: 'SMS',
  WhatsApp: 'WhatsApp',
  Push: 'Push',
};

@Component({
  selector: 'his-billing-notifications-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonModule, CardModule, DatePipe, TagModule, BillingNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="notif-page">
        <header class="notif-page__header">
          <div>
            <h1>Notifications</h1>
            <p class="notif-page__subtitle">
              What needs attention in Billing, delivered to you once a day on the channels you choose. You are only told about what
              your access lets you see.
            </p>
          </div>
          <p-button severity="secondary" [outlined]="true" icon="pi pi-refresh" label="Check now" [loading]="running()" (onClick)="runNow()" />
        </header>

        <p-card>
          <ng-template #header>
            <div class="notif-page__card-header">
              <span class="notif-page__card-title">Inbox @if (unread() > 0) { <p-tag severity="danger" [value]="unread() + ' unread'" /> }</span>
              <p-button severity="secondary" [text]="true" label="Mark all read" [disabled]="unread() === 0" (onClick)="markAllRead()" />
            </div>
          </ng-template>

          @if (items().length === 0) {
            <div class="notif-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-inbox" aria-hidden="true"></i></span>
              <p class="billing-empty__title">Nothing here</p>
              <p class="billing-empty__subtitle">New notifications appear when something needs your attention.</p>
            </div>
          } @else {
            <ul class="notif-page__list">
              @for (item of items(); track item.id) {
                <li [class.notif-page__item--unread]="!item.isRead" dir="auto">
                  <div class="notif-page__item-head">
                    <p-tag [severity]="item.severity === 'High' ? 'danger' : 'warn'" [value]="item.severity" />
                    <strong>{{ item.title }}</strong>
                    <span class="notif-page__when">{{ item.occurredAt | date: 'medium' }}</span>
                  </div>
                  <p class="notif-page__body">{{ item.body }}</p>
                  @if (!item.isRead) {
                    <p-button severity="secondary" [text]="true" size="small" label="Mark read" (onClick)="markRead(item)" />
                  }
                </li>
              }
            </ul>
          }
        </p-card>

        @if (prefs(); as p) {
          <p-card header="What you are told, and where">
            <div class="notif-page__language">
              <label for="notif-language">Language</label>
              <select id="notif-language" class="notif-page__select" [value]="language()" (change)="language.set($any($event.target).value)">
                <option value="en">English</option>
                <option value="ar">العربية</option>
              </select>
            </div>

            @if (p.alerts.length === 0) {
              <p class="notif-page__hint">Your access does not include any Billing alerts.</p>
            } @else {
              <table class="notif-page__matrix">
                <thead>
                  <tr>
                    <th>Alert</th>
                    @for (channel of p.channels; track channel.channel) {
                      <th [class.notif-page__col--off]="!channel.available">
                        {{ label(channel.channel) }}
                        @if (!channel.available) {
                          <span class="notif-page__hint">no provider set up</span>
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
                            [attr.aria-label]="alert.title + ' by ' + label(channel.channel)"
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
              <p-button label="Save" [loading]="saving()" (onClick)="save()" />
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
    return CHANNEL_LABEL[channel];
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
        this.toastService.success('Notification settings saved.');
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
            ? 'Checked -- nothing new to tell anyone today.'
            : `Checked -- ${result.created} notification(s) created for ${result.usersConsidered} user(s).`,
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
