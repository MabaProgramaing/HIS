import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { FormsModule } from '@angular/forms';
import { HrNavComponent } from '../shared/hr-nav.component';
import { BusinessRuleDefinition } from './business-rules.models';
import { BusinessRulesService } from './business-rules.service';

@Component({
  selector: 'his-hr-business-rule-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, RouterLink, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <header style="display: flex; align-items: center; justify-content: space-between;">
          <h1>{{ 'businessRules.list.title' | translate }}</h1>
          <gl-button routerLink="/business-rules/new">{{ 'businessRules.list.new' | translate }}</gl-button>
        </header>

        <section class="master-data-page__card">
          <div class="master-data-page__form" style="flex-direction: row; flex-wrap: wrap; gap: var(--gl-space-4);">
            <gl-input
              [label]="'businessRules.list.category' | translate"
              [placeholder]="'businessRules.list.categoryPlaceholder' | translate"
              [ngModel]="categoryFilter()"
              (ngModelChange)="onCategoryFilterChange($event)"
              [ngModelOptions]="{ standalone: true }"
            />

            <label class="master-data-page__field">
              {{ 'common.status' | translate }}
              <select class="master-data-page__select" [ngModel]="activeFilter()" (ngModelChange)="onActiveFilterChange($event)">
                <option [ngValue]="null">{{ 'businessRules.list.allStatuses' | translate }}</option>
                <option [ngValue]="true">{{ 'common.active' | translate }}</option>
                <option [ngValue]="false">{{ 'common.inactive' | translate }}</option>
              </select>
            </label>
          </div>

          @if (loading()) {
            <p class="master-data-page__empty">{{ 'businessRules.list.loading' | translate }}</p>
          } @else if (rules().length === 0) {
            <p class="master-data-page__empty">{{ 'businessRules.list.noResults' | translate }}</p>
          } @else {
            <div class="master-data-page__table-wrap">
              <table class="master-data-page__table">
                <thead>
                  <tr>
                    <th>{{ 'businessRules.list.key' | translate }}</th>
                    <th>{{ 'common.name' | translate }}</th>
                    <th>{{ 'businessRules.list.category' | translate }}</th>
                    <th>{{ 'businessRules.list.priority' | translate }}</th>
                    <th>{{ 'businessRules.list.effectiveFrom' | translate }}</th>
                    <th>{{ 'businessRules.list.effectiveTo' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (r of rules(); track r.id) {
                    <tr (click)="open(r)" class="master-data-page__row">
                      <td class="master-data-page__code">{{ r.key }}</td>
                      <td>{{ r.name }}</td>
                      <td>{{ r.category }}</td>
                      <td>{{ r.priority }}</td>
                      <td>{{ r.effectiveFrom }}</td>
                      <td>{{ r.effectiveTo ?? '—' }}</td>
                      <td>{{ (r.isActive ? 'common.active' : 'common.inactive') | translate }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        </section>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class BusinessRuleListPage {
  private readonly rulesService = inject(BusinessRulesService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);

  protected readonly rules = signal<BusinessRuleDefinition[]>([]);
  protected readonly loading = signal(false);
  protected readonly categoryFilter = signal('');
  protected readonly activeFilter = signal<boolean | null>(null);

  private filterDebounce: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    this.load();
  }

  protected onCategoryFilterChange(value: string): void {
    this.categoryFilter.set(value);
    clearTimeout(this.filterDebounce);
    this.filterDebounce = setTimeout(() => this.load(), 300);
  }

  protected onActiveFilterChange(value: boolean | null): void {
    this.activeFilter.set(value);
    this.load();
  }

  protected open(rule: BusinessRuleDefinition): void {
    this.router.navigate(['/business-rules', rule.id]);
  }

  private load(): void {
    this.loading.set(true);

    this.rulesService.list(this.categoryFilter() || null, this.activeFilter()).subscribe({
      next: (rules) => {
        this.rules.set([...rules]);
        this.loading.set(false);
      },
      error: (err) => {
        this.toastService.error(err?.title ?? this.translate.instant('businessRules.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
