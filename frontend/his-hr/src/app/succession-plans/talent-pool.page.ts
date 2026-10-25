import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, DataTableComponent, DataTableFiltersDirective, type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { POTENTIAL_RATINGS, READINESS_LEVELS, RISK_LEVELS, SuccessionCandidate } from './succession-plans.models';
import { SuccessionPlanService } from './succession-plans.service';

@Component({
  selector: 'his-hr-talent-pool-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, FormsModule, SelectModule, DataTableComponent, DataTableFiltersDirective, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <gl-data-table
          [items]="candidates()"
          [columns]="columns()"
          [lazy]="false"
          [rowKey]="'employeeName'"
          [title]="'successionPlans.talentPool.title' | translate"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="clearFilters()"
        >
          <ng-template glFilters>
            <label class="master-data-page__field" for="talent-readiness-filter">
              {{ 'successionPlans.fields.readiness' | translate }}
              <p-select
                inputId="talent-readiness-filter"
                [(ngModel)]="readinessFilter"
                (ngModelChange)="load()"
                [options]="readinessLevels()"
                optionLabel="label"
                optionValue="value"
                [placeholder]="'successionPlans.talentPool.allReadinessLevels' | translate"
                [showClear]="true"
                fluid
              />
            </label>
            <label class="master-data-page__field" for="talent-potential-filter">
              {{ 'successionPlans.fields.potential' | translate }}
              <p-select
                inputId="talent-potential-filter"
                [(ngModel)]="potentialFilter"
                (ngModelChange)="load()"
                [options]="potentialRatings()"
                optionLabel="label"
                optionValue="value"
                [placeholder]="'successionPlans.talentPool.allPotentialRatings' | translate"
                [showClear]="true"
                fluid
              />
            </label>
            <label class="master-data-page__field" for="talent-retention-risk-filter">
              {{ 'successionPlans.fields.retentionRisk' | translate }}
              <p-select
                inputId="talent-retention-risk-filter"
                [(ngModel)]="retentionRiskFilter"
                (ngModelChange)="load()"
                [options]="riskLevels()"
                optionLabel="label"
                optionValue="value"
                [placeholder]="'successionPlans.talentPool.allRetentionRisks' | translate"
                [showClear]="true"
                fluid
              />
            </label>
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class TalentPoolPage {
  private readonly planService = inject(SuccessionPlanService);
  protected readonly translate = inject(TranslateService);

  protected readonly riskLevels = computed(() => {
    this.translate.currentLang();
    return RISK_LEVELS.map((r) => ({ value: r.value, label: this.translate.instant(`successionPlans.riskLevels.${r.translationKey}`) }));
  });
  protected readonly readinessLevels = computed(() => {
    this.translate.currentLang();
    return READINESS_LEVELS.map((r) => ({ value: r.value, label: this.translate.instant(`successionPlans.readinessLevels.${r.translationKey}`) }));
  });
  protected readonly potentialRatings = computed(() => {
    this.translate.currentLang();
    return POTENTIAL_RATINGS.map((r) => ({ value: r.value, label: this.translate.instant(`successionPlans.potentialRatings.${r.translationKey}`) }));
  });

  protected readonly candidates = signal<SuccessionCandidate[]>([]);

  protected readinessFilter: number | null = null;
  protected potentialFilter: number | null = null;
  protected retentionRiskFilter: number | null = null;

  protected readonly activeFilterSummary = computed(() => {
    this.translate.currentLang();
    const summary: string[] = [];
    const readiness = this.readinessLevels().find((r) => r.value === this.readinessFilter);
    const potential = this.potentialRatings().find((r) => r.value === this.potentialFilter);
    const risk = this.riskLevels().find((r) => r.value === this.retentionRiskFilter);
    if (readiness) summary.push(readiness.label);
    if (potential) summary.push(potential.label);
    if (risk) summary.push(risk.label);
    return summary;
  });

  protected readonly columns = computed<DataTableColumn<SuccessionCandidate>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'employee', header: this.translate.instant('successionPlans.fields.employee'), alwaysVisible: true, cell: (row) => row.employeeName },
      { key: 'position', header: this.translate.instant('successionPlans.fields.position'), cell: (row) => row.positionCode },
      { key: 'readiness', header: this.translate.instant('successionPlans.fields.readiness'), cell: (row) => this.readinessLevelLabel(row.readinessLevel) },
      { key: 'potential', header: this.translate.instant('successionPlans.fields.potential'), cell: (row) => this.potentialRatingLabel(row.potentialRating) },
      { key: 'retentionRisk', header: this.translate.instant('successionPlans.fields.retentionRisk'), cell: (row) => this.riskLevelLabel(row.retentionRisk) },
      { key: 'developmentNeeds', header: this.translate.instant('successionPlans.fields.developmentNeeds'), cell: (row) => row.developmentNeeds ?? '—' },
    ];
  });

  constructor() {
    this.load();
  }

  protected clearFilters(): void {
    this.readinessFilter = null;
    this.potentialFilter = null;
    this.retentionRiskFilter = null;
    this.load();
  }

  protected readinessLevelLabel(name: string): string {
    const level = READINESS_LEVELS.find((r) => r.name === name);
    return level ? this.translate.instant(`successionPlans.readinessLevels.${level.translationKey}`) : name;
  }

  protected potentialRatingLabel(name: string): string {
    const rating = POTENTIAL_RATINGS.find((r) => r.name === name);
    return rating ? this.translate.instant(`successionPlans.potentialRatings.${rating.translationKey}`) : name;
  }

  protected riskLevelLabel(name: string): string {
    const level = RISK_LEVELS.find((r) => r.name === name);
    return level ? this.translate.instant(`successionPlans.riskLevels.${level.translationKey}`) : name;
  }

  protected load(): void {
    this.planService
      .listCandidates(null, null, this.readinessFilter, this.potentialFilter, this.retentionRiskFilter)
      .subscribe((page) => this.candidates.set([...page.items]));
  }
}
