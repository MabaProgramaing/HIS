import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ToastService, localDateKey } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { HR_CALENDAR_CATEGORIES, HrCalendarEvent } from './hr-calendar.models';
import { HrCalendarService } from './hr-calendar.service';

/** Reference entity types (see GetHrCalendarEventsQueryHandler) that this app already has a real detail route for. */
const DETAIL_ROUTES: Record<string, (id: string) => readonly string[]> = {
  EmploymentContract: (id) => ['/contracts', id],
  Credential: (id) => ['/credentials', id],
  RosterPeriod: (id) => ['/roster-periods', id],
  ProbationRecord: (id) => ['/probation', id],
  PayrollRun: (id) => ['/payroll-runs', id],
};

function toDateInput(date: Date): string {
  return localDateKey(date);
}

function today(): string {
  return toDateInput(new Date());
}

function todayPlusDays(days: number): string {
  const date = new Date();
  date.setDate(date.getDate() + days);
  return toDateInput(date);
}

@Component({
  selector: 'his-hr-hr-calendar-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="dashboard-page">
        <h1>{{ 'hrCalendar.title' | translate }}</h1>

        <div class="dashboard-page__filters">
          <label class="dashboard-page__field">
            {{ 'hrCalendar.from' | translate }}
            <input class="dashboard-page__select" type="date" [ngModel]="from()" (ngModelChange)="onFromChange($event)" />
          </label>

          <label class="dashboard-page__field">
            {{ 'hrCalendar.to' | translate }}
            <input class="dashboard-page__select" type="date" [ngModel]="to()" (ngModelChange)="onToChange($event)" />
          </label>

          <label class="dashboard-page__field">
            {{ 'common.facility' | translate }}
            <select class="dashboard-page__select" [ngModel]="facilityId()" (ngModelChange)="onFacilityChange($event)">
              <option [ngValue]="null">{{ 'hrCalendar.allFacilities' | translate }}</option>
              @for (facility of facilities(); track facility.id) {
                <option [ngValue]="facility.id">{{ facility.name }}</option>
              }
            </select>
          </label>
        </div>

        <div class="hr-calendar-page__categories">
          @for (category of categories(); track category.value) {
            <label class="dashboard-page__checkbox">
              <input type="checkbox" [checked]="isSelected(category.value)" (change)="toggleCategory(category.value)" />
              {{ category.label }}
            </label>
          }
        </div>

        @if (loading()) {
          <p class="dashboard-page__empty">{{ 'hrCalendar.loading' | translate }}</p>
        } @else if (selectedCategories().length === 0) {
          <p class="dashboard-page__empty">{{ 'hrCalendar.noCategoriesSelected' | translate }}</p>
        } @else if (events().length === 0) {
          <p class="dashboard-page__empty">{{ 'hrCalendar.noResults' | translate }}</p>
        } @else {
          <div class="dashboard-page__table-wrap">
            <table class="dashboard-page__table">
              <thead>
                <tr>
                  <th>{{ 'hrCalendar.columnDate' | translate }}</th>
                  <th>{{ 'hrCalendar.columnEndDate' | translate }}</th>
                  <th>{{ 'hrCalendar.columnCategory' | translate }}</th>
                  <th>{{ 'hrCalendar.columnTitle' | translate }}</th>
                  <th>{{ 'common.facility' | translate }}</th>
                </tr>
              </thead>
              <tbody>
                @for (event of events(); track event.referenceEntityType + event.referenceEntityId + event.date) {
                  <tr
                    [class.hr-calendar-page__row--linked]="isLinked(event)"
                    (click)="open(event)"
                  >
                    <td>{{ event.date }}</td>
                    <td>{{ event.endDate ?? '—' }}</td>
                    <td><span class="dashboard-page__badge" [class.dashboard-page__badge--danger]="isExpiration(event)">{{ categoryLabel(event.category) }}</span></td>
                    <td>{{ event.title }}</td>
                    <td>{{ facilityName(event.facilityId) }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrls: ['../workforce-planning/workforce-planning.page.scss', './hr-calendar.page.scss'],
})
export class HrCalendarPage {
  private readonly hrCalendarService = inject(HrCalendarService);
  private readonly facilityService = inject(FacilityService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);

  protected readonly categories = computed(() => {
    this.translate.currentLang();
    return HR_CALENDAR_CATEGORIES.map((c) => ({ value: c.value, label: this.translate.instant(`hrCalendar.categories.${c.translationKey}`) }));
  });

  protected readonly facilities = signal<Facility[]>([]);
  protected readonly facilityId = signal<string | null>(null);
  protected readonly from = signal(today());
  protected readonly to = signal(todayPlusDays(30));
  protected readonly selectedCategories = signal<string[]>(HR_CALENDAR_CATEGORIES.map((c) => c.value));
  protected readonly events = signal<HrCalendarEvent[]>([]);
  protected readonly loading = signal(false);

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.load();
  }

  protected isSelected(category: string): boolean {
    return this.selectedCategories().includes(category);
  }

  protected toggleCategory(category: string): void {
    const current = this.selectedCategories();
    this.selectedCategories.set(current.includes(category) ? current.filter((c) => c !== category) : [...current, category]);
    this.load();
  }

  protected onFromChange(value: string): void {
    this.from.set(value);
    this.load();
  }

  protected onToChange(value: string): void {
    this.to.set(value);
    this.load();
  }

  protected onFacilityChange(value: string | null): void {
    this.facilityId.set(value);
    this.load();
  }

  protected facilityName(facilityId: string | null): string {
    if (!facilityId) {
      return this.translate.instant('hrCalendar.allFacilities');
    }

    return this.facilities().find((f) => f.id === facilityId)?.name ?? '—';
  }

  protected categoryLabel(category: string): string {
    const match = HR_CALENDAR_CATEGORIES.find((c) => c.value === category);
    return match ? this.translate.instant(`hrCalendar.categories.${match.translationKey}`) : category;
  }

  protected isExpiration(event: HrCalendarEvent): boolean {
    return event.category === 'ContractExpiration' || event.category === 'CredentialExpiration';
  }

  protected isLinked(event: HrCalendarEvent): boolean {
    return event.referenceEntityType in DETAIL_ROUTES;
  }

  protected open(event: HrCalendarEvent): void {
    const routeFactory = DETAIL_ROUTES[event.referenceEntityType];

    if (routeFactory) {
      this.router.navigate([...routeFactory(event.referenceEntityId)]);
    }
  }

  private load(): void {
    const categories = this.selectedCategories();

    if (categories.length === 0) {
      this.events.set([]);
      return;
    }

    this.loading.set(true);

    this.hrCalendarService.getEvents(this.from(), this.to(), this.facilityId(), categories).subscribe({
      next: (events) => {
        this.events.set(events);
        this.loading.set(false);
      },
      error: (err) => {
        this.toastService.error(err?.title ?? this.translate.instant('hrCalendar.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
