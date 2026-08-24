import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { POTENTIAL_RATINGS, READINESS_LEVELS, RISK_LEVELS, SuccessionCandidate } from './succession-plans.models';
import { SuccessionPlanService } from './succession-plans.service';

@Component({
  selector: 'his-hr-talent-pool-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Talent Pool</h1>

        <section class="master-data-page__card">
          <div class="eval-page__row">
            <label class="master-data-page__field">
              Readiness
              <select class="master-data-page__select" [(ngModel)]="readinessFilter" (ngModelChange)="load()">
                <option [ngValue]="null">All readiness levels</option>
                @for (r of readinessLevels; track r.value) {
                  <option [ngValue]="r.value">{{ r.label }}</option>
                }
              </select>
            </label>
            <label class="master-data-page__field">
              Potential
              <select class="master-data-page__select" [(ngModel)]="potentialFilter" (ngModelChange)="load()">
                <option [ngValue]="null">All potential ratings</option>
                @for (r of potentialRatings; track r.value) {
                  <option [ngValue]="r.value">{{ r.label }}</option>
                }
              </select>
            </label>
            <label class="master-data-page__field">
              Retention Risk
              <select class="master-data-page__select" [(ngModel)]="retentionRiskFilter" (ngModelChange)="load()">
                <option [ngValue]="null">All retention risks</option>
                @for (r of riskLevels; track r.value) {
                  <option [ngValue]="r.value">{{ r.label }}</option>
                }
              </select>
            </label>
          </div>

          @if (candidates().length === 0) {
            <p class="master-data-page__empty">No candidates found.</p>
          } @else {
            <div class="master-data-page__table-wrap">
              <table class="master-data-page__table">
                <thead>
                  <tr>
                    <th>Employee</th>
                    <th>Position</th>
                    <th>Readiness</th>
                    <th>Potential</th>
                    <th>Retention Risk</th>
                    <th>Development Needs</th>
                  </tr>
                </thead>
                <tbody>
                  @for (c of candidates(); track c.id) {
                    <tr>
                      <td>{{ c.employeeName }}</td>
                      <td>{{ c.positionCode }}</td>
                      <td>{{ c.readinessLevel }}</td>
                      <td>{{ c.potentialRating }}</td>
                      <td>{{ c.retentionRisk }}</td>
                      <td>{{ c.developmentNeeds ?? '—' }}</td>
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
export class TalentPoolPage {
  private readonly planService = inject(SuccessionPlanService);

  protected readonly riskLevels = RISK_LEVELS;
  protected readonly readinessLevels = READINESS_LEVELS;
  protected readonly potentialRatings = POTENTIAL_RATINGS;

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
