import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, statusBadgeTone, ToastService, type AppError } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { SURVEY_STATUSES, SURVEY_TYPES, Survey } from './survey.models';
import { SurveyService } from './survey.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-survey-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, FormsModule, RouterLink, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-list">
        <header class="contract-list__header">
          <h1>{{ 'surveys.list.title' | translate }}</h1>
          <gl-button routerLink="/surveys/new">{{ 'surveys.list.newButton' | translate }}</gl-button>
        </header>

        <div class="contract-list__filters">
          <label class="contract-list__field">
            {{ 'common.type' | translate }}
            <select class="contract-list__select" [ngModel]="surveyType()" (ngModelChange)="onTypeChange($event)">
              <option [ngValue]="null">{{ 'surveys.list.allTypes' | translate }}</option>
              @for (t of surveyTypes(); track t.value) {
                <option [ngValue]="t.value">{{ t.label }}</option>
              }
            </select>
          </label>
          <label class="contract-list__field">
            {{ 'common.status' | translate }}
            <select class="contract-list__select" [ngModel]="status()" (ngModelChange)="onStatusChange($event)">
              <option [ngValue]="null">{{ 'surveys.list.allStatuses' | translate }}</option>
              @for (s of statuses(); track s.value) {
                <option [ngValue]="s.value">{{ s.label }}</option>
              }
            </select>
          </label>
        </div>

        <div class="contract-list__table-wrap">
          <table class="contract-list__table">
            <thead>
              <tr>
                <th>{{ 'surveys.fields.title' | translate }}</th>
                <th>{{ 'common.type' | translate }}</th>
                <th>{{ 'surveys.list.columnAnonymous' | translate }}</th>
                <th>{{ 'surveys.detail.opensLabel' | translate }}</th>
                <th>{{ 'surveys.detail.closesLabel' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
              </tr>
            </thead>
            <tbody>
              @if (loading()) {
                <tr><td colspan="6" class="contract-list__loading">{{ 'surveys.list.loading' | translate }}</td></tr>
              } @else if (surveys().length === 0) {
                <tr><td colspan="6" class="contract-list__loading">{{ 'surveys.list.empty' | translate }}</td></tr>
              } @else {
                @for (s of surveys(); track s.id) {
                  <tr (click)="open(s)" class="contract-list__row">
                    <td>{{ s.title }}</td>
                    <td>{{ surveyTypeLabel(s.surveyType) }}</td>
                    <td>{{ (s.isAnonymous ? 'surveys.yes' : 'surveys.no') | translate }}</td>
                    <td>{{ s.opensAt ? s.opensAt.substring(0, 10) : '—' }}</td>
                    <td>{{ s.closesAt ? s.closesAt.substring(0, 10) : '—' }}</td>
                    <td><span class="contract-list__badge" [class]="'contract-list__badge--' + badgeTone(s.status)">{{ statusLabel(s.status) }}</span></td>
                  </tr>
                }
              }
            </tbody>
          </table>
        </div>

        @if (totalCount() > 0) {
          <div class="contract-list__pager">
            <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">{{ 'common.previous' | translate }}</gl-button>
            <span class="contract-list__pager-label">{{ translate.instant('common.pageOf', { page: pageNumber(), total: totalPages() }) }}</span>
            <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">{{ 'common.next' | translate }}</gl-button>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../requisitions/requisition-list.page.scss',
})
export class SurveyListPage {
  private readonly surveyService = inject(SurveyService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly surveyTypes = computed(() => {
    this.translate.currentLang();
    return SURVEY_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`surveys.types.${t.translationKey}`) }));
  });
  protected readonly statuses = computed(() => {
    this.translate.currentLang();
    return SURVEY_STATUSES.map((s) => ({ value: s.value, label: this.translate.instant(`surveys.statuses.${s.translationKey}`) }));
  });
  protected readonly surveys = signal<Survey[]>([]);
  protected readonly surveyType = signal<number | null>(null);
  protected readonly status = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);

  constructor() {
    this.load();
  }

  protected surveyTypeLabel(name: string): string {
    const type = SURVEY_TYPES.find((t) => t.name === name);
    return type ? this.translate.instant(`surveys.types.${type.translationKey}`) : name;
  }

  protected statusLabel(value: string): string {
    const status = SURVEY_STATUSES.find((s) => s.value === value);
    return status ? this.translate.instant(`surveys.statuses.${status.translationKey}`) : value;
  }

  protected onTypeChange(value: number | null): void {
    this.surveyType.set(value);
    this.pageNumber.set(1);
    this.load();
  }

  protected onStatusChange(value: string | null): void {
    this.status.set(value);
    this.pageNumber.set(1);
    this.load();
  }

  protected previousPage(): void {
    if (this.pageNumber() > 1) {
      this.pageNumber.update((page) => page - 1);
      this.load();
    }
  }

  protected nextPage(): void {
    if (this.pageNumber() < this.totalPages()) {
      this.pageNumber.update((page) => page + 1);
      this.load();
    }
  }

  protected open(survey: Survey): void {
    this.router.navigate(['/surveys', survey.id]);
  }

  private load(): void {
    this.loading.set(true);

    this.surveyService.list(this.surveyType(), this.status(), this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.surveys.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: (error: AppError) => {
        this.toastService.error(error.detail);
        this.loading.set(false);
      },
    });
  }
}
