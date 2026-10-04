import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AppShellLayoutComponent, AuthService, ButtonComponent, PageHeaderComponent, localDateKey } from '@greenland/his-shared';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { FollowUpCalendarItem, FollowUpService } from '../follow-ups/follow-up.service';
import { buildMonthGrid, weekdayOrder } from './month-grid';

/**
 * Screen: Calendar (the Figma sidebar's last entry). The follow-ups the hospital has asked patients to
 * come back for, laid out by the day they are due -- the EMR has no appointment book of its own, and
 * this is the part of one it does have. Each entry opens the patient's chart.
 */
@Component({
  selector: 'his-emr-follow-up-calendar-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, EmrNavComponent, PageHeaderComponent, ButtonComponent, RouterLink, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="calendar">
        <gl-page-header icon="pi-calendar" [title]="'emr.s.calendar' | translate" [subtitle]="'emr.s.calendarSubtitle' | translate">
          <div gl-page-header-actions class="calendar__toolbar">
            <label class="calendar__mine">
              <input type="checkbox" [checked]="mineOnly()" (change)="toggleMine()" />
              {{ 'emr.s.myFollowUpsOnly' | translate }}
            </label>
            <gl-button variant="secondary" (pressed)="goToday()">{{ 'emr.s.today' | translate }}</gl-button>
          </div>
        </gl-page-header>

        <section class="calendar__panel">
          <div class="calendar__month">
            <button type="button" class="calendar__nav" [attr.aria-label]="'emr.s.previousMonth' | translate" (click)="shift(-1)">
              <i class="pi pi-chevron-left calendar__chevron" aria-hidden="true"></i>
            </button>
            <h2 class="calendar__month-title" aria-live="polite">{{ monthTitle() }}</h2>
            <button type="button" class="calendar__nav" [attr.aria-label]="'emr.s.nextMonth' | translate" (click)="shift(1)">
              <i class="pi pi-chevron-right calendar__chevron" aria-hidden="true"></i>
            </button>
            @if (loading()) {
              <i class="pi pi-spin pi-spinner calendar__loading" aria-hidden="true"></i>
            }
          </div>

          @if (failed()) {
            <p class="calendar__error" role="alert">{{ 'emr.s.calendarLoadFailed' | translate }}</p>
          }

          <div class="calendar__grid" role="grid" [attr.aria-label]="monthTitle()">
            @for (weekday of weekdays(); track $index) {
              <div class="calendar__weekday" role="columnheader">{{ weekday }}</div>
            }

            @for (day of grid().days; track day.date) {
              <div
                class="calendar__day"
                role="gridcell"
                [class.calendar__day--outside]="!day.inMonth"
                [class.calendar__day--today]="day.date === today"
              >
                <span class="calendar__day-number">{{ day.dayOfMonth }}</span>
                @for (item of byDay().get(day.date) ?? []; track item.id) {
                  <a
                    class="calendar__entry calendar__entry--{{ item.status.toLowerCase() }}"
                    [routerLink]="['/patients', item.patientId]"
                    [title]="item.patientFirstName + ' ' + item.patientLastName + ' · ' + item.specialty"
                  >
                    <span class="calendar__entry-name">{{ item.patientFirstName }} {{ item.patientLastName }}</span>
                    <span class="calendar__entry-meta">{{ item.specialty }}</span>
                  </a>
                }
              </div>
            }
          </div>

          <ul class="calendar__legend" role="list">
            @for (status of statuses; track status) {
              <li><span class="calendar__swatch calendar__entry--{{ status.toLowerCase() }}"></span>{{ 'emr.s.followUpStatus' + status | translate }}</li>
            }
          </ul>
        </section>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './follow-up-calendar.page.scss',
})
export class FollowUpCalendarPage {
  private readonly followUps = inject(FollowUpService);
  private readonly auth = inject(AuthService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  // The grid's cells are UTC calendar dates; "today" is the viewer's local day, keyed the same way.
  protected readonly today = localDateKey();
  protected readonly statuses = ['Planned', 'Scheduled', 'Completed', 'Cancelled'] as const;

  private readonly cursor = signal(this.currentMonth());
  protected readonly mineOnly = signal(false);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);
  private readonly items = signal<FollowUpCalendarItem[]>([]);
  /** Only the latest request may land: paging fast must not let an older month overwrite a newer one. */
  private requestId = 0;

  protected readonly grid = computed(() => buildMonthGrid(this.cursor().year, this.cursor().month));

  protected readonly byDay = computed(() => {
    const map = new Map<string, FollowUpCalendarItem[]>();
    for (const item of this.items()) {
      const list = map.get(item.recommendedDate) ?? [];
      list.push(item);
      map.set(item.recommendedDate, list);
    }
    return map;
  });

  protected readonly monthTitle = computed(() => {
    const { year, month } = this.cursor();
    return new Intl.DateTimeFormat(this.locale(), { month: 'long', year: 'numeric', timeZone: 'UTC' }).format(
      new Date(Date.UTC(year, month, 1)),
    );
  });

  protected readonly weekdays = computed(() => {
    const format = new Intl.DateTimeFormat(this.locale(), { weekday: 'short', timeZone: 'UTC' });
    // 2026-10-04 is a Sunday; day n of that week is weekday n.
    return weekdayOrder().map((weekday) => format.format(new Date(Date.UTC(2026, 9, 4 + weekday))));
  });

  constructor() {
    this.load();
  }

  protected shift(months: number): void {
    const { year, month } = this.cursor();
    const next = new Date(Date.UTC(year, month + months, 1));
    this.cursor.set({ year: next.getUTCFullYear(), month: next.getUTCMonth() });
    this.load();
  }

  protected goToday(): void {
    this.cursor.set(this.currentMonth());
    this.load();
  }

  protected toggleMine(): void {
    this.mineOnly.update((value) => !value);
    this.load();
  }

  private load(): void {
    const { from, to } = this.grid();
    const provider = this.mineOnly() ? (this.auth.currentUser()?.userId ?? null) : null;

    const id = ++this.requestId;
    this.loading.set(true);
    this.failed.set(false);
    this.followUps
      .calendar(from, to, provider)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (items) => {
          if (id !== this.requestId) {
            return;
          }
          this.items.set(items);
          this.loading.set(false);
        },
        error: () => {
          if (id !== this.requestId) {
            return;
          }
          this.items.set([]);
          this.loading.set(false);
          this.failed.set(true);
        },
      });
  }

  private locale(): string {
    return this.translate.currentLang() === 'ar' ? 'ar' : 'en-GB';
  }

  private currentMonth(): { year: number; month: number } {
    const now = new Date();
    return { year: now.getUTCFullYear(), month: now.getUTCMonth() };
  }
}
