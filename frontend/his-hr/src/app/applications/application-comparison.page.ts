import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { ActivatedRoute } from '@angular/router';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { APPLICATION_STAGES, ApplicationComparisonRow } from './application.models';
import { ApplicationService } from './application.service';

@Component({
  selector: 'his-hr-application-comparison-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, TableModule, HrNavComponent, DecimalPipe, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="comparison-page">
        <h1>{{ 'applications.comparison.title' | translate }}</h1>

        <p-table [value]="rows()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'applications.comparison.table.candidate' | translate }}</th>
              <th>{{ 'applications.comparison.table.stage' | translate }}</th>
              <th>{{ 'applications.comparison.table.interviews' | translate }}</th>
              <th>{{ 'applications.comparison.table.scorecards' | translate }}</th>
              <th>{{ 'applications.comparison.table.technical' | translate }}</th>
              <th>{{ 'applications.comparison.table.behavioral' | translate }}</th>
              <th>{{ 'applications.comparison.table.clinical' | translate }}</th>
              <th>{{ 'applications.comparison.table.overall' | translate }}</th>
              <th>{{ 'applications.comparison.table.recommend' | translate }}</th>
              <th>{{ 'applications.comparison.table.notRecommend' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-row>
            <tr>
              <td>{{ row.candidateName }}</td>
              <td>{{ stageLabel(row.stage) }}</td>
              <td>{{ row.interviewCount }}</td>
              <td>{{ row.scorecardCount }}</td>
              <td>{{ row.averageTechnicalScore ? (row.averageTechnicalScore | number: '1.0-1') : '—' }}</td>
              <td>{{ row.averageBehavioralScore ? (row.averageBehavioralScore | number: '1.0-1') : '—' }}</td>
              <td>{{ row.averageClinicalScore ? (row.averageClinicalScore | number: '1.0-1') : '—' }}</td>
              <td>{{ row.averageOverallScore ? (row.averageOverallScore | number: '1.0-1') : '—' }}</td>
              <td>{{ row.recommendCount }}</td>
              <td>{{ row.notRecommendCount }}</td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="10" class="comparison-page__empty">{{ 'applications.comparison.noResults' | translate }}</td></tr>
          </ng-template>
        </p-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './application-comparison.page.scss',
})
export class ApplicationComparisonPage {
  private readonly applicationService = inject(ApplicationService);
  private readonly route = inject(ActivatedRoute);
  private readonly translate = inject(TranslateService);

  protected readonly rows = signal<ApplicationComparisonRow[]>([]);

  constructor() {
    const requisitionId = this.route.snapshot.queryParamMap.get('requisitionId');

    if (requisitionId) {
      this.applicationService.comparison(requisitionId).subscribe((rows) => this.rows.set([...rows]));
    }
  }

  protected stageLabel(name: string | null): string {
    const stage = APPLICATION_STAGES.find((s) => s.name === name);
    return stage ? this.translate.instant(`applications.stages.${stage.translationKey}`) : (name ?? '');
  }
}
