import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { notificationText } from './notification-text';
import { interval } from 'rxjs';
import { ButtonModule } from 'primeng/button';
import {
  AppNotification,
  NOTIFICATION_CATEGORY_ORDER,
  notificationCategoryFallback,
  notificationCategoryIcon,
} from './notification.models';
import { NOTIFICATION_POLL_MS, NotificationService } from './notification.service';

export interface NotificationGroup {
  category: string;
  items: AppNotification[];
  unread: number;
}

/** Newest first inside each group; groups in the platform's category order, empty ones dropped. */
export function groupNotifications(items: AppNotification[]): NotificationGroup[] {
  const known = new Map<string, AppNotification[]>();
  for (const item of items) {
    known.set(item.category, [...(known.get(item.category) ?? []), item]);
  }
  const order = [...NOTIFICATION_CATEGORY_ORDER, ...[...known.keys()].filter((c) => !NOTIFICATION_CATEGORY_ORDER.includes(c))];
  return order
    .filter((category) => known.has(category))
    .map((category) => {
      const rows = known.get(category) ?? [];
      return { category, items: rows, unread: rows.filter((r) => !r.readAt).length };
    });
}

/**
 * The bell in every shell (HIS-066): an unread badge polled every 60 s, and a panel of the
 * caller's inbox grouped by category -- inventory alert, pharmacy alert, workflow task, system --
 * with mark-read, mark-all, and each row a way into the screen it is about. Opening a row marks it
 * read and follows its deep link, inside this app or into another module.
 */
