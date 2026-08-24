import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { ActivatedRoute } from '@angular/router';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { ApplicationComparisonRow } from './application.models';
import { ApplicationService } from './application.service';

@Component({
  selector: 'his-hr-application-comparison-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, HrNavComponent, DecimalPipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="comparison-page">
        <h1>Candidate Comparison</h1>

        @if (rows().length === 0) {
          <p class="comparison-page__empty">No applications to compare for this requisition yet.</p>
        } @else {
          <div class="comparison-page__table-wrap">
            <table class="comparison-page__table">
              <thead>
                <tr>
                  <th>Candidate</th>
                  <th>Stage</th>
                  <th>Interviews</th>
                  <th>Scorecards</th>
                  <th>Technical</th>
                  <th>Behavioral</th>
                  <th>Clinical</th>
                  <th>Overall</th>
                  <th>Recommend</th>
                  <th>Not Recommend</th>
                </tr>
              </thead>
              <tbody>
                @for (row of rows(); track row.applicationId) {
                  <tr>
                    <td>{{ row.candidateName }}</td>
                    <td>{{ row.stage }}</td>
                    <td>{{ row.interviewCount }}</td>
                    <td>{{ row.scorecardCount }}</td>
                    <td>{{ row.averageTechnicalScore ? (row.averageTechnicalScore | number: '1.0-1') : '—' }}</td>
                    <td>{{ row.averageBehavioralScore ? (row.averageBehavioralScore | number: '1.0-1') : '—' }}</td>
                    <td>{{ row.averageClinicalScore ? (row.averageClinicalScore | number: '1.0-1') : '—' }}</td>
                    <td>{{ row.averageOverallScore ? (row.averageOverallScore | number: '1.0-1') : '—' }}</td>
                    <td>{{ row.recommendCount }}</td>
                    <td>{{ row.notRecommendCount }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './application-comparison.page.scss',
})
export class ApplicationComparisonPage {
  private readonly applicationService = inject(ApplicationService);
  private readonly route = inject(ActivatedRoute);

  protected readonly rows = signal<ApplicationComparisonRow[]>([]);

  constructor() {
    const requisitionId = this.route.snapshot.queryParamMap.get('requisitionId');

    if (requisitionId) {
      this.applicationService.comparison(requisitionId).subscribe((rows) => this.rows.set([...rows]));
    }
  }
}
