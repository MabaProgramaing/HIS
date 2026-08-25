import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { POTENTIAL_RATINGS, READINESS_LEVELS, RISK_LEVELS, SuccessionCandidate } from './succession-plans.models';
import { SuccessionPlanService } from './succession-plans.service';

@Component({
  selector: 'his-hr-talent-pool-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, FormsModule, SelectModule, TableModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Talent Pool</h1>

        <section class="master-data-page__card">
          <div class="eval-page__row">
            <label class="master-data-page__field" for="talent-readiness-filter">
              Readiness
              <p-select
                inputId="talent-readiness-filter"
                [(ngModel)]="readinessFilter"
                (ngModelChange)="load()"
                [options]="readinessLevels"
                optionLabel="label"
                optionValue="value"
                placeholder="All readiness levels"
                [showClear]="true"
                fluid
              />
            </label>
            <label class="master-data-page__field" for="talent-potential-filter">
              Potential
              <p-select
                inputId="talent-potential-filter"
                [(ngModel)]="potentialFilter"
                (ngModelChange)="load()"
                [options]="potentialRatings"
                optionLabel="label"
                optionValue="value"
                placeholder="All potential ratings"
                [showClear]="true"
                fluid
              />
            </label>
            <label class="master-data-page__field" for="talent-retention-risk-filter">
              Retention Risk
              <p-select
                inputId="talent-retention-risk-filter"
                [(ngModel)]="retentionRiskFilter"
                (ngModelChange)="load()"
                [options]="riskLevels"
                optionLabel="label"
                optionValue="value"
                placeholder="All retention risks"
                [showClear]="true"
                fluid
              />
            </label>
          </div>

          <p-table [value]="candidates()" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>Employee</th>
                <th>Position</th>
                <th>Readiness</th>
                <th>Potential</th>
                <th>Retention Risk</th>
                <th>Development Needs</th>
              </tr>
            </ng-template>
            <ng-template #body let-c>
              <tr>
                <td>{{ c.employeeName }}</td>
                <td>{{ c.positionCode }}</td>
                <td>{{ c.readinessLevel }}</td>
                <td>{{ c.potentialRating }}</td>
                <td>{{ c.retentionRisk }}</td>
                <td>{{ c.developmentNeeds ?? '—' }}</td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr><td colspan="6" class="master-data-page__empty">No candidates found.</td></tr>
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

  protected readonly riskLevels = [...RISK_LEVELS];
  protected readonly readinessLevels = [...READINESS_LEVELS];
  protected readonly potentialRatings = [...POTENTIAL_RATINGS];

  protected readonly candidates = signal<SuccessionCandidate[]>([]);

  protected readinessFilter: number | null = null;
  protected potentialFilter: number | null = null;
  protected retentionRiskFilter: number | null = null;

  constructor() {
    this.load();
  }

  protected load(): void {
    this.planService
      .listCandidates(null, null, this.readinessFilter, this.potentialFilter, this.retentionRiskFilter)
      .subscribe((page) => this.candidates.set([...page.items]));
  }
}
