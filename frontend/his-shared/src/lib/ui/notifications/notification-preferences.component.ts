import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { ToastService } from '../toast/toast.service';
import { NotificationPreference, notificationCategoryFallback, notificationCategoryIcon } from './notification.models';
import { NotificationService } from './notification.service';

/**
 * Settings → Notifications (HIS-066): every category with an in-app and an e-mail switch, saved
 * as one matrix. The in-app switch is what the alert handlers honour -- off means the category
 * never reaches the inbox. Escalation is shown locked on, because the server refuses to mute it.
 */
@Component({
  selector: 'gl-notification-preferences',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, ButtonModule, CheckboxModule],
  template: `
    <div class="gl-notify-prefs">
      <p class="gl-notify-prefs__intro">{{ t('notifications.preferencesIntro', 'Choose which kinds of notification reach you. Escalations always do.') }}</p>

      @if (loading()) {
        <p class="gl-notify-prefs__muted">{{ t('notifications.loading', 'Loading…') }}</p>
      } @else if (loadError()) {
        <p class="gl-notify-prefs__muted">{{ t('notifications.loadError', 'Notifications could not be loaded.') }}</p>
        <p-button severity="secondary" [outlined]="true" size="small" [label]="t('common.retry', 'Retry')" (onClick)="load()" />
      } @else {
        <table class="gl-notify-prefs__table">
          <thead>
            <tr>
              <th scope="col">{{ t('notifications.category', 'Category') }}</th>
              <th scope="col">{{ t('notifications.inApp', 'In app') }}</th>
              <th scope="col">{{ t('notifications.email', 'E-mail') }}</th>
            </tr>
          </thead>
          <tbody>
            @for (pref of preferences(); track pref.category) {
              <tr>
                <th scope="row" class="gl-notify-prefs__category">
                  <i class="pi {{ icon(pref.category) }}" aria-hidden="true"></i>
                  {{ categoryLabel(pref.category) }}
                  @if (pref.locked) {
                    <span class="gl-notify-prefs__locked">{{ t('notifications.locked', 'always on') }}</span>
                  }
                </th>
                <td>
                  <p-checkbox
                    [binary]="true"
                    [ngModel]="pref.inAppEnabled"
                    (ngModelChange)="set(pref.category, 'inAppEnabled', $event)"
                    [disabled]="pref.locked"
                    [inputId]="'pref-inapp-' + pref.category"
                    [ariaLabel]="categoryLabel(pref.category) + ' — ' + t('notifications.inApp', 'In app')"
                  />
                </td>
                <td>
                  <p-checkbox
                    [binary]="true"
                    [ngModel]="pref.emailEnabled"
                    (ngModelChange)="set(pref.category, 'emailEnabled', $event)"
                    [disabled]="pref.locked"
                    [inputId]="'pref-email-' + pref.category"
                    [ariaLabel]="categoryLabel(pref.category) + ' — ' + t('notifications.email', 'E-mail')"
                  />
                </td>
              </tr>
            }
          </tbody>
        </table>

        <div class="gl-notify-prefs__actions">
          <p-button icon="pi pi-save" [label]="t('common.save', 'Save')" [disabled]="!dirty() || saving()" [loading]="saving()" (onClick)="save()" />
        </div>
      }
    </div>
  `,
  styles: [
    `
      .gl-notify-prefs {
        display: flex;
        flex-direction: column;
        gap: var(--gl-space-4);
        max-width: 40rem;
      }

      .gl-notify-prefs__intro,
      .gl-notify-prefs__muted {
        margin: 0;
        color: var(--gl-color-text-muted);
      }

      .gl-notify-prefs__table {
        width: 100%;
        border-collapse: collapse;

        th,
        td {
          padding: var(--gl-space-2) var(--gl-space-3);
          border-bottom: 1px solid var(--gl-color-border);
          text-align: start;
        }

        thead th {
          color: var(--gl-color-text-muted);
          font-size: var(--gl-font-size-xs);
          text-transform: uppercase;
          letter-spacing: 0.04em;
        }
      }

      .gl-notify-prefs__category {
        display: flex;
        align-items: center;
        gap: var(--gl-space-2);
        font-weight: var(--gl-font-weight-medium);
      }

      .gl-notify-prefs__locked {
        padding: 0 var(--gl-space-2);
        border-radius: var(--gl-radius-full);
        background: var(--gl-color-neutral-bg);
        color: var(--gl-color-neutral-fg);
        font-size: var(--gl-font-size-xs);
      }

      .gl-notify-prefs__actions {
        display: flex;
        justify-content: flex-end;
      }
    `,
  ],
})
export class NotificationPreferencesComponent {
  private readonly notifications = inject(NotificationService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly preferences = signal<NotificationPreference[]>([]);
  protected readonly loading = signal(true);
  protected readonly loadError = signal(false);
  protected readonly saving = signal(false);
  protected readonly dirty = signal(false);

  constructor() {
    this.load();
  }

  protected t(key: string, fallback: string): string {
    this.translate.currentLang();
    const translated = this.translate.instant(key);
    return translated === key ? fallback : translated;
  }

  protected categoryLabel(category: string): string {
    return this.t(`notifications.categories.${category}`, notificationCategoryFallback(category));
  }

  protected icon(category: string): string {
    return notificationCategoryIcon(category);
  }

  protected set(category: string, field: 'inAppEnabled' | 'emailEnabled', value: boolean): void {
    this.preferences.update((rows) => rows.map((r) => (r.category === category && !r.locked ? { ...r, [field]: value } : r)));
    this.dirty.set(true);
  }

  protected load(): void {
    this.loading.set(true);
    this.loadError.set(false);
    this.notifications.preferences().subscribe({
      next: (rows) => {
        this.preferences.set(rows);
        this.dirty.set(false);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(true);
        this.loading.set(false);
      },
    });
  }

  protected save(): void {
    this.saving.set(true);
    this.notifications.savePreferences(this.preferences()).subscribe({
      next: (rows) => {
        this.preferences.set(rows);
        this.dirty.set(false);
        this.saving.set(false);
        this.toast.success(this.t('notifications.saved', 'Notification preferences saved.'));
      },
      error: () => {
        this.saving.set(false);
        this.toast.error(this.t('notifications.saveError', 'The preferences could not be saved.'));
      },
    });
  }
}
