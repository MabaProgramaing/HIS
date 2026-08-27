import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { FormsModule } from '@angular/forms';
import { HrNavComponent } from '../shared/hr-nav.component';
import { BusinessRuleDefinition } from './business-rules.models';
import { BusinessRulesService } from './business-rules.service';

@Component({
  selector: 'his-hr-business-rule-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, RouterLink, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <header style="display: flex; align-items: center; justify-content: space-between;">
          <h1>Business Rules</h1>
          <gl-button routerLink="/business-rules/new">+ New Rule</gl-button>
        </header>

        <section class="master-data-page__card">
          <div class="master-data-page__form" style="flex-direction: row; flex-wrap: wrap; gap: var(--gl-space-4);">
            <gl-input
              label="Category"
              placeholder="Filter by category..."
              [ngModel]="categoryFilter()"
              (ngModelChange)="onCategoryFilterChange($event)"
              [ngModelOptions]="{ standalone: true }"
            />

            <label class="master-data-page__field">
              Status
              <select class="master-data-page__select" [ngModel]="activeFilter()" (ngModelChange)="onActiveFilterChange($event)">
                <option [ngValue]="null">All statuses</option>
                <option [ngValue]="true">Active</option>
                <option [ngValue]="false">Inactive</option>
              </select>
            </label>
          </div>

          @if (loading()) {
            <p class="master-data-page__empty">Loading...</p>
          } @else if (rules().length === 0) {
            <p class="master-data-page__empty">No business rules found.</p>
          } @else {
            <div class="master-data-page__table-wrap">
              <table class="master-data-page__table">
                <thead>
                  <tr>
                    <th>Key</th>
                    <th>Name</th>
                    <th>Category</th>
                    <th>Priority</th>
                    <th>Effective From</th>
                    <th>Effective To</th>
                    <th>Status</th>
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
                      <td>{{ r.isActive ? 'Active' : 'Inactive' }}</td>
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
        this.toastService.error(err?.title ?? 'Failed to load business rules.');
        this.loading.set(false);
      },
    });
  }
}