@Component({
  selector: 'gl-notification-bell',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, RouterLink, ButtonModule],
  host: { '(document:keydown.escape)': 'close()', '(document:click)': 'onDocumentClick($event)' },
  template: `
    <div class="gl-bell">
      <button
        type="button"
        class="gl-bell__button"
        [class.gl-bell__button--open]="open()"
        [attr.aria-label]="bellLabel()"
        [attr.aria-expanded]="open()"
        aria-haspopup="dialog"
        aria-controls="gl-bell-panel"
        (click)="toggle()"
      >
        <i class="pi pi-bell" aria-hidden="true"></i>
        @if (unread() > 0) {
          <span class="gl-bell__badge" aria-hidden="true">{{ unread() > 99 ? '99+' : unread() }}</span>
        }
      </button>

      @if (open()) {
        <div class="gl-bell__panel" id="gl-bell-panel" role="dialog" [attr.aria-label]="t('notifications.title', 'Notifications')">
          <header class="gl-bell__head">
            <h2 class="gl-bell__title">{{ t('notifications.title', 'Notifications') }}</h2>
            <div class="gl-bell__head-actions">
              @if (unread() > 0) {
                <p-button [text]="true" size="small" icon="pi pi-check" [label]="t('notifications.markAllRead', 'Mark all read')" (onClick)="markAllRead(null)" />
              }
              @if (settingsRoute()) {
                <p-button [text]="true" size="small" icon="pi pi-cog" [attr.aria-label]="t('notifications.settings', 'Notification settings')" [routerLink]="settingsRoute()" (onClick)="close()" />
              }
            </div>
          </header>

          <div class="gl-bell__body">
            @if (loading()) {
              <p class="gl-bell__empty">{{ t('notifications.loading', 'Loading…') }}</p>
            } @else if (error()) {
              <p class="gl-bell__empty">{{ t('notifications.loadError', 'Notifications could not be loaded.') }}</p>
            } @else {
              @for (group of groups(); track group.category) {
                <section class="gl-bell__group" [attr.aria-label]="categoryLabel(group.category)">
                  <header class="gl-bell__group-head">
                    <i class="pi {{ icon(group.category) }}" aria-hidden="true"></i>
                    <span class="gl-bell__group-title">{{ categoryLabel(group.category) }}</span>
                    @if (group.unread > 0) {
                      <span class="gl-bell__group-count">{{ group.unread }}</span>
                      <button type="button" class="gl-bell__link" (click)="markAllRead(group.category)">
                        {{ t('notifications.markGroupRead', 'Mark read') }}
                      </button>
                    }
                  </header>
                  <ul class="gl-bell__list">
                    @for (item of group.items; track item.id) {
                      <li class="gl-bell__item" [class.gl-bell__item--unread]="!item.readAt">
                        <button type="button" class="gl-bell__item-button" (click)="openItem(item)">
                          <span class="gl-bell__item-title">{{ titleOf(item) }}</span>
                          <span class="gl-bell__item-body">{{ bodyOf(item) }}</span>
                          <span class="gl-bell__item-time">
                            {{ item.createdAt | date: 'short' }}
                            @if (item.deepLink && toAppRoute(item.deepLink) === null) {
                              <i class="pi pi-external-link" aria-hidden="true"></i>
                            }
                          </span>
                        </button>
                      </li>
                    }
                  </ul>
                </section>
              } @empty {
                <p class="gl-bell__empty">{{ t('notifications.empty', 'Nothing for you right now.') }}</p>
              }
            }
          </div>
        </div>
      }
    </div>
  `,
  styleUrl: './notification-bell.component.scss',
})
export class NotificationBellComponent {
  private readonly notifications = inject(NotificationService);
  private readonly translate = inject(TranslateService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly destroyRef = inject(DestroyRef);

  /** Where the gear goes: the host app's notification settings route. */
  /** Empty hides the settings shortcut, for an app (the shell) that has no settings page of its own. */
  readonly settingsRoute = input<string>('/notification-settings');

  protected readonly open = signal(false);
  protected readonly loading = signal(false);
  protected readonly error = signal(false);
  protected readonly items = signal<AppNotification[]>([]);

  protected readonly unread = computed(() => this.notifications.badge().unread);
  protected readonly groups = computed(() => groupNotifications(this.items()));
  protected readonly bellLabel = computed(() =>
    this.unread() > 0
      ? `${this.t('notifications.title', 'Notifications')}: ${this.unread()} ${this.t('notifications.unread', 'unread')}`
      : this.t('notifications.title', 'Notifications'),
  );

  constructor() {
    this.poll();
    interval(NOTIFICATION_POLL_MS)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        if (typeof document === 'undefined' || !document.hidden) {
          this.poll();
        }
      });
  }

  protected titleOf(item: AppNotification): string {
    this.translate.currentLang();
    return notificationText(this.translate, item.titleKey, item.messageParams, item.title);
  }

  protected bodyOf(item: AppNotification): string {
    this.translate.currentLang();
    return notificationText(this.translate, item.bodyKey, item.messageParams, item.body);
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

  protected toAppRoute(deepLink: string): string | null {
    return this.notifications.toAppRoute(deepLink);
  }

  protected toggle(): void {
    if (this.open()) {
      this.close();
    } else {
      this.open.set(true);
      this.load();
    }
  }

  protected close(): void {
    this.open.set(false);
  }

  protected onDocumentClick(event: Event): void {
    if (this.open() && !this.host.nativeElement.contains(event.target as Node)) {
      this.close();
    }
  }

  protected openItem(item: AppNotification): void {
    if (!item.readAt) {
      this.items.update((rows) => rows.map((r) => (r.id === item.id ? { ...r, readAt: new Date().toISOString() } : r)));
      this.notifications.markRead(item.id).subscribe({ next: () => this.poll(), error: () => undefined });
    }
    this.close();
    this.notifications.open(item);
  }

  protected markAllRead(category: string | null): void {
    const now = new Date().toISOString();
    this.items.update((rows) => rows.map((r) => (!r.readAt && (category === null || r.category === category) ? { ...r, readAt: now } : r)));
    this.notifications.markAllRead(category).subscribe({ next: () => this.poll(), error: () => this.poll() });
  }

  private load(): void {
    this.loading.set(true);
    this.error.set(false);
    this.notifications.list({ pageSize: 50 }).subscribe({
      next: (page) => {
        this.items.set(page.items);
        this.loading.set(false);
      },
      error: () => {
        this.error.set(true);
        this.loading.set(false);
      },
    });
  }

  private poll(): void {
    this.notifications.refreshBadge().subscribe({ error: () => undefined });
  }
}
