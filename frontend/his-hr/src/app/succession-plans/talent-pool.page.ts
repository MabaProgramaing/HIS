import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { POTENTIAL_RATINGS, READINESS_LEVELS, RISK_LEVELS, SuccessionCandidate } from './succession-plans.models';
import { SuccessionPlanService } from './succession-plans.service';

@Component({
  selector: 'his-hr-talent-pool-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, FormsModule, SelectModule, TableModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'successionPlans.talentPool.title' | translate }}</h1>

        <section class="master-data-page__card">
          <div class="eval-page__row">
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
          </div>

          <p-table [value]="candidates()" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>{{ 'successionPlans.fields.employee' | translate }}</th>
                <th>{{ 'successionPlans.fields.position' | translate }}</th>
                <th>{{ 'successionPlans.fields.readiness' | translate }}</th>
                <th>{{ 'successionPlans.fields.potential' | translate }}</th>
                <th>{{ 'successionPlans.fields.retentionRisk' | translate }}</th>
                <th>{{ 'successionPlans.fields.developmentNeeds' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-c>
              <tr>
                <td>{{ c.employeeName }}</td>
                <td>{{ c.positionCode }}</td>
                <td>{{ readinessLevelLabel(c.readinessLevel) }}</td>
                <td>{{ potentialRatingLabel(c.potentialRating) }}</td>
                <td>{{ riskLevelLabel(c.retentionRisk) }}</td>
                <td>{{ c.developmentNeeds ?? '—' }}</td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr><td colspan="6" class="master-data-page__empty">{{ 'successionPlans.talentPool.empty' | translate }}</td></tr>
            </ng-template>
          </p-table>
        </section>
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

  constructor() {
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
